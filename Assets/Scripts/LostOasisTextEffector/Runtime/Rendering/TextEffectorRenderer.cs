// LostOasis.TextEffector — TextEffectorRenderer.cs
//
// Renders the generated layers (extrusion, shadow, mirror, outline).
//
// v1.1 rewrite: every pass is appended into ONE merged mesh per (group, material) instead of
// getting its own GameObject. That means:
//   * the whole layer stack costs 1-2 draw calls instead of one per copy, so a 24-step
//     extrusion is now cheaper than the old 6-step one,
//   * painter order is simply the order passes are emitted, so no sibling-index juggling,
//   * the world-space and Canvas paths share all of the geometry code, which is what was
//     quietly broken before.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;

namespace LostOasis.TextEffector
{
    public class TextEffectorRenderer
    {
        // ------------------------------------------------------------------ types

        class Source
        {
            public Material material;
            public Texture texture;
            public int vertexCount;
            public Vector2[] uv0;
            public Vector2[] uv1;
            public Vector3[] normals;
            public Vector4[] tangents;
            public int[] triangles;
            public bool valid;
        }

        class Batch
        {
            public GameObject go;
            public TextEffectorLayerGraphic graphic;   // Canvas path
            public MeshFilter filter;                  // world path
            public MeshRenderer renderer;              // world path
            public Mesh mesh;

            public readonly List<Vector3> verts = new List<Vector3>(512);
            public readonly List<Color32> cols = new List<Color32>(512);
            public readonly List<Vector2> uv0 = new List<Vector2>(512);
            public readonly List<Vector2> uv1 = new List<Vector2>(512);
            public readonly List<Vector3> normals = new List<Vector3>(0);
            public readonly List<Vector4> tangents = new List<Vector4>(0);
            public readonly List<int> tris = new List<int>(1024);

            public bool usesNormals, usesTangents;

            public void Reset()
            {
                verts.Clear(); cols.Clear(); uv0.Clear(); uv1.Clear();
                normals.Clear(); tangents.Clear(); tris.Clear();
                usesNormals = usesTangents = false;
            }
        }

        const string kBackName = "[LO Layers Back]";
        const string kFrontName = "[LO Layers Front]";
        const int kMaxUInt16Verts = 65000;

        // ------------------------------------------------------------------ state

        TMP_Text m_Text;
        Renderer m_HostRenderer;
        bool m_IsUGUI;

        Transform m_BackRoot, m_FrontRoot;
        Source[] m_Sources = System.Array.Empty<Source>();
        Batch[] m_BackBatches = System.Array.Empty<Batch>();
        Batch[] m_FrontBatches = System.Array.Empty<Batch>();

        int m_MeshCount;
        bool m_StructureDirty = true;
        bool m_Drawing;

        public int MaterialCount => m_MeshCount;

        // ------------------------------------------------------------------ lifecycle

        public void Init(TextEffector owner, TMP_Text text)
        {
            if (!ReferenceEquals(m_Text, text))
            {
                m_Text = text;
                m_HostRenderer = null;
                m_StructureDirty = true;
            }
            m_IsUGUI = text is TextMeshProUGUI;
        }

        public void MarkStructureDirty() => m_StructureDirty = true;

        public void Reparent()
        {
            // Dispose first: the batch meshes are HideAndDontSave objects that the roots do not own,
            // so dropping the arrays without destroying them leaks a Mesh per batch.
            DisposeBatches(m_BackBatches);
            DisposeBatches(m_FrontBatches);
            m_BackBatches = System.Array.Empty<Batch>();
            m_FrontBatches = System.Array.Empty<Batch>();
            DestroyRoot(ref m_BackRoot);
            DestroyRoot(ref m_FrontRoot);
            m_StructureDirty = true;
        }

        public void Dispose()
        {
            DisposeBatches(m_BackBatches);
            DisposeBatches(m_FrontBatches);
            m_BackBatches = System.Array.Empty<Batch>();
            m_FrontBatches = System.Array.Empty<Batch>();
            DestroyRoot(ref m_BackRoot);
            DestroyRoot(ref m_FrontRoot);
            m_MeshCount = 0;
            m_StructureDirty = true;
        }

