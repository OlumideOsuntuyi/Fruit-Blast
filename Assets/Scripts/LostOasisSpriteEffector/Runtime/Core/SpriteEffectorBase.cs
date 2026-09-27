// LostOasis.SpriteEffector — SpriteEffectorBase.cs
// The shared driver behind Sprite Effector (UI) and Sprite Effector (3D).
//
// Design notes:
//  * The source geometry is re-read every evaluation and the effect stack always starts from
//    that pristine copy, so effects never compound frame over frame.
//  * The grid is only as big as the stack actually needs. With Auto Grid on, a sprite carrying
//    nothing but whole-sprite effects still renders as a single quad; adding a Ripple raises it
//    to the resolution that module asks for.
//  * Everything is [ExecuteAlways] and hooks EditorApplication.update, so animation plays in the
//    scene view without entering play mode.
using System;
using System.Collections.Generic;
using UnityEngine;
using LostOasis.TextEffector;

namespace LostOasis.SpriteEffector
{
    [ExecuteAlways]
    public abstract class SpriteEffectorBase : MonoBehaviour
    {
        // ------------------------------------------------------------------ serialized

        [SerializeReference] internal List<SpriteEffectorModule> m_Modules = new List<SpriteEffectorModule>();

        [SerializeField] LOUpdateMode m_UpdateMode = LOUpdateMode.LateUpdate;
        [SerializeField] LOTimeSource m_TimeSource = LOTimeSource.Scaled;
        [SerializeField] float m_TimeScale = 1f;
        [SerializeField] bool m_AnimateInEditMode = true;
        [SerializeField] int m_Seed = 1337;

        [Tooltip("Evaluate at most this many times per second. 0 = every frame. Great battery saver on mobile.")]
        [SerializeField, Range(0f, 120f)] float m_MaxUpdateRate = 0f;

        [Tooltip("Horizontal subdivisions of the sprite. More cells means smoother bending and more vertices.")]
        [SerializeField, Range(1, 64)] int m_Columns = 1;

        [Tooltip("Vertical subdivisions of the sprite.")]
        [SerializeField, Range(1, 64)] int m_Rows = 1;

        [Tooltip("Raises the grid to whatever the current effects need. Turn this off to pin the grid by hand.")]
        [SerializeField] bool m_AutoGrid = true;

        [SerializeField] SpriteEffectorLayerSet m_Layers = new SpriteEffectorLayerSet();

        // ------------------------------------------------------------------ runtime state

        protected readonly SpriteEffectContext m_Ctx = new SpriteEffectContext();
        protected readonly SpriteMeshSource m_Source = new SpriteMeshSource();
        protected readonly SpriteEffectorMeshBuilder m_Builder = new SpriteEffectorMeshBuilder();

        int[] m_Order = Array.Empty<int>();
        bool m_OrderDirty = true;
        bool m_InsideUpdate;

        float m_Time;
        float m_LastRealTime;
        float m_Accum;
        float m_PendingDelta;

        int m_ResolvedColumns = 1;
        int m_ResolvedRows = 1;

        /// <summary>Set this when Time Source is Manual. Also used by the editor time scrubber.</summary>
        public float ManualTime { get; set; }

        // ------------------------------------------------------------------ public API

        public IReadOnlyList<SpriteEffectorModule> Modules => m_Modules;
        public SpriteEffectorLayerSet Layers => m_Layers;
        public SpriteEffectContext Context => m_Ctx;

        public LOUpdateMode UpdateMode { get => m_UpdateMode; set => m_UpdateMode = value; }
        public LOTimeSource TimeSource { get => m_TimeSource; set => m_TimeSource = value; }
        public float TimeScale { get => m_TimeScale; set => m_TimeScale = value; }
        public float CurrentTime => m_Time;
        public int Seed { get => m_Seed; set { m_Seed = value; SetDirty(); } }

        /// <summary>Grid actually used last frame, after Auto Grid and the cell ceiling.</summary>
        public Vector2Int ResolvedGrid => new Vector2Int(m_ResolvedColumns, m_ResolvedRows);

