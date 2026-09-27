// LostOasis.SpriteEffector — SpriteEffector3D.cs
// Sprite Effector (3D). The world-space twin of Sprite Effector (UI).
//
// Design notes:
//  * A SpriteRenderer cannot have its mesh touched, and Unity refuses to put a MeshRenderer on
//    the same GameObject as one, so the deformed sprite is drawn by a hidden child holding the
//    MeshFilter / MeshRenderer pair. The child is HideAndDontSave: it never enters the hierarchy,
//    never gets serialised into the scene or a prefab, and disappears with the component.
//  * Drop this next to an existing SpriteRenderer and it follows that renderer's sprite, colour,
//    flip, material and sorting, then hides the original with forceRenderingOff — a runtime-only
//    flag, so the scene file is never touched. Delete the effector and the sprite is back.
//  * Z is real here. Extrude in Depth mode, Perspective in True Z mode and the Depth module all
//    write genuine depth for the scene camera to project.
using UnityEngine;
using UnityEngine.Rendering;

namespace LostOasis.SpriteEffector
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Lost Oasis/Sprite Effector (3D)")]
    [HelpURL("https://lostoasis.dev/spriteeffector")]
    public class SpriteEffector3D : SpriteEffectorBase
    {
        const string kChildName = "[LO Sprite Mesh]";

        static readonly int ID_MainTex = Shader.PropertyToID("_MainTex");
        static readonly int ID_BaseMap = Shader.PropertyToID("_BaseMap");

        // ------------------------------------------------------------------ serialized

        [Tooltip("Sprite to draw. Leave empty to follow the SpriteRenderer on this GameObject.")]
        [SerializeField] Sprite m_Sprite;

        [Tooltip("Multiplied onto every vertex before the effects run.")]
        [SerializeField] Color m_Color = Color.white;

        [SerializeField] bool m_FlipX;
        [SerializeField] bool m_FlipY;

        [Tooltip("Leave empty to use the SpriteRenderer's material, or a built-in unlit sprite material when there is none.")]
        [SerializeField] Material m_Material;

        [Tooltip("Follow the SpriteRenderer on this object and hide it, so the sprite is not drawn twice. " +
                 "This uses forceRenderingOff, which is a runtime flag — the scene file is never modified.")]
        [SerializeField] bool m_AdoptSpriteRenderer = true;

        [Tooltip("Sorting layer for the generated mesh. Ignored while a SpriteRenderer is being followed.")]
        [SerializeField] string m_SortingLayer = "Default";
        [SerializeField] int m_SortingOrder;

        [Tooltip("Casts and receives shadows. Off is the right default for a flat sprite.")]
        [SerializeField] bool m_CastShadows;

        // ------------------------------------------------------------------ runtime state

        SpriteRenderer m_SpriteRenderer;
        Transform m_Child;
        MeshFilter m_Filter;
        MeshRenderer m_Renderer;
        MaterialPropertyBlock m_Block;
        Mesh m_Mesh;

        static Material s_DefaultMaterial;

        Texture m_LastTexture;

        protected override bool IsUI => false;

        // ------------------------------------------------------------------ public API

        /// <summary>The sprite actually drawn: the explicit one, or the followed SpriteRenderer's.</summary>
        public Sprite ResolvedSprite
        {
            get
            {
                if (m_Sprite != null) return m_Sprite;
                if (m_SpriteRenderer == null) m_SpriteRenderer = GetComponent<SpriteRenderer>();
                return m_SpriteRenderer != null ? m_SpriteRenderer.sprite : null;
            }
        }

        public Sprite Sprite
        {
            get => m_Sprite;
            set { m_Sprite = value; Refresh(); }
        }

        public Color Color
        {
            get => m_Color;
            set { m_Color = value; Refresh(); }
        }

        /// <summary>The generated mesh's renderer. Lives on a hidden child, so do not cache it across enables.</summary>
        public MeshRenderer GeneratedRenderer => m_Renderer;

        // ------------------------------------------------------------------ lifecycle

        protected override void OnEnable()
        {
            m_SpriteRenderer = GetComponent<SpriteRenderer>();
            m_Block ??= new MaterialPropertyBlock();

            EnsureChild();
            ApplyAdoption();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ReleaseAdoption();
            DestroyChild();
        }

        void OnDestroy()
        {
            ReleaseAdoption();
            DestroyChild();
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            m_SortingOrder = Mathf.Clamp(m_SortingOrder, -32768, 32767);

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                // OnValidate can run mid-deserialisation, which is not a safe moment to create
                // GameObjects or meshes. Defer to the next editor tick instead.
                UnityEditor.EditorApplication.delayCall += () =>
                {
                    if (this == null || !isActiveAndEnabled) return;
                    m_SpriteRenderer = GetComponent<SpriteRenderer>();
                    ApplyAdoption();
                    RequestRebuild();
                };
                return;
            }
#endif
            if (!isActiveAndEnabled) return;
            ApplyAdoption();
            RequestRebuild();
        }

        protected override void RequestRebuild()
        {
            if (!isActiveAndEnabled) return;
            Evaluate();
        }

        // ------------------------------------------------------------------ source / result

        protected override bool CollectSource(SpriteMeshSource source)
        {
            Sprite s = ResolvedSprite;
            if (s == null) return false;

            Rect rect = s.rect;
            if (rect.width < 1e-4f || rect.height < 1e-4f) return false;

            float ppu = Mathf.Max(1e-4f, s.pixelsPerUnit);
            float w = rect.width / ppu;
            float h = rect.height / ppu;

            // Sprite.pivot is in pixels inside the rect, so the quad is laid out around it rather
            // than around its own centre. That is what keeps the effector lined up with the
            // SpriteRenderer it replaced.
            float px = s.pivot.x / rect.width;
            float py = s.pivot.y / rect.height;

            float x0 = -px * w, x1 = (1f - px) * w;
            float y0 = -py * h, y1 = (1f - py) * h;

            // Always the full rect, never sprite.vertices: a tight mesh has no usable grid in it.
            var tex = s.texture;
            Rect tr = s.textureRect;
            float iw = tex != null && tex.width > 0 ? 1f / tex.width : 1f;
            float ih = tex != null && tex.height > 0 ? 1f / tex.height : 1f;

            float u0 = tr.xMin * iw, u1 = tr.xMax * iw;
            float v0 = tr.yMin * ih, v1 = tr.yMax * ih;

            bool flipX = m_FlipX, flipY = m_FlipY;
            if (Following) { flipX ^= m_SpriteRenderer.flipX; flipY ^= m_SpriteRenderer.flipY; }
            if (flipX) { float t = u0; u0 = u1; u1 = t; }
            if (flipY) { float t = v0; v0 = v1; v1 = t; }

            Color tint = m_Color;
            if (Following) tint *= m_SpriteRenderer.color;

            source.AddQuad(
                new Vector3(x0, y0, 0f), new Vector3(x0, y1, 0f),
                new Vector3(x1, y1, 0f), new Vector3(x1, y0, 0f),
                new Vector2(u0, v0), new Vector2(u0, v1),
                new Vector2(u1, v1), new Vector2(u1, v0),
                tint);

            return true;
        }

        protected override void PushResult(SpriteEffectorMeshBuilder builder)
        {
            EnsureChild();
            if (m_Mesh == null) return;

            var format = builder.VertexCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m_Mesh.Clear();
            if (m_Mesh.indexFormat != format) m_Mesh.indexFormat = format;

            m_Mesh.SetVertices(builder.vertices);
            m_Mesh.SetColors(builder.colors);
            m_Mesh.SetUVs(0, builder.uvs);
            m_Mesh.SetTriangles(builder.triangles, 0, true);

            SyncRenderer();
        }

        protected override void ClearResult()
        {
            if (m_Mesh != null) m_Mesh.Clear();
        }

        // ------------------------------------------------------------------ renderer plumbing

        bool Following => m_AdoptSpriteRenderer && m_SpriteRenderer != null;

        void EnsureChild()
        {
            if (m_Child == null)
            {
                var go = new GameObject(kChildName)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    layer = gameObject.layer
                };
                m_Child = go.transform;
                m_Child.SetParent(transform, false);
                m_Child.localPosition = Vector3.zero;
                m_Child.localRotation = Quaternion.identity;
                m_Child.localScale = Vector3.one;

                m_Filter = go.AddComponent<MeshFilter>();
                m_Renderer = go.AddComponent<MeshRenderer>();
                m_Renderer.lightProbeUsage = LightProbeUsage.Off;
                m_Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                m_Renderer.allowOcclusionWhenDynamic = false;
            }

            if (m_Mesh == null)
            {
                m_Mesh = new Mesh { name = "LO Sprite Effector", hideFlags = HideFlags.HideAndDontSave };
                m_Mesh.MarkDynamic();
            }
            if (m_Filter != null && m_Filter.sharedMesh != m_Mesh) m_Filter.sharedMesh = m_Mesh;
        }

        void DestroyChild()
        {
            SafeDestroy(m_Mesh);
            if (m_Child != null) SafeDestroy(m_Child.gameObject);
            m_Mesh = null;
            m_Child = null;
            m_Filter = null;
            m_Renderer = null;
            m_LastTexture = null;
        }

        static void SafeDestroy(Object o)
        {
            if (o == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying) { DestroyImmediate(o); return; }
#endif
            Destroy(o);
        }

        void SyncRenderer()
        {
            if (m_Renderer == null) return;

            if (m_Child != null && m_Child.gameObject.layer != gameObject.layer)
                m_Child.gameObject.layer = gameObject.layer;

            Material mat = m_Material;
            if (mat == null && Following) mat = m_SpriteRenderer.sharedMaterial;
            if (mat == null) mat = DefaultMaterial();
            if (mat != null && m_Renderer.sharedMaterial != mat) m_Renderer.sharedMaterial = mat;

            m_Renderer.shadowCastingMode = m_CastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            m_Renderer.receiveShadows = m_CastShadows;

            if (Following)
            {
                m_Renderer.sortingLayerID = m_SpriteRenderer.sortingLayerID;
                m_Renderer.sortingOrder = m_SpriteRenderer.sortingOrder;
            }
            else
            {
                if (!string.IsNullOrEmpty(m_SortingLayer)) m_Renderer.sortingLayerName = m_SortingLayer;
                m_Renderer.sortingOrder = m_SortingOrder;
            }

            // The sprite texture has to travel through a property block: Sprites-Default carries no
            // texture of its own — the SpriteRenderer normally injects it — and going through a
            // block means every effected sprite in the scene can still share the one material.
            Sprite s = ResolvedSprite;
            Texture tex = s != null ? s.texture : null;
            if (tex == null || tex == m_LastTexture) return;

            m_Block ??= new MaterialPropertyBlock();
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetTexture(ID_MainTex, tex);
            if (mat != null && mat.HasProperty(ID_BaseMap)) m_Block.SetTexture(ID_BaseMap, tex);
            m_Renderer.SetPropertyBlock(m_Block);
            m_LastTexture = tex;
        }

        void ApplyAdoption()
        {
            if (m_SpriteRenderer == null) m_SpriteRenderer = GetComponent<SpriteRenderer>();
            if (m_SpriteRenderer == null) return;
            // forceRenderingOff is not serialised, so hiding the original never dirties the scene.
            m_SpriteRenderer.forceRenderingOff = m_AdoptSpriteRenderer;
        }

        void ReleaseAdoption()
        {
            if (m_SpriteRenderer != null) m_SpriteRenderer.forceRenderingOff = false;
        }

        static Material DefaultMaterial()
        {
            if (s_DefaultMaterial != null) return s_DefaultMaterial;

            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (sh == null) sh = Shader.Find("UI/Default");
            if (sh == null) return null;

            s_DefaultMaterial = new Material(sh)
            {
                name = "LO Sprite Effector Default",
                hideFlags = HideFlags.HideAndDontSave
            };
            return s_DefaultMaterial;
        }
    }
}