        public void HideAll()
        {
            SetGroupActive(m_BackBatches, false);
            SetGroupActive(m_FrontBatches, false);
        }

        // ------------------------------------------------------------------ frame

        /// <summary>Call once per evaluation before any Draw. Returns false if layers cannot be rendered.</summary>
        public bool Begin(TextEffectContext ctx)
        {
            if (m_Text == null || ctx.textInfo == null) return false;
            EnsureSources(ctx);
            if (m_MeshCount == 0) return false;

            for (int i = 0; i < m_BackBatches.Length; i++) m_BackBatches[i]?.Reset();
            for (int i = 0; i < m_FrontBatches.Length; i++) m_FrontBatches[i]?.Reset();
            m_Drawing = true;
            return true;
        }

        /// <summary>Appends one transformed, recoloured copy of the glyph mesh.</summary>
        public void Draw(TextEffectContext ctx, in LOLayerDraw d)
        {
            if (!m_Drawing) return;

            bool grad = d.gradMaxY > d.gradMinY + 1e-5f;
            float invGrad = grad ? 1f / (d.gradMaxY - d.gradMinY) : 0f;

            for (int m = 0; m < m_MeshCount; m++)
            {
                var src = m_Sources[m];
                if (src == null || !src.valid) continue;

                var srcVerts = m < ctx.vertices.Length ? ctx.vertices[m] : null;
                var srcCols = m < ctx.colors.Length ? ctx.colors[m] : null;
                if (srcVerts == null || srcCols == null) continue;

                int n = src.vertexCount;
                if (srcVerts.Length < n || srcCols.Length < n) continue;

                var batch = GetBatch(d.front, m);
                if (batch == null) continue;

                int baseIndex = batch.verts.Count;

                for (int i = 0; i < n; i++)
                {
                    Vector3 p = srcVerts[i];
                    if (d.useMatrix) p = d.pivot + d.matrix.MultiplyPoint3x4(p - d.pivot);
                    p += d.offset;

                    Color c = srcCols[i];
                    if (d.solidAmount > 0f)
                    {
                        c.r = Mathf.Lerp(c.r, d.solid.r, d.solidAmount);
                        c.g = Mathf.Lerp(c.g, d.solid.g, d.solidAmount);
                        c.b = Mathf.Lerp(c.b, d.solid.b, d.solidAmount);
                    }
                    c.r *= d.tint.r; c.g *= d.tint.g; c.b *= d.tint.b;

                    float a = c.a * d.tint.a * d.alpha;
                    if (grad)
                    {
                        float g = Mathf.Clamp01((p.y - d.gradMinY) * invGrad);
                        a *= Mathf.Lerp(d.gradAlphaMin, d.gradAlphaMax, g);
                    }
                    c.a = a;

                    batch.verts.Add(p);
                    batch.cols.Add(c);
                    batch.uv0.Add(src.uv0 != null && i < src.uv0.Length ? src.uv0[i] : Vector2.zero);
                    batch.uv1.Add(src.uv1 != null && i < src.uv1.Length ? src.uv1[i] : Vector2.zero);
                }

                if (src.normals != null && src.normals.Length >= n)
                {
                    batch.usesNormals = true;
                    for (int i = 0; i < n; i++) batch.normals.Add(src.normals[i]);
                }
                if (src.tangents != null && src.tangents.Length >= n)
                {
                    batch.usesTangents = true;
                    for (int i = 0; i < n; i++) batch.tangents.Add(src.tangents[i]);
                }

                var tris = src.triangles;
                for (int i = 0; i < tris.Length; i++) batch.tris.Add(tris[i] + baseIndex);
            }
        }

        /// <summary>Uploads everything that was drawn and hides whatever was not.</summary>
        public void End()
        {
            if (!m_Drawing) { HideAll(); return; }
            m_Drawing = false;

            EnsureRoots();
            UploadGroup(m_BackBatches, false);
            UploadGroup(m_FrontBatches, true);
            SyncRoots();
        }