        public int Columns { get => m_Columns; set { m_Columns = Mathf.Clamp(value, 1, 64); SetDirty(); } }
        public int Rows { get => m_Rows; set { m_Rows = Mathf.Clamp(value, 1, 64); SetDirty(); } }
        public bool AutoGrid { get => m_AutoGrid; set { m_AutoGrid = value; SetDirty(); } }

        /// <summary>Copies emitted by the layer stack last frame, the sprite itself included.</summary>
        public int LastPassCount => m_Builder.PassCount;
        public int LastVertexCount => m_Builder.VertexCount;

        /// <summary>Adds a module and returns it, so you can configure it inline.</summary>
        public T AddModule<T>() where T : SpriteEffectorModule, new()
        {
            var m = new T();
            m_Modules.Add(m);
            SetDirty();
            return m;
        }

        public void AddModule(SpriteEffectorModule module)
        {
            if (module == null) return;
            m_Modules.Add(module);
            SetDirty();
        }

        public bool RemoveModule(SpriteEffectorModule module)
        {
            bool r = m_Modules.Remove(module);
            if (r) SetDirty();
            return r;
        }

        public T GetModule<T>() where T : SpriteEffectorModule
        {
            for (int i = 0; i < m_Modules.Count; i++)
                if (m_Modules[i] is T t) return t;
            return null;
        }

        public void ClearModules()
        {
            m_Modules.Clear();
            SetDirty();
        }

        /// <summary>
        /// Applies a preset at RUNTIME. Modules and layers are deep-cloned through JsonUtility so
        /// several live sprites can share one preset asset without also sharing mutable state.
        /// </summary>
        public void ApplyPreset(SpriteEffectorPreset preset)
        {
            if (preset == null) return;

            m_Modules.Clear();
            for (int i = 0; i < preset.modules.Count; i++)
            {
                var m = preset.modules[i];
                if (m == null) continue;
                var clone = (SpriteEffectorModule)JsonUtility.FromJson(JsonUtility.ToJson(m), m.GetType());
                if (clone != null) m_Modules.Add(clone);
            }

            if (preset.includeLayers && preset.layers != null)
            {
                m_Layers = JsonUtility.FromJson<SpriteEffectorLayerSet>(JsonUtility.ToJson(preset.layers))
                           ?? new SpriteEffectorLayerSet();
            }
            if (preset.includeGrid)
            {
                m_Columns = Mathf.Clamp(preset.columns, 1, 64);
                m_Rows = Mathf.Clamp(preset.rows, 1, 64);
                m_AutoGrid = preset.autoGrid;
            }

            SetDirty();
            Refresh();
        }

        /// <summary>Marks the stack dirty. The next evaluation re-sorts modules and re-cuts the grid.</summary>
        public void SetDirty() => m_OrderDirty = true;

        /// <summary>Resets the internal clock. Useful for replaying reveal effects.</summary>
        public void ResetTime()
        {
            m_Time = 0f;
            ManualTime = 0f;
            m_LastRealTime = Now();
        }

        /// <summary>Rebuilds and redraws immediately.</summary>
        public void Refresh()
        {
            SetDirty();
            RequestRebuild();
        }

        // ------------------------------------------------------------------ subclass contract

        /// <summary>Fill the source with the quads to deform. Return false when there is nothing to draw.</summary>
        protected abstract bool CollectSource(SpriteMeshSource source);

        /// <summary>Upload whatever the builder produced.</summary>
        protected abstract void PushResult(SpriteEffectorMeshBuilder builder);

        /// <summary>Called when the source has no geometry — hide anything already on screen.</summary>
        protected abstract void ClearResult();

        /// <summary>Ask the host to run an evaluation. UGUI defers to the canvas rebuild; 3D runs it now.</summary>
        protected abstract void RequestRebuild();

        /// <summary>True for the UGUI driver. Modules read it through the context.</summary>
        protected abstract bool IsUI { get; }

        // ------------------------------------------------------------------ unity lifecycle

        protected virtual void OnEnable()
        {
            m_LastRealTime = Now();
            SetDirty();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
            UnityEditor.EditorApplication.update += EditorTick;
#endif
            RequestRebuild();
        }

        protected virtual void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
#endif
            ClearResult();
        }

