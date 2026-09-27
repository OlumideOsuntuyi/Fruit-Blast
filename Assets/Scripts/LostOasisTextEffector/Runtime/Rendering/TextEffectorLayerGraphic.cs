// LostOasis.TextEffector — TextEffectorLayerGraphic.cs
// A MaskableGraphic that renders a mesh handed to it directly, used for the UGUI layer path so
// generated layers respect RectMask2D, Mask and canvas sorting.
//
// Graphic assumes a CanvasRenderer exists. RequireComponent normally guarantees that, but it can
// be skipped when a component is added at runtime to an object built in the same frame, and the
// base class will then null-reference. Every access here goes through EnsureRenderer().
using UnityEngine;
using UnityEngine.UI;

namespace LostOasis.TextEffector
{
    [ExecuteAlways]
    [AddComponentMenu("")]
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasRenderer))]
    public class TextEffectorLayerGraphic : MaskableGraphic
    {
        [SerializeField, HideInInspector] Material m_Source;
        Texture m_Texture;
        CanvasRenderer m_Cached;

        public override Texture mainTexture => m_Texture != null ? m_Texture : s_WhiteTexture;

        /// <summary>Never returns null on a live GameObject: adds the CanvasRenderer if it is missing.</summary>
        public CanvasRenderer EnsureRenderer()
        {
            if (m_Cached != null) return m_Cached;
            m_Cached = GetComponent<CanvasRenderer>();
            if (m_Cached == null && gameObject != null) m_Cached = gameObject.AddComponent<CanvasRenderer>();
            return m_Cached;
        }

        protected override void Awake()
        {
            EnsureRenderer();
            base.Awake();
            raycastTarget = false;
        }

        protected override void OnEnable()
        {
            EnsureRenderer();
            base.OnEnable();
        }

        /// <summary>
        /// True while UGUI is walking one of its own rebuild queues. Registering — or unregistering —
        /// a graphic from in there is an error ("Trying to add ... while we are already inside a
        /// graphic rebuild loop"), and TMP raises TEXT_CHANGED_EVENT from exactly that point, which
        /// is where the effector creates and updates these layer objects.
        /// </summary>
        static bool InRebuildLoop =>
            CanvasUpdateRegistry.IsRebuildingGraphics() || CanvasUpdateRegistry.IsRebuildingLayout();

        // This graphic never needs the rebuild pipeline: UpdateGeometry is a no-op because the mesh is
        // handed over by PushMesh, and UpdateMaterial is called from there too. Skipping the queue while
        // a loop is running therefore costs nothing — the next PushMesh does the same work directly.
        public override void SetAllDirty() { if (InRebuildLoop) return; base.SetAllDirty(); }
        public override void SetVerticesDirty() { if (InRebuildLoop) return; base.SetVerticesDirty(); }
        public override void SetMaterialDirty() { if (InRebuildLoop) return; base.SetMaterialDirty(); }
        public override void SetLayoutDirty() { if (InRebuildLoop) return; base.SetLayoutDirty(); }

        public void SetSourceMaterial(Material mat, Texture tex)
        {
            m_Texture = tex;
            if (m_Source != mat)
            {
                m_Source = mat;
                material = mat;
                SetMaterialDirty();
            }
        }

        /// <summary>Geometry is generated externally, so the built-in path is a no-op.</summary>
        protected override void OnPopulateMesh(VertexHelper vh) { vh.Clear(); }

        /// <summary>Stops Graphic from wiping the mesh we pushed.</summary>
        protected override void UpdateGeometry() { }

        protected override void UpdateMaterial()
        {
            if (!IsActive()) return;
            var cr = EnsureRenderer();
            if (cr == null) return;

            cr.materialCount = 1;
            cr.SetMaterial(materialForRendering, 0);
            cr.SetTexture(mainTexture);
        }

        public void PushMesh(Mesh mesh)
        {
            var cr = EnsureRenderer();
            if (cr == null) return;
            cr.SetMesh(mesh);
            UpdateMaterial();
        }

        public void ClearMesh()
        {
            var cr = EnsureRenderer();
            if (cr != null) cr.Clear();
        }
    }
}