        // ------------------------------------------------------------------ sources

        void EnsureSources(TextEffectContext ctx)
        {
            var ti = ctx.textInfo;
            int count = ti.meshInfo != null ? ti.meshInfo.Length : 0;

            if (!m_StructureDirty && m_MeshCount == count && m_Sources.Length == count) return;
            m_StructureDirty = false;
            m_MeshCount = count;

            if (m_Sources.Length != count) m_Sources = new Source[count];

            for (int m = 0; m < count; m++)
            {
                var s = m_Sources[m] ?? (m_Sources[m] = new Source());
                s.valid = false;

                var mi = ti.meshInfo[m];
                s.material = mi.material;
                var mesh = mi.mesh;
                if (mesh == null || mesh.vertexCount == 0) continue;

                // Read through the Mesh rather than TMP_MeshInfo so we never depend on the uv
                // array element type, which differs between TextMeshPro versions.
                s.uv0 = mesh.uv;
                s.uv1 = mesh.uv2;
                s.normals = mesh.normals;
                s.tangents = mesh.tangents;
                s.triangles = mesh.triangles;
                s.vertexCount = mesh.vertexCount;
                s.texture = s.material != null ? s.material.mainTexture : null;
                s.valid = s.triangles != null && s.triangles.Length > 0;
            }

            ResizeGroup(ref m_BackBatches, count);
            ResizeGroup(ref m_FrontBatches, count);
        }

        void ResizeGroup(ref Batch[] group, int count)
        {
            if (group.Length == count) return;
            for (int i = count; i < group.Length; i++) DestroyBatch(group[i]);
            var next = new Batch[count];
            for (int i = 0; i < count && i < group.Length; i++) next[i] = group[i];
            group = next;
        }

        Batch GetBatch(bool front, int materialIndex)
        {
            var group = front ? m_FrontBatches : m_BackBatches;
            if (materialIndex < 0 || materialIndex >= group.Length) return null;
            return group[materialIndex] ?? (group[materialIndex] = new Batch());
        }

        // ------------------------------------------------------------------ upload

        void UploadGroup(Batch[] group, bool front)
        {
            Transform root = front ? m_FrontRoot : m_BackRoot;

            for (int m = 0; m < group.Length; m++)
            {
                var b = group[m];
                if (b == null) continue;

                if (b.verts.Count == 0 || b.tris.Count == 0)
                {
                    SetBatchVisible(b, false);
                    continue;
                }

                if (root == null) continue;
                EnsureBatchObject(b, root, front, m);
                if (b.mesh == null) continue;

                var format = b.verts.Count > kMaxUInt16Verts ? IndexFormat.UInt32 : IndexFormat.UInt16;
                b.mesh.Clear();
                if (b.mesh.indexFormat != format) b.mesh.indexFormat = format;

                b.mesh.SetVertices(b.verts);
                b.mesh.SetColors(b.cols);
                b.mesh.SetUVs(0, b.uv0);
                b.mesh.SetUVs(1, b.uv1);
                if (b.usesNormals && b.normals.Count == b.verts.Count) b.mesh.SetNormals(b.normals);
                if (b.usesTangents && b.tangents.Count == b.verts.Count) b.mesh.SetTangents(b.tangents);
                b.mesh.SetTriangles(b.tris, 0, true);

                SetBatchVisible(b, true);

                var src = m_Sources[m];
                if (m_IsUGUI)
                {
                    b.graphic.SetSourceMaterial(src.material, src.texture);
                    b.graphic.PushMesh(b.mesh);
                }
                else if (b.renderer != null)
                {
                    b.renderer.sharedMaterial = src.material;
                    if (m_HostRenderer == null && m_Text != null) m_HostRenderer = m_Text.GetComponent<Renderer>();
                    if (m_HostRenderer != null)
                    {
                        b.renderer.sortingLayerID = m_HostRenderer.sortingLayerID;
                        b.renderer.sortingOrder = m_HostRenderer.sortingOrder + (front ? 1 : -1);
                    }
                }
            }
        }