        protected virtual void Update()
        {
            if (!Application.isPlaying) return;
            if (m_UpdateMode == LOUpdateMode.Update) Tick();
        }

        protected virtual void LateUpdate()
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
                // Still evaluate once so static effects show, but do not advance time.
                RequestRebuild();
                return;
            }

            Tick();
            UnityEditor.SceneView.RepaintAll();
            if (IsUI) UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif

        protected virtual void OnValidate()
        {
            m_TimeScale = Mathf.Max(0f, m_TimeScale);
            m_Columns = Mathf.Clamp(m_Columns, 1, 64);
            m_Rows = Mathf.Clamp(m_Rows, 1, 64);
            for (int i = 0; i < m_Modules.Count; i++) m_Modules[i]?.OnValidateModule();
            m_Layers.OnValidateLayers();
            SetDirty();
        }

        // ------------------------------------------------------------------ time

        float Now()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) return (float)UnityEditor.EditorApplication.timeSinceStartup;
#endif
            return Time.realtimeSinceStartup;
        }

        float RealDelta()
        {
            float n = Now();
            float d = n - m_LastRealTime;
            m_LastRealTime = n;
            return d;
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

            float scaled = dt * m_TimeScale;
            m_Time += scaled;
            m_PendingDelta += scaled;

            if (m_MaxUpdateRate > 0f)
            {
                m_Accum += dt;
                float step = 1f / m_MaxUpdateRate;
                if (m_Accum < step) return;
                m_Accum = 0f;
            }

            RequestRebuild();
        }

        // ------------------------------------------------------------------ core

        /// <summary>
        /// Runs the whole stack once and leaves the result in the builder. Returns false when
        /// there was nothing to draw, in which case the caller should clear its output.
        /// </summary>
        protected bool BuildFrame()
        {
            if (m_InsideUpdate) return false;
            m_InsideUpdate = true;
            try
            {
                m_Source.Clear();
                if (!CollectSource(m_Source) || m_Source.QuadCount == 0) return false;

                if (m_OrderDirty) RebuildOrder();
                ResolveGrid(out int columns, out int rows);
                m_ResolvedColumns = columns;
                m_ResolvedRows = rows;

                SpriteGrid.Build(m_Source, columns, rows, m_Seed, m_Ctx);
                if (m_Ctx.cellCount == 0) return false;

                // Start from the pristine copy every frame; effects must never compound.
                Array.Copy(m_Ctx.baseVertices, m_Ctx.vertices, m_Ctx.vertexCount);
                Array.Copy(m_Ctx.baseColors, m_Ctx.colors, m_Ctx.vertexCount);

                m_Ctx.time = m_TimeSource == LOTimeSource.Manual ? ManualTime : m_Time;
                m_Ctx.deltaTime = m_PendingDelta;
                m_Ctx.seed = m_Seed;
                m_Ctx.isUI = IsUI;
#if UNITY_EDITOR
                m_Ctx.isEditMode = !Application.isPlaying;
#else
                m_Ctx.isEditMode = false;
#endif
                m_PendingDelta = 0f;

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

                m_Builder.Begin();
                m_Layers.Render(m_Ctx, m_Builder);
                return m_Builder.VertexCount > 0;
            }
            finally
            {
                m_InsideUpdate = false;
            }
        }

        /// <summary>Build + push in one go. This is what the 3D driver calls; the UGUI one splits it.</summary>
        protected void Evaluate()
        {
            if (BuildFrame()) PushResult(m_Builder);
            else ClearResult();
        }

        void ResolveGrid(out int columns, out int rows)
        {
            columns = Mathf.Clamp(m_Columns, 1, 64);
            rows = Mathf.Clamp(m_Rows, 1, 64);
            if (!m_AutoGrid) return;

            for (int i = 0; i < m_Modules.Count; i++)
            {
                var m = m_Modules[i];
                if (m == null || !m.Enabled || m.Weight <= 0f) continue;
                Vector2Int need = m.MinimumGrid;
                if (need.x > columns) columns = Mathf.Min(64, need.x);
                if (need.y > rows) rows = Mathf.Min(64, need.y);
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
    }
}
