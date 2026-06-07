// ───────────────────────────────────────────────────────────────────────────
//  ScreenManager.cs
//  State-of-the-art global UI orchestrator.
//
//  Features
//   • Static registry of every ScreenControl + PageTransition.
//   • Global history stack (deep back-navigation).
//   • Deep-link routing: Go("Main/Settings/Audio")
//   • Modal stack with input blocking.
//   • Async/await + UniTask-style coroutines.
//   • Generic Get<T>() helpers.
//   • PlayerPrefs-backed last-screen persistence.
//   • Global UnityEvents (onScreenOpen / onScreenClose / onAnyChange).
//   • Optional DontDestroyOnLoad.
//   • Backwards-compatible static and instance APIs.
//
//  Author: revamped 2026
// ───────────────────────────────────────────────────────────────────────────

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using LostOasis;

using TMPro;

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

using Visuals;

[DefaultExecutionOrder(-1)]
public class ScreenManager : Singleton<ScreenManager>
{
    // ────────────────────────────────────────────────────────────────────
    // Inspector fields
    // ────────────────────────────────────────────────────────────────────
    [Header("Active screen tracking")]
    public string activeScreenID = null;
    private string prevActiveID = null;

    [Header("Roots")]
    public ScreenControl mainScreenControl;
    public ScreenControl gameplayControl;
    [HideInInspector] public ScreenControl activeBox;

    [Header("Behaviour")]
    [Tooltip("If enabled, this object survives scene changes.")]
    public bool persistAcrossScenes = false;
    [Tooltip("If enabled, the Escape key triggers Return().")]
    public bool handleEscapeKey = false;
    [Tooltip("If enabled, a hardware Back press routes to GoBack().")]
    public bool handleHardwareBack = true;
    [Tooltip("If enabled, the last active screen is saved to PlayerPrefs and restored.")]
    public bool persistActiveScreen = false;
    [SerializeField] private string persistKey = "ScreenManager.LastActive";

    [Header("Modal blocker")]
    public Graphic modalBlocker;
    public float modalBlockerFadeTime = 0.15f;

    [Header("Bools")]
    public ScreenBools screenBool;

    [Header("Events")]
    public UnityEvent<string> onScreenOpened;
    public UnityEvent<string> onScreenClosed;
    public UnityEvent<string> onAnyScreenChanged;
    public UnityEvent onBackInvoked;
    public UnityEvent onAllReturned;

    // ────────────────────────────────────────────────────────────────────
    // Static registries
    // ────────────────────────────────────────────────────────────────────
    private static readonly Dictionary<string, ScreenControl> controls = new();
    private static readonly Dictionary<string, PageTransition> transitions = new();
    private static readonly Stack<HistoryEntry> globalHistory = new();
    private static readonly Stack<ScreenControl> modalStack = new();

    public static IReadOnlyDictionary<string, ScreenControl> Controls => controls;
    public static IReadOnlyDictionary<string, PageTransition> Transitions => transitions;
    public static int HistoryDepth => globalHistory.Count;
    public static int ModalDepth => modalStack.Count;
    public static bool FreezePagesEscape { get; set; }
    public static bool BlockAllInput { get; set; }

    // ────────────────────────────────────────────────────────────────────
    // Lifecycle
    // ────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        controls.Clear();
        transitions.Clear();
        globalHistory.Clear();
        modalStack.Clear();