        void EnsureBatchObject(Batch b, Transform root, bool front, int materialIndex)
        {
            if (b.go != null)
            {
                if (b.go.transform.parent != root) b.go.transform.SetParent(root, false);
            }
            else
            {
                var go = new GameObject($"LO_{(front ? "Front" : "Back")}_{materialIndex}");
                go.hideFlags = HideFlags.HideAndDontSave;
                if (m_Text != null) go.layer = m_Text.gameObject.layer;

                if (m_IsUGUI)
                {
                    // CanvasRenderer first: Graphic dereferences it during Awake, and RequireComponent
                    // is not guaranteed to have run yet on a GameObject built this same frame.
                    var rt = go.AddComponent<RectTransform>();
                    go.AddComponent<CanvasRenderer>();
                    rt.SetParent(root, false);
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    rt.localScale = Vector3.one;
                    rt.localRotation = Quaternion.identity;

                    b.graphic = go.AddComponent<TextEffectorLayerGraphic>();
                    b.graphic.EnsureRenderer();
                    b.graphic.raycastTarget = false;
                }
                else
                {
                    go.transform.SetParent(root, false);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.identity;
                    go.transform.localScale = Vector3.one;

                    b.filter = go.AddComponent<MeshFilter>();
                    b.renderer = go.AddComponent<MeshRenderer>();
                    b.renderer.shadowCastingMode = ShadowCastingMode.Off;
                    b.renderer.receiveShadows = false;
                    b.renderer.lightProbeUsage = LightProbeUsage.Off;
                    b.renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    b.renderer.allowOcclusionWhenDynamic = false;
                }

                b.go = go;
            }

            if (b.mesh == null)
            {
                b.mesh = new Mesh { name = "LO Layer Batch", hideFlags = HideFlags.HideAndDontSave };
                b.mesh.MarkDynamic();
                if (b.filter != null) b.filter.sharedMesh = b.mesh;
            }
            else if (b.filter != null && b.filter.sharedMesh != b.mesh)
            {
                b.filter.sharedMesh = b.mesh;
            }
        }

        // ------------------------------------------------------------------ roots

        void EnsureRoots()
        {
            if (m_Text == null) return;

            if (m_IsUGUI)
            {
                Transform parent = m_Text.transform.parent;
                if (parent == null)
                {
                    // Nothing to be a sibling of. Layers still render, but always in front.
                    if (m_BackRoot == null) m_BackRoot = CreateRoot(kBackName, m_Text.transform, true);
                    if (m_FrontRoot == null) m_FrontRoot = CreateRoot(kFrontName, m_Text.transform, true);
                    return;
                }

                if (m_BackRoot == null || m_BackRoot.parent != parent)
                {
                    DestroyRoot(ref m_BackRoot);
                    m_BackRoot = CreateRoot(kBackName, parent, true);
                }
                if (m_FrontRoot == null || m_FrontRoot.parent != parent)
                {
                    DestroyRoot(ref m_FrontRoot);
                    m_FrontRoot = CreateRoot(kFrontName, parent, true);
                }
            }
            else
            {
                if (m_BackRoot == null) m_BackRoot = CreateRoot(kBackName, m_Text.transform, false);
                if (m_FrontRoot == null) m_FrontRoot = CreateRoot(kFrontName, m_Text.transform, false);
            }
        }

        Transform CreateRoot(string name, Transform parent, bool rect)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.HideAndDontSave;
            if (m_Text != null) go.layer = m_Text.gameObject.layer;

            Transform t;
            if (rect)
            {
                var rt = go.AddComponent<RectTransform>();
                rt.SetParent(parent, false);
                t = rt;
            }
            else
            {
                go.transform.SetParent(parent, false);
                t = go.transform;
            }
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            return t;
        }

