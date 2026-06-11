// ============================================================
//  TrailCustomizer.cs
//  MonoBehaviour  –  preset management, unlock system,
//  selection, preview, and crossfade for the three trails
//  defined in PlayerController.
//
//  ── Public surface overview ──────────────────────────────
//
//  QUERY
//    PresetCount                            total presets in library
//    GetAllPresets()                        every preset (locked + unlocked)
//    GetUnlockedPresets()                   only unlocked
//    GetPresetsForSlot(TrailType)           filtered by compatibility flag
//    GetUnlockedPresetsForSlot(TrailType)   compatible AND unlocked
//    GetPresetInfo(int)                     single preset snapshot
//    IsUnlocked(int)                        lock check
//    GetSlotInfo(TrailType)                 selected + preview state
//    GetSelectedIndex(TrailType)            confirmed selection (-1 = none)
//    IsSlotPreviewing(TrailType)            preview active on a slot?
//    IsAnySlotPreviewing()                  any slot previewing?
//
//  UNLOCK
//    UnlockPreset(int)                      unlock by index
//    UnlockPresetByName(string)             unlock by display name
//    UnlockAll()                            unlock everything (debug / IAP restore)
//    LockPreset(int)                        re-lock (clears affected slots)
//    ResetUnlocks()                         revert to unlockedByDefault values
//
//  SELECTION
//    SelectPreset(TrailType, int)           confirm a preset on a slot (saved)
//    SelectPresetForAll(int)                apply to all three slots at once
//    ClearSelection(TrailType)              remove preset from a slot
//    ClearAllSelections()                   clear all three slots
//
//  PREVIEW
//    BeginPreview(TrailType, int)           temp-apply without saving
//    ConfirmPreview(TrailType)              promote preview → confirmed selection
//    CancelPreview(TrailType)              revert preview to previous preset
//    CancelAllPreviews()                   revert all three slots
//
//  RUNTIME / ADVANCED
//    AddPreset(TrailPreset, bool)           register a new preset at runtime
//    RemovePreset(int)                      remove from library (compacts indices)
//    ForceApplyPreset(TrailType, int)       bypass lock check (cutscenes / debug)
//    SetMaterialFloat(TrailType, …)         live-tweak a single shader float
//    SetMaterialColor(TrailType, …)         live-tweak a single shader colour
//    GetMaterialInstance(TrailType)         raw Material for advanced use
//    GetPresetAsset(int)                    underlying ScriptableObject reference
//    ResetAllToDefaults()                   clear selections + revert unlocks
//    SaveState() / LoadState()              manual persist trigger
// ─────────────────────────────────────────────────────────

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace Tower
{
    // ═══════════════════════════════════════════════════════════════
    //  Supporting types
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Identifies one of the three trail renderer slots.</summary>
    public enum TrailType
    {
        Normal = 0,
        Pass   = 1,
        Boost  = 2,
    }

    // ── GUI data-transfer objects (read-only snapshots) ────────────

    /// <summary>
    /// Lightweight snapshot of one preset's public data.
    /// Safe to hold in a UI cell without keeping a live reference to the asset.
    /// </summary>
    public readonly struct PresetInfo
    {
        /// <summary>Index into TrailCustomizer's preset library.</summary>
        public readonly int            Index;
        public readonly string         Name;
        public readonly string         Description;
        public readonly Sprite         Thumbnail;
        public readonly Color          PreviewColor;
        public readonly bool           IsUnlocked;
        public readonly int            UnlockCost;
        public readonly TrailTypeFlags AllowedTypes;
        public readonly float          TransitionDuration;

        internal PresetInfo(int index, TrailPreset p, bool unlocked)
        {
            Index              = index;
            Name               = p.displayName;
            Description        = p.description;
            Thumbnail          = p.thumbnail;
            PreviewColor       = p.previewColor;
            IsUnlocked         = unlocked;
            UnlockCost         = p.unlockCost;
            AllowedTypes       = p.allowedTrailTypes;
            TransitionDuration = p.transitionDuration;
        }

        /// <summary>True if this preset can be used on the given trail slot.</summary>
        public bool IsCompatibleWith(TrailType t) =>
            (AllowedTypes & (TrailTypeFlags)(1 << (int)t)) != 0;

        public override string ToString() =>
            $"[{Index}] {Name}  locked={!IsUnlocked}  cost={UnlockCost}";
    }

    /// <summary>Read-only snapshot of one trail slot's state. Safe for UI binding.</summary>
    public readonly struct TrailSlotInfo
    {
        public readonly TrailType Type;

        /// <summary>Index of the confirmed (saved) preset. -1 = none.</summary>
        public readonly int    SelectedIndex;
        public readonly string SelectedName;

        /// <summary>True while BeginPreview() is active and not yet confirmed/cancelled.</summary>
        public readonly bool   IsPreviewing;

        /// <summary>Index being previewed. -1 when not in preview.</summary>
        public readonly int    PreviewIndex;
        public readonly string PreviewName;

        /// <summary>Seconds remaining before the preview auto-cancels. 0 = no timer.</summary>
        public readonly float  PreviewTimeRemaining;

        internal TrailSlotInfo(TrailSlot slot, bool previewing,
                               int previewIdx, string previewName,
                               float timeRemaining)
        {
            Type                 = slot.trailType;
            SelectedIndex        = slot.confirmedIndex;
            SelectedName         = slot.confirmedPreset?.displayName ?? string.Empty;
            IsPreviewing         = previewing;
            PreviewIndex         = previewIdx;
            PreviewName          = previewName;
            PreviewTimeRemaining = timeRemaining;
        }
    }

    // ── Internal slot state ────────────────────────────────────────

    [Serializable]
    internal class TrailSlot
    {
        public TrailType     trailType;
        public TrailRenderer renderer;
        public Material      materialInstance;   // owned clone – never shared

        // Confirmed selection (persisted)
        public int          confirmedIndex  = -1;
        public TrailPreset  confirmedPreset;
    }

    // ═══════════════════════════════════════════════════════════════
    //  TrailCustomizer
    // ═══════════════════════════════════════════════════════════════

    public class TrailCustomizer : MonoBehaviour
    {
        // ── Inspector ─────────────────────────────────────────────
        [Header("Trail Renderers")]
        [SerializeField] private TrailRenderer normalTrailRenderer;
        [SerializeField] private TrailRenderer passTrailRenderer;
        [SerializeField] private TrailRenderer boostTrailRenderer;

        [Header("Source Materials  (TrailFX shader)")]
        [Tooltip("Cloned at runtime – the originals are never modified.")]
        [SerializeField] private Material defaultNormalMaterial;
        [SerializeField] private Material defaultPassMaterial;
        [SerializeField] private Material defaultBoostMaterial;

        [Header("Preset Library")]
        [SerializeField] private List<TrailPreset> presets = new();

        [Header("Persistence")]
        [Tooltip("Prefix for PlayerPrefs keys. Change if you have multiple customizers.")]
        [SerializeField] private string saveKeyPrefix = "TrailCustomizer";

        [Tooltip("If true, lock / unlock state and selections are loaded automatically in Awake. " +
                 "Disable to control load timing yourself via LoadState().")]
        [SerializeField] private bool autoLoadOnAwake = true;

        [Header("Preview Settings")]
        [Tooltip("Seconds before a preview auto-cancels. 0 = never auto-cancel.")]
        [SerializeField] private float previewTimeout = 6f;

        [Tooltip("If true, BeginPreview() immediately confirms and saves the selection " +
                 "instead of waiting for ConfirmPreview(). Useful for instant-apply UIs.")]
        [SerializeField] private bool autoConfirmOnPreview = false;

        // ── Events ────────────────────────────────────────────────
        [Header("Events")]

        [Tooltip("Fired when a preset's unlock state changes to unlocked.")]
        public UnityEvent<PresetInfo> OnPresetUnlocked;

        [Tooltip("Fired when a preset's unlock state changes to locked.")]
        public UnityEvent<PresetInfo> OnPresetLocked;

        [Tooltip("Fired when the confirmed selection on a slot changes.")]
        public UnityEvent<TrailType, PresetInfo> OnPresetSelected;

        [Tooltip("Fired when a slot enters preview mode.")]
        public UnityEvent<TrailType, PresetInfo> OnPreviewBegan;

        [Tooltip("Fired when ConfirmPreview() is called.")]
        public UnityEvent<TrailType, PresetInfo> OnPreviewConfirmed;

        [Tooltip("Fired when CancelPreview() is called or the preview times out.")]
        public UnityEvent<TrailType> OnPreviewCancelled;

        [Tooltip("Fired when the preset library is modified at runtime " +
                 "(AddPreset / RemovePreset / lock-unlock).")]
        public UnityEvent OnLibraryChanged;

        [Tooltip("Fired when a crossfade transition on a slot completes.")]
        public UnityEvent<TrailType> OnTransitionComplete;

        // ── Runtime state ──────────────────────────────────────────
        private readonly TrailSlot[] _slots          = new TrailSlot[3];
        private readonly HashSet<int> _unlockedSet   = new();

        // Per-slot preview state
        private readonly bool[]      _isPreviewing   = new bool[3];
        private readonly int[]       _previewIdx     = new int[3];
        private readonly float[]     _previewExpiry  = new float[3];   // realtime seconds

        // Per-slot coroutines
        private readonly Coroutine[] _transitionCo   = new Coroutine[3];
        private readonly Coroutine[] _previewTimerCo = new Coroutine[3];

        // ═══════════════════════════════════════════════════════════
        //  Unity lifecycle
        // ═══════════════════════════════════════════════════════════

        private void Awake()
        {
            InitSlot(TrailType.Normal, normalTrailRenderer, defaultNormalMaterial);
            InitSlot(TrailType.Pass,   passTrailRenderer,   defaultPassMaterial);
            InitSlot(TrailType.Boost,  boostTrailRenderer,  defaultBoostMaterial);

            for (int i = 0; i < 3; i++) { _previewIdx[i] = -1; }

            if (autoLoadOnAwake) LoadState();
        }

        private void OnDestroy()
        {
            foreach (var slot in _slots)
                if (slot?.materialInstance != null)
                    Destroy(slot.materialInstance);
        }

        // ─────────────────────────────────────────────────────────
        //  Init
        // ─────────────────────────────────────────────────────────

        private void InitSlot(TrailType type, TrailRenderer tr, Material srcMat)
        {
            int idx = (int)type;
            var slot = new TrailSlot { trailType = type, renderer = tr };

            if (srcMat != null)
            {
                slot.materialInstance      = new Material(srcMat);
                slot.materialInstance.name = $"{srcMat.name}_{type}_Instance";
                if (tr != null) tr.material = slot.materialInstance;
            }

            _slots[idx] = slot;
        }

        // ═══════════════════════════════════════════════════════════
        //  PERSISTENCE
        // ═══════════════════════════════════════════════════════════

        private string UnlockKey(int i)    => $"{saveKeyPrefix}_Unlock_{i}";
        private string SelectKey(TrailType t) => $"{saveKeyPrefix}_Sel_{(int)t}";

        /// <summary>
        /// Loads unlock states and confirmed selections from PlayerPrefs.
        /// Called automatically in Awake when autoLoadOnAwake is true.
        /// </summary>
        public void LoadState()
        {
            // ── Unlocks ───────────────────────────────────────────
            _unlockedSet.Clear();
            for (int i = 0; i < presets.Count; i++)
            {
                if (presets[i] == null) continue;
                bool def = presets[i].unlockedByDefault;
                if (def || PlayerPrefs.GetInt(UnlockKey(i), 0) == 1)
                    _unlockedSet.Add(i);
            }

            // ── Selections ────────────────────────────────────────
            foreach (TrailType t in EnumValues<TrailType>())
            {
                int saved = PlayerPrefs.GetInt(SelectKey(t), -1);
                if (ValidIndex(saved) && _unlockedSet.Contains(saved) && IsCompatible(t, saved))
                    CommitPreset(t, saved, animate: false);
            }
        }

        /// <summary>
        /// Saves unlock states and confirmed selections to PlayerPrefs.
        /// Called automatically whenever a selection or unlock changes.
        /// </summary>
        public void SaveState()
        {
            for (int i = 0; i < presets.Count; i++)
                PlayerPrefs.SetInt(UnlockKey(i), _unlockedSet.Contains(i) ? 1 : 0);

            foreach (TrailType t in EnumValues<TrailType>())
                PlayerPrefs.SetInt(SelectKey(t), _slots[(int)t].confirmedIndex);

            PlayerPrefs.Save();
        }

        // ═══════════════════════════════════════════════════════════
        //  PUBLIC QUERY API
        // ═══════════════════════════════════════════════════════════

        /// <summary>Total number of presets in the library (locked + unlocked).</summary>
        public int PresetCount => presets.Count;

        /// <summary>
        /// Snapshot of every preset in the library.
        /// Suitable for populating a full picker list.
        /// </summary>
        public IReadOnlyList<PresetInfo> GetAllPresets()
        {
            var arr = new PresetInfo[presets.Count];
            for (int i = 0; i < presets.Count; i++)
                arr[i] = MakeInfo(i);
            return arr;
        }

        /// <summary>Only unlocked presets.</summary>
        public IReadOnlyList<PresetInfo> GetUnlockedPresets()
            => FilterPresets(p => p.IsUnlocked);

        /// <summary>All presets whose allowedTrailTypes flag includes <paramref name="type"/>.</summary>
        public IReadOnlyList<PresetInfo> GetPresetsForSlot(TrailType type)
            => FilterPresets(p => p.IsCompatibleWith(type));

        /// <summary>Unlocked presets compatible with a specific slot.</summary>
        public IReadOnlyList<PresetInfo> GetUnlockedPresetsForSlot(TrailType type)
            => FilterPresets(p => p.IsUnlocked && p.IsCompatibleWith(type));

        /// <summary>
        /// Locked presets compatible with a slot. Useful for building a "coming soon" row.
        /// </summary>
        public IReadOnlyList<PresetInfo> GetLockedPresetsForSlot(TrailType type)
            => FilterPresets(p => !p.IsUnlocked && p.IsCompatibleWith(type));

        /// <summary>
        /// Snapshot of a single preset. Returns null if the index is out of range.
        /// </summary>
        public PresetInfo? GetPresetInfo(int index)
        {
            if (!ValidIndex(index)) return null;
            return MakeInfo(index);
        }

        /// <summary>Underlying ScriptableObject for the preset at <paramref name="index"/>.</summary>
        public TrailPreset GetPresetAsset(int index)
            => ValidIndex(index) ? presets[index] : null;

        /// <returns>True if the preset at <paramref name="index"/> is currently unlocked.</returns>
        public bool IsUnlocked(int index)
            => ValidIndex(index) && _unlockedSet.Contains(index);

        /// <summary>Current confirmed + preview state of a trail slot.</summary>
        public TrailSlotInfo GetSlotInfo(TrailType type)
        {
            int idx  = (int)type;
            var slot = _slots[idx];
            bool prv = _isPreviewing[idx];
            int  pi  = _previewIdx[idx];
            string pn = prv && ValidIndex(pi) ? presets[pi].displayName : string.Empty;
            float remaining = prv && previewTimeout > 0f
                ? Mathf.Max(0f, _previewExpiry[idx] - Time.realtimeSinceStartup)
                : 0f;

            return new TrailSlotInfo(slot, prv, pi, pn, remaining);
        }

        /// <summary>Index of the confirmed preset on a slot. -1 = none selected.</summary>
        public int GetSelectedIndex(TrailType type) => _slots[(int)type].confirmedIndex;

        /// <summary>True if any trail slot is currently showing a preview.</summary>
        public bool IsAnySlotPreviewing()
            => _isPreviewing[0] || _isPreviewing[1] || _isPreviewing[2];

        /// <summary>True if this specific slot is showing a preview.</summary>
        public bool IsSlotPreviewing(TrailType type) => _isPreviewing[(int)type];

        /// <summary>
        /// Returns the index of the preset currently visible on the slot
        /// (preview takes precedence over confirmed selection).
        /// -1 = neither selected nor previewing.
        /// </summary>
        public int GetActiveIndex(TrailType type)
        {
            int idx = (int)type;
            return _isPreviewing[idx] ? _previewIdx[idx] : _slots[idx].confirmedIndex;
        }

        // ═══════════════════════════════════════════════════════════
        //  PUBLIC UNLOCK API
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Marks the preset at <paramref name="index"/> as unlocked and fires
        /// <see cref="OnPresetUnlocked"/>.
        /// <para>Does NOT deduct currency – call your economy system first.</para>
        /// </summary>
        /// <returns>True if the state actually changed (was locked before).</returns>
        public bool UnlockPreset(int index)
        {
            if (!ValidIndex(index) || _unlockedSet.Contains(index)) return false;
            _unlockedSet.Add(index);
            SaveState();
            OnPresetUnlocked?.Invoke(MakeInfo(index));
            OnLibraryChanged?.Invoke();
            return true;
        }

        /// <summary>Convenience overload – unlock by display name (case-insensitive).</summary>
        public bool UnlockPresetByName(string name)
        {
            int idx = presets.FindIndex(
                p => string.Equals(p?.displayName, name, StringComparison.OrdinalIgnoreCase));
            return idx >= 0 && UnlockPreset(idx);
        }

        /// <summary>Unlocks every preset. Useful for IAP "unlock all" or debug.</summary>
        public void UnlockAll()
        {
            for (int i = 0; i < presets.Count; i++) UnlockPreset(i);
        }

        /// <summary>
        /// Re-locks the preset at <paramref name="index"/>.
        /// Any slot that had it selected is cleared automatically.
        /// </summary>
        /// <returns>True if the state changed.</returns>
        public bool LockPreset(int index)
        {
            if (!ValidIndex(index) || !_unlockedSet.Contains(index)) return false;
            _unlockedSet.Remove(index);

            foreach (TrailType t in EnumValues<TrailType>())
            {
                if (_slots[(int)t].confirmedIndex == index) ClearSelection(t);
                if (_isPreviewing[(int)t] && _previewIdx[(int)t] == index) CancelPreview(t);
            }

            SaveState();
            OnPresetLocked?.Invoke(MakeInfo(index));
            OnLibraryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Reverts all unlock states to their <c>unlockedByDefault</c> values and
        /// clears all selections. Does NOT wipe PlayerPrefs automatically – call
        /// SaveState() if you want the reset to persist.
        /// </summary>
        public void ResetUnlocks()
        {
            CancelAllPreviews();
            ClearAllSelections();
            _unlockedSet.Clear();
            for (int i = 0; i < presets.Count; i++)
                if (presets[i] != null && presets[i].unlockedByDefault) _unlockedSet.Add(i);

            OnLibraryChanged?.Invoke();
        }

        // ═══════════════════════════════════════════════════════════
        //  PUBLIC SELECTION API
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Confirms and saves a preset selection for a trail slot.
        /// Cancels any active preview before applying.
        /// </summary>
        /// <returns>
        /// True if applied. False if the index is invalid, locked, or incompatible
        /// with the target slot.
        /// </returns>
        public bool SelectPreset(TrailType type, int presetIndex)
        {
            if (!ValidIndex(presetIndex))              return false;
            if (!_unlockedSet.Contains(presetIndex))   return false;
            if (!IsCompatible(type, presetIndex))      return false;

            CancelPreview(type);
            CommitPreset(type, presetIndex, animate: true);
            SaveState();
            OnPresetSelected?.Invoke(type, MakeInfo(presetIndex));
            return true;
        }

        /// <summary>
        /// Applies the same preset to all three slots.
        /// Skips slots where the preset's <c>allowedTrailTypes</c> doesn't match.
        /// </summary>
        public void SelectPresetForAll(int presetIndex)
        {
            foreach (TrailType t in EnumValues<TrailType>())
                SelectPreset(t, presetIndex);
        }

        /// <summary>Removes the confirmed selection from a slot (leaves material unchanged).</summary>
        public void ClearSelection(TrailType type)
        {
            CancelPreview(type);
            var slot = _slots[(int)type];
            slot.confirmedIndex  = -1;
            slot.confirmedPreset = null;
            SaveState();
        }

        /// <summary>Clears confirmed selections from all three slots.</summary>
        public void ClearAllSelections()
        {
            foreach (TrailType t in EnumValues<TrailType>())
                ClearSelection(t);
        }

        // ═══════════════════════════════════════════════════════════
        //  PUBLIC PREVIEW API
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Temporarily applies a preset to a trail slot without persisting.
        /// The slot visually shows the new preset; the confirmed selection is unchanged.
        /// <para>
        /// Resolve with <see cref="ConfirmPreview"/> (save) or
        /// <see cref="CancelPreview"/> (revert).
        /// </para>
        /// A timer (<see cref="previewTimeout"/>) auto-cancels the preview if the
        /// player takes no action.
        /// </summary>
        /// <returns>True if the preview started. False if locked / incompatible.</returns>
        public bool BeginPreview(TrailType type, int presetIndex)
        {
            if (!ValidIndex(presetIndex))             return false;
            if (!_unlockedSet.Contains(presetIndex))  return false;
            if (!IsCompatible(type, presetIndex))     return false;

            int idx = (int)type;

            // If already previewing something else, cancel it first without reverting
            // material (we're about to overwrite it anyway).
            if (_isPreviewing[idx]) StopPreviewTimer(idx);

            _isPreviewing[idx]  = true;
            _previewIdx[idx]    = presetIndex;

            if (previewTimeout > 0f)
                _previewExpiry[idx] = Time.realtimeSinceStartup + previewTimeout;

            // Apply visually (animate FROM current active preset).
            var fromPreset = _isPreviewing[idx] && ValidIndex(_previewIdx[idx])
                ? presets[_previewIdx[idx]]
                : _slots[idx].confirmedPreset;

            ApplyWithAnimation(_slots[idx].materialInstance,
                               presets[presetIndex], fromPreset, type);

            if (previewTimeout > 0f)
                _previewTimerCo[idx] = StartCoroutine(
                    AutoCancelTimer(type, previewTimeout));

            OnPreviewBegan?.Invoke(type, MakeInfo(presetIndex));

            if (autoConfirmOnPreview) ConfirmPreview(type);
            return true;
        }

        /// <summary>
        /// Saves the previewed preset as the confirmed selection and exits preview mode.
        /// No-op if the slot is not currently previewing.
        /// </summary>
        public void ConfirmPreview(TrailType type)
        {
            int idx = (int)type;
            if (!_isPreviewing[idx]) return;

            StopPreviewTimer(idx);
            int pIdx = _previewIdx[idx];
            _isPreviewing[idx] = false;
            _previewIdx[idx]   = -1;

            _slots[idx].confirmedIndex  = pIdx;
            _slots[idx].confirmedPreset = presets[pIdx];
            SaveState();

            var info = MakeInfo(pIdx);
            OnPreviewConfirmed?.Invoke(type, info);
            OnPresetSelected?.Invoke(type, info);
        }

        /// <summary>
        /// Reverts the slot to its previously confirmed preset and exits preview mode.
        /// No-op if the slot is not previewing.
        /// </summary>
        public void CancelPreview(TrailType type)
        {
            int idx = (int)type;
            if (!_isPreviewing[idx]) return;

            StopPreviewTimer(idx);
            _isPreviewing[idx] = false;
            _previewIdx[idx]   = -1;

            // Restore the confirmed preset (or leave material alone if none confirmed).
            var slot = _slots[idx];
            if (slot.confirmedPreset != null)
                ApplyWithAnimation(slot.materialInstance,
                                   slot.confirmedPreset, from: null, type: type);

            OnPreviewCancelled?.Invoke(type);
        }

        /// <summary>Cancels previews on all three slots simultaneously.</summary>
        public void CancelAllPreviews()
        {
            foreach (TrailType t in EnumValues<TrailType>())
                CancelPreview(t);
        }

        // ═══════════════════════════════════════════════════════════
        //  PUBLIC RUNTIME / ADVANCED API
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Adds a new preset to the library at runtime (e.g. downloaded content, IAP).
        /// </summary>
        /// <param name="unlocked">If true, immediately marks the preset unlocked.</param>
        /// <returns>The assigned index, or -1 if <paramref name="preset"/> is null.</returns>
        public int AddPreset(TrailPreset preset, bool unlocked = false)
        {
            if (preset == null) return -1;
            presets.Add(preset);
            int idx = presets.Count - 1;
            if (unlocked || preset.unlockedByDefault) _unlockedSet.Add(idx);
            OnLibraryChanged?.Invoke();
            return idx;
        }

        /// <summary>
        /// Removes a preset from the library at runtime.
        /// Slots that used it are cleared; remaining indices are compacted.
        /// </summary>
        /// <returns>True if the preset was found and removed.</returns>
        public bool RemovePreset(int index)
        {
            if (!ValidIndex(index)) return false;

            // Clear any slots referencing this index.
            foreach (TrailType t in EnumValues<TrailType>())
            {
                if (_slots[(int)t].confirmedIndex == index) ClearSelection(t);
                if (_isPreviewing[(int)t] && _previewIdx[(int)t] == index) CancelPreview(t);
            }

            presets.RemoveAt(index);

            // Compact unlock set: shift indices above the removed one.
            var compacted = new HashSet<int>();
            foreach (int i in _unlockedSet)
            {
                if (i == index) continue;
                compacted.Add(i > index ? i - 1 : i);
            }
            _unlockedSet.Clear();
            foreach (int i in compacted) _unlockedSet.Add(i);

            // Compact confirmed indices.
            foreach (var slot in _slots)
            {
                if (slot.confirmedIndex > index) slot.confirmedIndex--;
                else if (slot.confirmedIndex == index) { slot.confirmedIndex = -1; slot.confirmedPreset = null; }
            }

            SaveState();
            OnLibraryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Applies a preset immediately, bypassing the lock check.
        /// Intended for cutscenes, tutorial sequences, or debug tooling.
        /// Does not save the selection.
        /// </summary>
        public void ForceApplyPreset(TrailType type, int presetIndex)
        {
            if (!ValidIndex(presetIndex)) return;
            CancelPreview(type);
            var slot = _slots[(int)type];
            ApplyWithAnimation(slot.materialInstance, presets[presetIndex],
                               from: slot.confirmedPreset, type: type);
        }

        /// <summary>
        /// Resets everything: cancels previews, clears all selections, reverts all
        /// unlocks to <c>unlockedByDefault</c>, and overwrites PlayerPrefs.
        /// </summary>
        public void ResetAllToDefaults()
        {
            ResetUnlocks();
            SaveState();
        }

        /// <summary>
        /// Directly sets a float property on a slot's live material instance.
        /// Use for real-time effects that shouldn't be baked into a preset.
        /// </summary>
        public void SetMaterialFloat(TrailType type, string propertyName, float value)
            => _slots[(int)type].materialInstance?.SetFloat(propertyName, value);

        /// <summary>Directly sets a Color property on a slot's live material instance.</summary>
        public void SetMaterialColor(TrailType type, string propertyName, Color value)
            => _slots[(int)type].materialInstance?.SetColor(propertyName, value);

        /// <summary>
        /// Returns the raw Material instance owned by a slot.
        /// You may read and write to it freely; TrailCustomizer will overwrite your
        /// changes the next time a preset is selected or a preview starts.
        /// </summary>
        public Material GetMaterialInstance(TrailType type)
            => _slots[(int)type].materialInstance;

        /// <summary>
        /// Returns the underlying ScriptableObject for a preset.
        /// Use for building a full editor UI that exposes all shader knobs.
        /// </summary>
        //public TrailPreset GetPresetAsset(int index)
        //    => ValidIndex(index) ? presets[index] : null;

        // ═══════════════════════════════════════════════════════════
        //  Internal helpers
        // ═══════════════════════════════════════════════════════════

        // Commits a preset to a slot's confirmed state and applies it.
        private void CommitPreset(TrailType type, int presetIndex, bool animate)
        {
            var slot = _slots[(int)type];
            var prev = slot.confirmedPreset;
            slot.confirmedIndex  = presetIndex;
            slot.confirmedPreset = presets[presetIndex];
            ApplyWithAnimation(slot.materialInstance, slot.confirmedPreset,
                               from: animate ? prev : null, type: type);
        }

        // Kicks off a crossfade coroutine (or applies instantly if from == null or duration == 0).
        private void ApplyWithAnimation(Material mat, TrailPreset to,
                                        TrailPreset from, TrailType type)
        {
            if (mat == null || to == null) return;
            int idx = (int)type;
            if (_transitionCo[idx] != null) StopCoroutine(_transitionCo[idx]);

            if (from != null && to.transitionDuration > 0f)
                _transitionCo[idx] = StartCoroutine(CrossfadeCoroutine(mat, from, to, type));
            else
                to.ApplyToMaterial(mat);
        }

        private IEnumerator CrossfadeCoroutine(Material mat, TrailPreset from,
                                               TrailPreset to, TrailType type)
        {
            float elapsed  = 0f;
            float duration = to.transitionDuration;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t  = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                to.LerpToMaterial(mat, from, t);
                yield return null;
            }

            to.ApplyToMaterial(mat);
            _transitionCo[(int)type] = null;
            OnTransitionComplete?.Invoke(type);
        }

        private IEnumerator AutoCancelTimer(TrailType type, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (_isPreviewing[(int)type]) CancelPreview(type);
        }

        private void StopPreviewTimer(int idx)
        {
            if (_previewTimerCo[idx] == null) return;
            StopCoroutine(_previewTimerCo[idx]);
            _previewTimerCo[idx] = null;
        }

        // ── Guard / convenience ────────────────────────────────────

        private bool ValidIndex(int index)
            => index >= 0 && index < presets.Count && presets[index] != null;

        private bool IsCompatible(TrailType type, int index)
        {
            var flag = (TrailTypeFlags)(1 << (int)type);
            return (presets[index].allowedTrailTypes & flag) != 0;
        }

        private PresetInfo MakeInfo(int index)
            => new(index, presets[index], _unlockedSet.Contains(index));

        private IReadOnlyList<PresetInfo> FilterPresets(Func<PresetInfo, bool> pred)
        {
            var result = new List<PresetInfo>(presets.Count);
            for (int i = 0; i < presets.Count; i++)
            {
                if (presets[i] == null) continue;
                var info = MakeInfo(i);
                if (pred(info)) result.Add(info);
            }
            return result;
        }

        // Allocation-free enum iteration helper.
        private static IEnumerable<T> EnumValues<T>() where T : Enum
            => (T[])Enum.GetValues(typeof(T));
    }
}
