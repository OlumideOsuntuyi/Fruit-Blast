// LostOasis.TextEffector — TextEffector.cs
// The driver. Attach next to any TMP_Text (UGUI or world space).
//
// Design notes:
//  * TMP's generated layout is captured once per text change, then restored + re-deformed
//    every frame. ForceMeshUpdate is NOT called per frame, which is what keeps this cheap
//    enough for mobile.
//  * Everything is [ExecuteAlways] and hooks EditorApplication.update, so animation plays
//    in the scene view without entering play mode.
using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace LostOasis.TextEffector
{
    public enum LOUpdateMode
    {
        /// <summary>Default. Runs after animation/scripts, before rendering.</summary>
        LateUpdate,
        /// <summary>Runs in Update. Use when another script reads the deformed mesh in LateUpdate.</summary>
        Update,
        /// <summary>Nothing happens until you call Evaluate() yourself.</summary>
        Manual
    }

    public enum LOTimeSource
    {
        Scaled,
        Unscaled,
        Realtime,
        /// <summary>You drive TextEffector.ManualTime.</summary>
        Manual
    }

    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Lost Oasis/Text Effector")]
    [HelpURL("https://lostoasis.dev/texteffector")]
    public class TextEffector : MonoBehaviour
    {
        // ------------------------------------------------------------------ serialized

        [SerializeReference] internal List<TextEffectorModule> m_Modules = new List<TextEffectorModule>();

        [SerializeField] LOUpdateMode m_UpdateMode = LOUpdateMode.LateUpdate;
        [SerializeField] LOTimeSource m_TimeSource = LOTimeSource.Scaled;
        [SerializeField] float m_TimeScale = 1f;
        [SerializeField] bool m_AnimateInEditMode = true;
        [SerializeField] int m_Seed = 1337;

        [Tooltip("Skip evaluation entirely when the text is off screen. Off by default: a Renderer reports isVisible = false until it has been drawn once, which makes freshly spawned world-space text look broken.")]
        [SerializeField] bool m_CullWhenInvisible = false;

        [Tooltip("Evaluate at most this many times per second. 0 = every frame. Great battery saver on mobile.")]
        [SerializeField, Range(0f, 120f)] float m_MaxUpdateRate = 0f;

        [SerializeField] TextEffectorLayerSet m_Layers = new TextEffectorLayerSet();
        [SerializeField] TextEffectorStyle m_Style = new TextEffectorStyle();

        // ------------------------------------------------------------------ runtime state

        TMP_Text m_Text;
        TextEffectContext m_Ctx;
        TextEffectorRenderer m_Renderer;

        Vector3[][] m_BaseVertices;
        Color32[][] m_BaseColors;
        int[] m_Order = Array.Empty<int>();

        bool m_IsUGUI;
        bool m_NeedsCapture = true;
        bool m_OrderDirty = true;
        bool m_Subscribed;
        bool m_InsideUpdate;
        float m_Time;
        float m_LastRealTime;
        float m_Accum;
        int m_LastCharacterCount = -1;

        /// <summary>Set this when TimeSource is Manual. Also used by the editor time scrubber.</summary>
        public float ManualTime { get; set; }

        // ------------------------------------------------------------------ public API

        public TMP_Text Text
        {
            get
            {
                if (m_Text == null) m_Text = GetComponent<TMP_Text>();
                return m_Text;
            }
        }

        public IReadOnlyList<TextEffectorModule> Modules => m_Modules;
        public TextEffectorLayerSet Layers => m_Layers;
        public TextEffectorStyle Style => m_Style;
        public LOUpdateMode UpdateMode { get => m_UpdateMode; set => m_UpdateMode = value; }
        public int Seed { get => m_Seed; set { m_Seed = value; SetDirty(); } }
        public float TimeScale { get => m_TimeScale; set => m_TimeScale = value; }
        public float CurrentTime => m_Time;

        /// <summary>Adds a module and returns it, so you can configure it inline.</summary>
        public T AddModule<T>() where T : TextEffectorModule, new()
        {
            var m = new T();
            m_Modules.Add(m);
            m_OrderDirty = true;
            return m;
        }

        public void AddModule(TextEffectorModule module)
        {
            if (module == null) return;
            m_Modules.Add(module);
            m_OrderDirty = true;
        }

        public bool RemoveModule(TextEffectorModule module)
        {
            bool r = m_Modules.Remove(module);
            if (r) m_OrderDirty = true;
            return r;
        }

        public T GetModule<T>() where T : TextEffectorModule
        {
            for (int i = 0; i < m_Modules.Count; i++)
                if (m_Modules[i] is T t) return t;
            return null;
        }

        public void ClearModules()
        {
            m_Modules.Clear();
            m_OrderDirty = true;
            RestoreOriginalMesh();
        }

        /// <summary>
        /// Applies a preset at RUNTIME — the editor's Apply To This, minus the Undo.
        /// Modules, layers and style are deep-cloned through JsonUtility so several live
        /// texts can share one preset asset without also sharing mutable module state.
        /// </summary>
        public void ApplyPreset(TextEffectorPreset preset)
        {
            if (preset == null) return;

            ClearModules();
            for (int i = 0; i < preset.modules.Count; i++)
            {
                var m = preset.modules[i];
                if (m == null) continue;
                var clone = (TextEffectorModule)JsonUtility.FromJson(JsonUtility.ToJson(m), m.GetType());
                if (clone != null) AddModule(clone);
            }

            if (preset.includeLayers && preset.layers != null)
            {
                m_Layers = JsonUtility.FromJson<TextEffectorLayerSet>(JsonUtility.ToJson(preset.layers))
                           ?? new TextEffectorLayerSet();
            }
            if (preset.includeStyle && preset.style != null)
            {
                m_Style.Unbind();
                m_Style = JsonUtility.FromJson<TextEffectorStyle>(JsonUtility.ToJson(preset.style))
                          ?? new TextEffectorStyle();
            }

            SetDirty();
        }

        /// <summary>Force a full re-capture of TMP's layout on the next evaluation.</summary>
        public void SetDirty()
        {
            m_NeedsCapture = true;
            m_OrderDirty = true;
        }

        /// <summary>Resets the internal clock. Useful for replaying reveal effects.</summary>
        public void ResetTime()
        {
            m_Time = 0f;
            ManualTime = 0f;
            m_LastRealTime = Now();
        }

        /// <summary>Puts TMP's untouched mesh back and hides all generated layers.</summary>
        public void RestoreOriginalMesh()
        {
            if (Text == null || m_BaseVertices == null) return;
            var ti = Text.textInfo;
            if (ti == null) return;
            int n = Mathf.Min(m_BaseVertices.Length, ti.meshInfo.Length);
            for (int m = 0; m < n; m++)
            {
                var mi = ti.meshInfo[m];
                if (mi.vertices == null || m_BaseVertices[m] == null) continue;
                int len = Mathf.Min(mi.vertices.Length, m_BaseVertices[m].Length);
                Array.Copy(m_BaseVertices[m], mi.vertices, len);
                Array.Copy(m_BaseColors[m], mi.colors32, len);
            }
            Text.UpdateVertexData(TMP_VertexDataUpdateFlags.All);
            m_Renderer?.HideAll();
        }

        // ------------------------------------------------------------------ unity lifecycle

        void OnEnable()
        {
            m_Text = GetComponent<TMP_Text>();
            if (m_Text == null)
            {
                // RequireComponent cannot be used here because TMP_Text is abstract, so the
                // check lives at runtime instead. Add a TextMeshPro or TextMeshProUGUI first.
                Debug.LogWarning("[Lost Oasis] Text Effector needs a TextMeshPro or TextMeshProUGUI component on the same GameObject.", this);
                enabled = false;
                return;
            }
            m_Ctx ??= new TextEffectContext();
            m_Renderer ??= new TextEffectorRenderer();
            m_IsUGUI = m_Text is TextMeshProUGUI;
            m_Renderer.Init(this, Text);
            m_LastRealTime = Now();
            Subscribe();
            SetDirty();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
            UnityEditor.EditorApplication.update += EditorTick;
#endif
            Evaluate();
        }

        void OnDisable()
        {
            Unsubscribe();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
#endif
            m_Style.Unbind();
            m_Renderer?.Dispose();
            if (Text != null && Text.textInfo != null)
            {
                Text.havePropertiesChanged = true;
                Text.ForceMeshUpdate(true, true);
            }
        }

        void OnDestroy()
        {
            m_Renderer?.Dispose();
            m_Style.Unbind();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (m_UpdateMode == LOUpdateMode.Update) Tick();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (m_UpdateMode == LOUpdateMode.LateUpdate) Tick();
        }

#if UNITY_EDITOR
        void EditorTick()
        {
            if (this == null) { UnityEditor.EditorApplication.update -= EditorTick; return; }
            if (Application.isPlaying) return;
            if (!isActiveAndEnabled) return;
            if (!m_AnimateInEditMode)
            {
                // still evaluate once so static effects show, but don't advance time
                Evaluate();
                return;
            }
            Tick();
            UnityEditor.SceneView.RepaintAll();
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null) UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif

        void OnValidate()
        {
            m_TimeScale = Mathf.Max(0f, m_TimeScale);
            m_OrderDirty = true;
            m_NeedsCapture = true;
            for (int i = 0; i < m_Modules.Count; i++) m_Modules[i]?.OnValidateModule();
            m_Layers.OnValidateLayers();
            m_Style.Unbind();
        }

        void OnTransformParentChanged()
        {
            m_Renderer?.Reparent();
        }

        // ------------------------------------------------------------------ core

        float Now()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) return (float)UnityEditor.EditorApplication.timeSinceStartup;
#endif
            return Time.realtimeSinceStartup;
        }

        void Tick()
        {
            float dt;
            switch (m_TimeSource)
            {
                case LOTimeSource.Unscaled: dt = Application.isPlaying ? Time.unscaledDeltaTime : RealDelta(); break;
                case LOTimeSource.Realtime: dt = RealDelta(); break;
                case LOTimeSource.Manual: dt = 0f; break;
                default: dt = Application.isPlaying ? Time.deltaTime : RealDelta(); break;
            }
            dt = Mathf.Clamp(dt, 0f, 0.25f);
            m_Time += dt * m_TimeScale;

            if (m_MaxUpdateRate > 0f)
            {
                m_Accum += dt;
                float step = 1f / m_MaxUpdateRate;
                if (m_Accum < step) return;
                m_Accum = 0f;
            }

            Evaluate(dt * m_TimeScale);
        }

        float RealDelta()
        {
            float n = Now();
            float d = n - m_LastRealTime;
            m_LastRealTime = n;
            return d;
        }

        /// <summary>Runs the whole stack once. Safe to call manually at any time.</summary>
        public void Evaluate(float deltaTime = 0f)
        {
            if (m_InsideUpdate) return;
            var tmp = Text;
            if (tmp == null) return;

            if (m_CullWhenInvisible && !IsVisibleForCulling()) return;

            m_InsideUpdate = true;
            try
            {
                if (tmp.havePropertiesChanged) m_NeedsCapture = true;

                var ti = tmp.textInfo;
                if (ti == null || ti.characterCount == 0)
                {
                    m_Renderer?.HideAll();
                    return;
                }

                if (m_LastCharacterCount != ti.characterCount) m_NeedsCapture = true;
                if (m_BaseVertices == null || m_BaseVertices.Length != ti.meshInfo.Length) m_NeedsCapture = true;

                if (m_NeedsCapture)
                {
                    ti = Capture(tmp);
                    if (ti == null || ti.characterCount == 0) { m_Renderer?.HideAll(); return; }
                }
                if (m_BaseVertices == null) return;

                if (m_OrderDirty) RebuildOrder();

                // restore the pristine layout
                int meshCount = Mathf.Min(m_BaseVertices.Length, ti.meshInfo.Length);
                for (int m = 0; m < meshCount; m++)
                {
                    var mi = ti.meshInfo[m];
                    if (mi.vertices == null || m_BaseVertices[m] == null) continue;
                    int len = Mathf.Min(mi.vertices.Length, m_BaseVertices[m].Length);
                    Array.Copy(m_BaseVertices[m], mi.vertices, len);
                    Array.Copy(m_BaseColors[m], mi.colors32, len);
                    m_Ctx.vertices[m] = mi.vertices;
                    m_Ctx.colors[m] = mi.colors32;
                }

                m_Ctx.time = m_TimeSource == LOTimeSource.Manual ? ManualTime : m_Time;
                m_Ctx.deltaTime = deltaTime;
                m_Ctx.seed = m_Seed;
                m_Ctx.requestLayerRebuild = false;
#if UNITY_EDITOR
                m_Ctx.isEditMode = !Application.isPlaying;
#else
                m_Ctx.isEditMode = false;
#endif

                // prepare + apply, in stage order
                for (int i = 0; i < m_Order.Length; i++)
                {
                    var mod = m_Modules[m_Order[i]];
                    if (mod == null || !mod.Enabled || mod.Weight <= 0f) continue;
                    mod.Prepare(m_Ctx);
                }
                for (int i = 0; i < m_Order.Length; i++)
                {
                    var mod = m_Modules[m_Order[i]];
                    if (mod == null || !mod.Enabled || mod.Weight <= 0f) continue;
                    mod.Apply(m_Ctx);
                }

                tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.All);
                RefreshMeshBounds(ti, meshCount);

                m_HasEvaluatedOnce = true;

                m_Style.Apply(m_Ctx);
                m_Layers.Render(m_Ctx, m_Renderer);
            }
            finally
            {
                m_InsideUpdate = false;
            }
        }

        bool m_HasEvaluatedOnce;

        bool IsVisibleForCulling()
        {
            // Always let the first evaluation through: Renderer.isVisible is false until the
            // object has actually been drawn, so culling on it would leave the text undeformed
            // on the frame it appears.
            if (!m_HasEvaluatedOnce) return true;

            var mr = GetComponent<Renderer>();
            if (mr != null) return mr.isVisible || !Application.isPlaying;
            var cr = GetComponent<CanvasRenderer>();
            if (cr != null) return !cr.cull;
            return true;
        }

        /// <summary>
        /// Snapshots TMP's pristine layout.
        ///
        /// This MUST regenerate the text first. TMP's meshInfo arrays are the same arrays we write
        /// our deformed output into, so capturing without regenerating would snapshot the previous
        /// frame's distortion as the new rest pose — which is exactly why the text used to fall
        /// apart a little more every time an effect was added or removed.
        /// </summary>
        TMP_TextInfo Capture(TMP_Text tmp)
        {
            m_NeedsCapture = false;

            tmp.ForceMeshUpdate(true, true);
            var ti = tmp.textInfo;
            if (ti == null || ti.meshInfo == null) return ti;

            m_LastCharacterCount = ti.characterCount;

            int meshCount = ti.meshInfo.Length;
            if (m_BaseVertices == null || m_BaseVertices.Length != meshCount)
            {
                m_BaseVertices = new Vector3[meshCount][];
                m_BaseColors = new Color32[meshCount][];
                m_Ctx.vertices = new Vector3[meshCount][];
                m_Ctx.colors = new Color32[meshCount][];
                m_Ctx.baseVertices = m_BaseVertices;
                m_Ctx.baseColors = m_BaseColors;
            }

            for (int m = 0; m < meshCount; m++)
            {
                var mi = ti.meshInfo[m];
                if (mi.vertices == null) { m_BaseVertices[m] = null; m_BaseColors[m] = null; continue; }
                int len = mi.vertices.Length;
                if (m_BaseVertices[m] == null || m_BaseVertices[m].Length != len)
                {
                    m_BaseVertices[m] = new Vector3[len];
                    m_BaseColors[m] = new Color32[len];
                }
                Array.Copy(mi.vertices, m_BaseVertices[m], len);
                Array.Copy(mi.colors32, m_BaseColors[m], len);
                m_Ctx.vertices[m] = mi.vertices;
                m_Ctx.colors[m] = mi.colors32;
            }

            BuildCharInfo(ti);

            m_Ctx.text = tmp;
            m_Ctx.textInfo = ti;
            // One em in the mesh's local units. UGUI (orthographic) text lays glyphs out in
            // font-size units; world-space TextMeshPro scales them by 0.1.
            m_Ctx.emSize = Mathf.Max(1e-4f, tmp.fontSize * (tmp.isOrthographic ? 1f : 0.1f));
            m_Renderer.Init(this, tmp);
            m_Renderer.MarkStructureDirty();
            return ti;
        }

        /// <summary>
        /// UpdateVertexData does not grow the mesh bounds, so world-space text whose vertices were
        /// pushed outside the original bounds gets frustum-culled and appears to vanish.
        /// </summary>
        void RefreshMeshBounds(TMP_TextInfo ti, int meshCount)
        {
            if (m_IsUGUI) return;
            for (int m = 0; m < meshCount && m < ti.meshInfo.Length; m++)
            {
                var mesh = ti.meshInfo[m].mesh;
                if (mesh != null) mesh.RecalculateBounds();
            }
        }

        void BuildCharInfo(TMP_TextInfo ti)
        {
            int count = ti.characterCount;
            if (m_Ctx.chars == null || m_Ctx.chars.Length < count) m_Ctx.chars = new LOCharInfo[Mathf.NextPowerOfTwo(Mathf.Max(8, count))];

            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            int visible = 0;
            int word = 0;
            bool inWord = false;
            int lines = 0;

            for (int i = 0; i < count; i++)
            {
                var ci = ti.characterInfo[i];
                ref var c = ref m_Ctx.chars[i];

                c.charIndex = i;
                c.character = ci.character;
                c.visible = ci.isVisible;
                c.whitespace = char.IsWhiteSpace(ci.character);
                c.materialIndex = ci.materialReferenceIndex;
                c.vertexIndex = ci.vertexIndex;
                c.lineIndex = ci.lineNumber;
                c.pageIndex = ci.pageNumber;
                lines = Mathf.Max(lines, ci.lineNumber + 1);

                if (c.whitespace) { inWord = false; }
                else if (!inWord) { inWord = true; word++; }
                c.wordIndex = Mathf.Max(0, word - 1);

                if (ci.isVisible)
                {
                    var v = m_BaseVertices[c.materialIndex];
                    int vi = c.vertexIndex;
                    Vector3 bl = v[vi], br = v[vi + 3], tr = v[vi + 2], tl = v[vi + 1];
                    c.center = (bl + br + tr + tl) * 0.25f;
                    c.size = new Vector2(Mathf.Abs(br.x - bl.x), Mathf.Abs(tl.y - bl.y));
                    c.origin = new Vector3(ci.origin, ci.baseLine, 0f);
                    c.visibleIndex = visible++;

                    min = Vector3.Min(min, Vector3.Min(bl, tr));
                    max = Vector3.Max(max, Vector3.Max(bl, tr));
                }
                else
                {
                    c.center = new Vector3(ci.origin, ci.baseLine, 0f);
                    c.origin = c.center;
                    c.size = Vector2.zero;
                    c.visibleIndex = visible;
                }
            }

            if (visible == 0) { min = Vector3.zero; max = Vector3.zero; }

            m_Ctx.charCount = count;
            m_Ctx.visibleCount = visible;
            m_Ctx.lineCount = Mathf.Max(1, lines);
            m_Ctx.wordCount = Mathf.Max(1, word);
            m_Ctx.bounds = new Bounds((min + max) * 0.5f, max - min);

            Vector3 size = m_Ctx.bounds.size;
            float invW = size.x > 1e-5f ? 1f / size.x : 0f;
            float invH = size.y > 1e-5f ? 1f / size.y : 0f;

            for (int i = 0; i < count; i++)
            {
                ref var c = ref m_Ctx.chars[i];
                c.t = visible <= 1 ? 0f : Mathf.Clamp01(c.visibleIndex / (float)(visible - 1));
                c.tx = Mathf.Clamp01((c.center.x - min.x) * invW);
                c.ty = Mathf.Clamp01((c.center.y - min.y) * invH);
                c.rnd = LORandom.Value01(m_Seed, i);
            }
        }

        void RebuildOrder()
        {
            m_OrderDirty = false;
            int n = m_Modules.Count;
            if (m_Order.Length != n) m_Order = new int[n];
            for (int i = 0; i < n; i++) m_Order[i] = i;

            // stable insertion sort by stage
            for (int i = 1; i < n; i++)
            {
                int key = m_Order[i];
                int keyStage = StageOf(key);
                int j = i - 1;
                while (j >= 0 && StageOf(m_Order[j]) > keyStage)
                {
                    m_Order[j + 1] = m_Order[j];
                    j--;
                }
                m_Order[j + 1] = key;
            }
        }

        int StageOf(int index)
        {
            var m = m_Modules[index];
            return m == null ? int.MaxValue : (int)m.Stage;
        }

        // ------------------------------------------------------------------ TMP events

        void Subscribe()
        {
            if (m_Subscribed) return;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
            m_Subscribed = true;
        }

        void Unsubscribe()
        {
            if (!m_Subscribed) return;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
            m_Subscribed = false;
        }

        void OnTextChanged(UnityEngine.Object obj)
        {
            if (m_InsideUpdate) return;
            if (!ReferenceEquals(obj, Text)) return;
            m_NeedsCapture = true;
            if (!Application.isPlaying) Evaluate();
        }
    }
}