        void SyncRoots()
        {
            if (m_Text == null || !m_IsUGUI) return;
            if (m_Text.transform.parent == null) return;

            var srcRt = m_Text.transform as RectTransform;
            if (srcRt == null) return;

            // Canvas children draw in sibling order, so the "behind" container must sit directly
            // before the text and the "front" container directly after it. Compare against the
            // text index each time so the containers settle instead of drifting.
            if (m_BackRoot is RectTransform brt)
            {
                CopyRect(srcRt, brt);
                int ti = m_Text.transform.GetSiblingIndex();
                int bi = brt.GetSiblingIndex();
                if (bi != ti - 1) brt.SetSiblingIndex(bi < ti ? Mathf.Max(0, ti - 1) : ti);
            }

            if (m_FrontRoot is RectTransform frt)
            {
                CopyRect(srcRt, frt);
                int ti = m_Text.transform.GetSiblingIndex();
                int fi = frt.GetSiblingIndex();
                if (fi != ti + 1) frt.SetSiblingIndex(fi < ti ? ti : ti + 1);
            }
        }

        static void CopyRect(RectTransform src, RectTransform dst)
        {
            dst.anchorMin = src.anchorMin;
            dst.anchorMax = src.anchorMax;
            dst.pivot = src.pivot;
            dst.sizeDelta = src.sizeDelta;
            dst.anchoredPosition3D = src.anchoredPosition3D;
            dst.localRotation = src.localRotation;
            dst.localScale = src.localScale;
        }

        // ------------------------------------------------------------------ teardown

        void SetGroupActive(Batch[] group, bool active)
        {
            for (int i = 0; i < group.Length; i++) SetBatchVisible(group[i], active);
        }

        /// <summary>
        /// Shows or hides one batch. UGUI batches are hidden by emptying the CanvasRenderer rather than
        /// by deactivating the GameObject: Graphic.OnDisable pulls itself out of the canvas rebuild
        /// queues, and this runs from inside TMP's text-changed callback, which UGUI raises while it is
        /// walking those queues. An empty CanvasRenderer draws nothing, so the result is the same.
        /// </summary>
        void SetBatchVisible(Batch b, bool visible)
        {
            if (b?.go == null) return;

            if (m_IsUGUI)
            {
                if (!visible) b.graphic?.ClearMesh();
                if (!b.go.activeSelf) b.go.SetActive(true);
                return;
            }

            if (b.go.activeSelf != visible) b.go.SetActive(visible);
        }

        static void DisposeBatches(Batch[] group)
        {
            for (int i = 0; i < group.Length; i++) DestroyBatch(group[i]);
        }

        static void DestroyBatch(Batch b)
        {
            if (b == null) return;
            SafeDestroy(b.mesh);
            if (b.go != null) SafeDestroy(b.go);
            b.mesh = null; b.go = null; b.graphic = null; b.filter = null; b.renderer = null;
        }

        void DestroyRoot(ref Transform root)
        {
            if (root != null) SafeDestroy(root.gameObject);
            root = null;
        }

        static void SafeDestroy(Object o)
        {
            if (o == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                // Dispose() is reachable from OnDisable, which Unity can invoke from inside a
                // GameObject.SetActive() on a parent. Destroying a GameObject in that window throws
                // "Cannot destroy GameObject while it's parent is being activated or deactivated",
                // so hide it now and let the editor destroy it once the activation has settled.
                if (o is GameObject go)
                {
                    // Stop it drawing immediately. Emptying the CanvasRenderers is legal from inside a
                    // canvas rebuild loop; SetActive(false) is not, because the Graphic underneath would
                    // then try to leave the very queue UGUI is walking. Only the world-space path, which
                    // has no CanvasRenderer anywhere in the subtree, takes the SetActive route.
                    var canvasRenderers = go.GetComponentsInChildren<CanvasRenderer>(true);
                    for (int i = 0; i < canvasRenderers.Length; i++) canvasRenderers[i].Clear();
                    if (canvasRenderers.Length == 0 && go.activeSelf) go.SetActive(false);

                    UnityEditor.EditorApplication.delayCall += () =>
                    {
                        if (go != null) Object.DestroyImmediate(go);
                    };
                    return;
                }
                Object.DestroyImmediate(o);
                return;
            }
#endif
            Object.Destroy(o);
        }
    }
}