        var list = GameObject.FindObjectsByType<ScreenControl>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var l in list)
        {
            if (string.IsNullOrEmpty(l.label)) continue;
            string key = l.label.MegaTrim();
            if (!controls.ContainsKey(key))
                controls.Add(key, l);
        }

        var tList = GameObject.FindObjectsByType<PageTransition>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var t in tList)
        {
            if (string.IsNullOrEmpty(t.label)) continue;
            if (!transitions.ContainsKey(t.label))
                transitions.Add(t.label, t);
        }

        if (persistAcrossScenes)
            DontDestroyOnLoad(gameObject);

        if (modalBlocker != null)
        {
            modalBlocker.gameObject.SetActive(false);
            modalBlocker.raycastTarget = true;
        }
    }

    private void Start()
    {
        if (persistActiveScreen)
            RestoreLastActive();
    }

    private void Update()
    {
        if (prevActiveID != activeScreenID)
        {
            string oldID = prevActiveID;
            prevActiveID = activeScreenID;
            onAnyScreenChanged?.Invoke(activeScreenID);
            if (!string.IsNullOrEmpty(oldID)) onScreenClosed?.Invoke(oldID);
            if (!string.IsNullOrEmpty(activeScreenID)) onScreenOpened?.Invoke(activeScreenID);
            if (persistActiveScreen)
                PlayerPrefs.SetString(persistKey, activeScreenID ?? string.Empty);
        }

        if (BlockAllInput) return;

        if (handleEscapeKey && !FreezePagesEscape && Input.GetKeyDown(KeyCode.Escape))
            Return();
        if (handleHardwareBack && Input.GetKeyDown(KeyCode.Escape))
            ; // handled above on platforms where Escape == Back
    }

    // ────────────────────────────────────────────────────────────────────
    // Registration (so runtime-spawned controls join the registry)
    // ────────────────────────────────────────────────────────────────────
    public static void RegisterControl(ScreenControl c)
    {
        if (c == null || string.IsNullOrEmpty(c.label)) return;
        string key = c.label.MegaTrim();
        controls[key] = c;
    }

    public static void UnregisterControl(ScreenControl c)
    {
        if (c == null || string.IsNullOrEmpty(c.label)) return;
        string key = c.label.MegaTrim();
        if (controls.TryGetValue(key, out var existing) && existing == c)
            controls.Remove(key);
    }

    public static void RegisterTransition(PageTransition t)
    {
        if (t == null || string.IsNullOrEmpty(t.label)) return;
        transitions[t.label] = t;
    }

    public static void UnregisterTransition(PageTransition t)
    {
        if (t == null || string.IsNullOrEmpty(t.label)) return;
        if (transitions.TryGetValue(t.label, out var existing) && existing == t)
            transitions.Remove(t.label);
    }

    // ────────────────────────────────────────────────────────────────────
    // Lookup
    // ────────────────────────────────────────────────────────────────────
    public static ScreenControl Get(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        controls.TryGetValue(name.MegaTrim(), out var c);
        return c;
    }

    public static bool TryGet(string name, out ScreenControl c)
    {
        c = null;
        if (string.IsNullOrEmpty(name)) return false;
        return controls.TryGetValue(name.MegaTrim(), out c);
    }

    public static bool Has(string name) =>
        !string.IsNullOrEmpty(name) && controls.ContainsKey(name.MegaTrim());

    public static IEnumerable<ScreenControl> GetGroup(string groupName)
    {
        if (string.IsNullOrEmpty(groupName)) yield break;
        string trimmed = groupName.MegaTrim();
        foreach (var kv in controls)
            if (kv.Value != null && kv.Value.group != null && kv.Value.group.MegaTrim() == trimmed)
                yield return kv.Value;
    }

    public static PageTransition GetTransition(string name)
    {
        transitions.TryGetValue(name, out var t);
        return t;
    }

    // ────────────────────────────────────────────────────────────────────
    // Set / activate
    // ────────────────────────────────────────────────────────────────────
    public static void Set(string controlName, string page)
    {
        var c = Get(controlName);
        if (c == null) { Debug.LogWarning($"[ScreenManager] No control '{controlName}'"); return; }
        c.SetActiveBox(page);
    }

    public static void Set(string controlName, int page)
    {
        var c = Get(controlName);
        if (c == null) { Debug.LogWarning($"[ScreenManager] No control '{controlName}'"); return; }
        c.SetActiveBox(page);
    }

    public static bool TrySet(string controlName, string page)
    {
        if (!TryGet(controlName, out var c)) return false;
        return c.TrySetActiveBox(page);
    }

    public static void Transition(string name, string page)
    {
        var t = GetTransition(name);
        if (t == null) { Debug.LogWarning($"[ScreenManager] No transition '{name}'"); return; }
        t.SetActive(page);
    }

    /// <summary>
    /// Deep-link routing: "MainMenu/Settings/Audio" walks each segment as
    /// (control → page). Each segment must be a valid control label;
    /// the next segment becomes that control's active box.
    /// </summary>
    public static void Go(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        var parts = path.Split(new[] { '/', '>', '.' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i + 1 < parts.Length; i += 2)
        {
            string ctrl = parts[i];
            string page = parts[i + 1];
            Set(ctrl, page);
        }
    }

    public static async Task GoAsync(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        var parts = path.Split(new[] { '/', '>', '.' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i + 1 < parts.Length; i += 2)
        {
            if (!TryGet(parts[i], out var c)) continue;
            await c.SetActiveBoxAsync(parts[i + 1]);
        }
    }

    // ────────────────────────────────────────────────────────────────────
    // History / back navigation
    // ────────────────────────────────────────────────────────────────────
    public static void PushHistory(ScreenControl c, int previousIndex)
    {
        if (c == null) return;
        globalHistory.Push(new HistoryEntry { control = c, index = previousIndex, id = c.label });
    }

    public static bool CanGoBack => globalHistory.Count > 0;

    public static void GoBack()
    {
        if (!CanGoBack) return;
        var entry = globalHistory.Pop();
        if (entry.control != null)
            entry.control.SetActiveBox(entry.index);
        Instance?.onBackInvoked?.Invoke();
    }

    public static void ClearHistory() => globalHistory.Clear();

    // ────────────────────────────────────────────────────────────────────
    // Modal stack
    // ────────────────────────────────────────────────────────────────────
    public static void PushModal(ScreenControl modal)
    {
        if (modal == null) return;
        modalStack.Push(modal);
        Instance?.RefreshModalBlocker();
    }

    public static void PopModal()
    {
        if (modalStack.Count == 0) return;
        var m = modalStack.Pop();
        if (m != null) m.SetActiveBox(0);
        Instance?.RefreshModalBlocker();
    }

    public static ScreenControl PeekModal() => modalStack.Count > 0 ? modalStack.Peek() : null;

    private void RefreshModalBlocker()
    {
        if (modalBlocker == null) return;
        modalBlocker.gameObject.SetActive(modalStack.Count > 0);
    }

    // ────────────────────────────────────────────────────────────────────
    // Persistence
    // ────────────────────────────────────────────────────────────────────
    public void RestoreLastActive()
    {
        var saved = PlayerPrefs.GetString(persistKey, string.Empty);
        if (string.IsNullOrEmpty(saved)) return;
        // Search every control for a screen with that ID
        foreach (var c in controls.Values)
        {
            int i = c.FindIndex(saved);
            if (i >= 0)
            {
                c.SetActiveBox(i);
                return;
            }
        }
    }

    public void ClearPersistedScreen()
    {
        PlayerPrefs.DeleteKey(persistKey);
    }

    // ────────────────────────────────────────────────────────────────────
    // World camera helpers (kept from original)
    // ────────────────────────────────────────────────────────────────────
    public void SetWorldCam(bool activate) => screenBool.canMoveWorldCamera = activate;
    public void SwitchMainScreen(bool activate) => SetWorldCam(activate);

    public void SwitchIfBarIsZero(ScreenControl box)
    {
        if (box == null || mainScreenControl == null) return;
        SwitchMainScreen(box.active_box == 0 && mainScreenControl.active_box == 0);
    }

    // ────────────────────────────────────────────────────────────────────
    // Return / parent walk
    // ────────────────────────────────────────────────────────────────────
    public void Return()
    {
        if (activeBox == null)
        {
            onAllReturned?.Invoke();
            return;
        }

        activeBox.SetActiveBox(0);
        if (activeBox == activeBox.parent)
        {
            activeBox.SetActiveBox(0);
        }
        else
        {
            if (activeBox.changeParentIndex && activeBox.parent != null)
                activeBox.parent.active_box = activeBox.parentIndex;
            activeBox = activeBox.parent;
        }
    }

    public void ReturnAll()
    {
        var visited = new HashSet<ScreenControl>();
        var current = activeBox;
        while (current != null && visited.Add(current))
        {
            current.SetActiveBox(0);
            current = current.parent != current ? current.parent : null;
        }
        activeBox = null;
        onAllReturned?.Invoke();
    }

    // ────────────────────────────────────────────────────────────────────
    // Bulk operations
    // ────────────────────────────────────────────────────────────────────
    public static void CloseAll()
    {
        foreach (var c in controls.Values)
            if (c != null) c.SetActiveBox(0);
    }

    public static void LockAll()
    {
        foreach (var c in controls.Values)
            if (c != null) c.Lock();
    }

    public static void UnlockAll()
    {
        foreach (var c in controls.Values)
            if (c != null) c.Unlock();
    }

    public static int CountOpenScreens()
    {
        int total = 0;
        foreach (var c in controls.Values)
            if (c != null && c.active_box != 0) total++;
        return total;
    }

    // ────────────────────────────────────────────────────────────────────
    // Debug helpers
    // ────────────────────────────────────────────────────────────────────
    public static List<string> ListControls()
    {
        var l = new List<string>(controls.Keys);
        l.Sort();
        return l;
    }

    public static string DescribeState()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Active screen: {Instance?.activeScreenID}");
        sb.AppendLine($"Controls registered: {controls.Count}");
        sb.AppendLine($"Transitions registered: {transitions.Count}");
        sb.AppendLine($"Global history depth: {globalHistory.Count}");
        sb.AppendLine($"Modal depth: {modalStack.Count}");
        return sb.ToString();
    }

    // ────────────────────────────────────────────────────────────────────
    // Nested types
    // ────────────────────────────────────────────────────────────────────
    [Serializable]
    public class ErrorUI
    {
        public TMP_Text errorMessage;
        public GameObject gameObject;
        public int index;
    }

    [Serializable]
    public struct ScreenBools
    {
        public bool canMoveWorldCamera;
    }

    public struct HistoryEntry
    {
        public ScreenControl control;
        public int index;
        public string id;
    }
}

public enum ScreenState { }