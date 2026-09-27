// LostOasis.SpriteEffector — SpriteEffectorUI.cs
// Sprite Effector (UI). Attach next to an Image (or any Graphic) on a Canvas.
//
// Design notes:
//  * This is an IMeshModifier, so it hooks the geometry the Graphic already generated instead of
//    replacing the component. Image keeps its sprite, type, colour, material and raycasting;
//    everything that reads an Image in your project keeps working.
//  * Sliced, tiled and filled Images all arrive here as a run of quads, and every one of them is
//    subdivided, so the effects work on a nine-sliced panel exactly as they do on a simple sprite.
//  * The whole layer stack lands in the same VertexHelper, so the sprite plus its shadow, outline
//    and extrusion still batch as one draw call.
using UnityEngine;
using UnityEngine.UI;

namespace LostOasis.SpriteEffector
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("Lost Oasis/Sprite Effector (UI)")]
    [HelpURL("https://lostoasis.dev/spriteeffector")]
    public class SpriteEffectorUI : SpriteEffectorBase, IMeshModifier
    {
        /// <summary>A canvas batch is indexed with 16 bit indices, so this is a hard ceiling.</summary>
        const int kMaxUIVertices = 65000;

        Graphic m_Graphic;
        VertexHelper m_ActiveVH;
        bool m_WarnedNonQuad;
        bool m_WarnedBudget;

        public Graphic Graphic
        {
            get
            {
                if (m_Graphic == null) m_Graphic = GetComponent<Graphic>();
                return m_Graphic;
            }
        }

        protected override bool IsUI => true;

        // ------------------------------------------------------------------ lifecycle

        protected override void OnEnable()
        {
            m_Graphic = GetComponent<Graphic>();
            if (m_Graphic == null)
            {
                // RequireComponent cannot be used here because Graphic is abstract, so the check
                // lives at runtime instead. Add an Image or a Raw Image first.
                Debug.LogWarning("[Lost Oasis] Sprite Effector (UI) needs an Image, Raw Image or other Graphic on the same GameObject.", this);
                enabled = false;
                return;
            }
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            // Let the Graphic regenerate its own untouched geometry.
            if (m_Graphic != null) m_Graphic.SetVerticesDirty();
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            if (m_Graphic == null) m_Graphic = GetComponent<Graphic>();
            RequestRebuild();
        }

        protected override void RequestRebuild()
        {
            var g = Graphic;
            if (g != null) g.SetVerticesDirty();
        }

        // ------------------------------------------------------------------ IMeshModifier

        /// <summary>Legacy path. Graphic always uses the VertexHelper overload.</summary>
        public void ModifyMesh(Mesh mesh) { }

        public void ModifyMesh(VertexHelper vh)
        {
            if (!isActiveAndEnabled || vh == null) return;

            m_ActiveVH = vh;
            try { Evaluate(); }
            finally { m_ActiveVH = null; }
        }

        // ------------------------------------------------------------------ source / result

        protected override bool CollectSource(SpriteMeshSource source)
        {
            var vh = m_ActiveVH;
            if (vh == null) return false;

            int count = vh.currentVertCount;
            if (count < 4) return false;

            // Every UGUI Image emits quads: four vertices in bottom-left, top-left, top-right,
            // bottom-right order with a 0-1-2 / 2-3-0 index pair. Anything else came from a
            // graphic we cannot safely re-cut, so it is passed through untouched.
            if ((count & 3) != 0 || vh.currentIndexCount != (count >> 2) * 6)
            {
                if (!m_WarnedNonQuad)
                {
                    m_WarnedNonQuad = true;
                    Debug.LogWarning($"[Lost Oasis] Sprite Effector (UI) left '{name}' alone: its graphic generated " +
                                     $"{count} vertices / {vh.currentIndexCount} indices, which is not a run of quads.", this);
                }
                return false;
            }

            var v = new UIVertex();
            for (int i = 0; i < count; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                source.AddVertex(v.position, new Vector2(v.uv0.x, v.uv0.y), v.color);
            }
            return true;
        }

        protected override void PushResult(SpriteEffectorMeshBuilder builder)
        {
            var vh = m_ActiveVH;
            if (vh == null) return;

            if (builder.VertexCount > kMaxUIVertices)
            {
                if (!m_WarnedBudget)
                {
                    m_WarnedBudget = true;
                    Debug.LogWarning($"[Lost Oasis] Sprite Effector (UI) on '{name}' would emit {builder.VertexCount} vertices, " +
                                     $"past the {kMaxUIVertices} a canvas batch can index. Layers were dropped for this frame — " +
                                     "lower the grid, the extrude steps or the outline quality.", this);
                }
                WriteBaseOnly(vh);
                return;
            }

            vh.Clear();
            for (int i = 0; i < builder.VertexCount; i++)
                vh.AddVert(builder.vertices[i], builder.colors[i], builder.uvs[i]);

            var tris = builder.triangles;
            for (int i = 0; i + 2 < tris.Count; i += 3)
                vh.AddTriangle(tris[i], tris[i + 1], tris[i + 2]);
        }

        /// <summary>
        /// Nothing to draw. Deliberately a no-op: whatever the Graphic generated is already in the
        /// VertexHelper, so leaving it alone means an Image the effector cannot re-cut still renders
        /// normally instead of vanishing.
        /// </summary>
        protected override void ClearResult() { }

        /// <summary>Fallback when the layer stack blows the vertex budget: draw the sprite, drop the layers.</summary>
        void WriteBaseOnly(VertexHelper vh)
        {
            var ctx = m_Ctx;
            if (ctx.vertexCount <= 0) { vh.Clear(); return; }

            vh.Clear();
            for (int i = 0; i < ctx.vertexCount; i++)
                vh.AddVert(ctx.vertices[i], ctx.colors[i], ctx.uv0[i]);

            for (int cell = 0; cell < ctx.cellCount; cell++)
            {
                int v = cell * 4;
                vh.AddTriangle(v + 0, v + 1, v + 2);
                vh.AddTriangle(v + 2, v + 3, v + 0);
            }
        }
    }
}
