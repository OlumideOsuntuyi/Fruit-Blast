using System.Collections;

using FruitBlast.Audio;
using FruitBlast.Quality;
using FruitBlast.UI.Farm;
using FruitBlast.UI.Liquid;

using TMPro;

using UnityEngine;

namespace FruitBlast.Board
{
    /// <summary>
    /// The Fruit Stand board: the playable cells are a gingham picnic cloth (with a stitched hem, a
    /// slightly frayed cut edge and a soft shadow) laid in a wooden fruit crate whose bottom slat is
    /// stencilled with the area's brand. Holes in the board show the crate floor.
    /// <para>
    /// Drawn by two quads with <c>FruitBlast/Board Cloth</c>, from a one-texel-per-cell mask, so a new
    /// level costs one tiny texture upload instead of repainting a large one. <see cref="BoardGraphic"/>
    /// still makes the sprite the board's SpriteMask needs; its own renderer is hidden.
    /// </para>
    /// Boots itself next to the board when the Fruit Stand look is on.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class BoardCloth : MonoBehaviour
    {
        public const string MaterialPath = "Board/BoardCloth";
        static readonly int ID_CellMask = Shader.PropertyToID("_CellMask");
        static readonly int ID_Mode = Shader.PropertyToID("_Mode");
        static readonly int ID_BoardCells = Shader.PropertyToID("_BoardCells");
        static readonly int ID_QuadCells = Shader.PropertyToID("_QuadCells");
        static readonly int ID_ClothInk = Shader.PropertyToID("_ClothInk");
        static readonly int ID_ClothBase = Shader.PropertyToID("_ClothBase");
        static readonly int ID_Stitch = Shader.PropertyToID("_Stitch");

        /// <summary>Crate margins around the board, in cells (left, right, top, bottom).</summary>
        public Vector4 crateMargin = new Vector4(0.42f, 0.42f, 0.42f, 0.95f);

        BoardGraphic board;
        SpriteRenderer boardSprite;
        Transform parts;   // holder for everything below; the board's content clear leaves it alone
        Texture2D mask;
        MeshRenderer crate, cloth;
        Material crateMat, clothMat;
        TextMeshPro stencil;
        AreaBrand brand;
        bool hasBrand;

        // juice: the trough on the bottom slat and the bonus-round flood (world-space canvases)
        Canvas troughCanvas, floodCanvas;
        LiquidGraphic troughJuice, flood;
        float troughLevel;
        Coroutine unfurl, pouring;

        /// <summary>The bottom slat's centre in world space (the juice trough sits there).</summary>
        public Vector3 SlatCentre { get; private set; }
        /// <summary>Width of the board in world units.</summary>
        public float BoardWidth { get; private set; }

        public static BoardCloth Instance { get; private set; }

        /// <summary>True for the holder of the cloth's quads, stencil and juice, which share the board's transform with the pieces.</summary>
        public static bool Owns(Transform t) => Instance != null && Instance.parts != null && t == Instance.parts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!FarmTheme.Active.IsStand) return;
            var bg = FindAnyObjectByType<BoardGraphic>();
            if (bg != null && bg.GetComponent<BoardCloth>() == null) bg.gameObject.AddComponent<BoardCloth>();
        }

        void Awake()
        {
            Instance = this;
            board = GetComponent<BoardGraphic>();
            boardSprite = GetComponent<SpriteRenderer>();
            var template = Resources.Load<Material>(MaterialPath);
            if (template == null) { Debug.LogWarning("[BoardCloth] Resources/" + MaterialPath + " is missing."); enabled = false; return; }
            parts = new GameObject("Board Cloth") { layer = gameObject.layer }.transform;
            parts.SetParent(transform, false);
            crateMat = new Material(template) { name = "Crate", hideFlags = HideFlags.DontSave };
            crateMat.SetFloat(ID_Mode, 0f);
            clothMat = new Material(template) { name = "Cloth", hideFlags = HideFlags.DontSave };
            clothMat.SetFloat(ID_Mode, 1f);
            crate = MakeQuad("Crate", crateMat, BoardLayers.Board - 2);
            cloth = MakeQuad("Cloth", clothMat, BoardLayers.Board);
            MakeStencil();
            MakeJuice();
            if (board != null) board.onResized.AddListener(Rebuild);
            GameEvents.LevelStarted += OnLevelStarted;
            GameEvents.Cascade += OnCascade;
            GameEvents.BonusRound += OnBonusRound;
            GameEvents.GameOver += OnGameOver;
            Rebuild();
        }

        void OnDestroy()
        {
            if (board != null) board.onResized.RemoveListener(Rebuild);
            GameEvents.LevelStarted -= OnLevelStarted;
            GameEvents.Cascade -= OnCascade;
            GameEvents.BonusRound -= OnBonusRound;
            GameEvents.GameOver -= OnGameOver;
            if (mask != null) Destroy(mask);
            if (crateMat != null) Destroy(crateMat);
            if (clothMat != null) Destroy(clothMat);
            if (Instance == this) Instance = null;
        }

        MeshRenderer MakeQuad(string name, Material mat, int order)
        {
            var go = new GameObject(name) { layer = gameObject.layer };
            go.transform.SetParent(parts, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = new Mesh { name = name };
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        void MakeStencil()
        {
            var go = new GameObject("Brand Stencil") { layer = gameObject.layer };
            go.transform.SetParent(parts, false);
            stencil = go.AddComponent<TextMeshPro>();
            stencil.font = FarmTheme.Active.displayFont;
            stencil.fontSize = 3.2f;
            stencil.alignment = TextAlignmentOptions.Center;
            stencil.characterSpacing = 18f;
            stencil.textWrappingMode = TextWrappingModes.NoWrap;
            stencil.color = new Color(0.17f, 0.11f, 0.07f, 0.55f);
            stencil.GetComponent<MeshRenderer>().sortingOrder = BoardLayers.Board - 1;
        }

        void OnLevelStarted(GameData data)
        {
            if (data?.data == null) return;
            brand = FarmBrands.For(FarmProgress.AreaOf(data.data.level));
            hasBrand = true;
            ApplyBrand();
            troughLevel = 0f;
            if (troughJuice != null) troughJuice.Snap(0f);
            if (flood != null) flood.Snap(0f);
            if (unfurl != null) StopCoroutine(unfurl);
            if (isActiveAndEnabled) unfurl = StartCoroutine(Unfurl());
        }

        // ── Juice ───────────────────────────────────────────────────────────

        LiquidGraphic MakeLiquidCanvas(string name, int order, out Canvas canvas)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = gameObject.layer };
            go.transform.SetParent(parts, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = order;
            canvas.additionalShaderChannels |= LiquidGraphic.Channels;
            go.transform.localScale = Vector3.one * 0.01f;       // 100 canvas units per board cell
            var liquid = go.AddComponent<LiquidGraphic>();
            liquid.raycastTarget = false;
            return liquid;
        }

        void MakeJuice()
        {
            troughJuice = MakeLiquidCanvas("Juice Trough", BoardLayers.Board - 1, out troughCanvas);
            troughJuice.horizontal = true;
            troughJuice.glass = true;
            troughJuice.bubbles = true;
            troughJuice.cornerRadius = 0.5f;
            troughJuice.Snap(0f);
            flood = MakeLiquidCanvas("Frenzy Flood", BoardLayers.Liquid + 1, out floodCanvas);
            flood.glass = false;
            flood.bubbles = true;
            flood.cornerRadius = 0.04f;
            flood.restEnergy = 0.6f;
            flood.Snap(0f);
        }

        void LayoutJuice(Vector2 boardBL, Vector2Int size)
        {
            if (troughJuice == null) return;
            var m = crateMargin;
            var trt = (RectTransform)troughCanvas.transform;
            trt.sizeDelta = new Vector2(size.x * 0.46f * 100f, m.w * 0.24f * 100f);
            trt.localPosition = new Vector3(size.x * 0.24f, boardBL.y - m.w * 0.62f, -0.03f);
            var frt = (RectTransform)floodCanvas.transform;
            frt.sizeDelta = new Vector2(size.x * 100f, size.y * 100f);
            frt.localPosition = new Vector3(0f, 0f, -0.015f);
            if (stencil != null)
            {
                // the brand sits on the left of the slat, the trough on the right
                stencil.transform.localPosition = new Vector3(-size.x * 0.24f, boardBL.y - m.w * 0.5f, -0.02f);
                stencil.rectTransform.sizeDelta = new Vector2(size.x * 0.5f, m.w);
                stencil.fontSize = Mathf.Clamp(size.x * 0.3f, 1.6f, 2.6f);
            }
            var c = brand.juiceSurface.a > 0f ? brand : FarmBrands.Current;
            troughJuice.SetColours(c.juiceSurface, c.juiceDeep);
            flood.SetColours(FarmTheme.Alpha(c.juiceSurface, 0.55f), FarmTheme.Alpha(c.juiceDeep, 0.6f));
        }

        /// <summary>Cascades pour juice into the trough; when it's full it tips out with a splash.</summary>
        void OnCascade(CascadeInfo info)
        {
            if (troughJuice == null || !FarmQuality.JuiceEffects || pouring != null) return;
            troughLevel = Mathf.Min(1f, troughLevel + info.popped / 60f * (1f + info.combo * 0.25f));
            troughJuice.Fill = troughLevel;
            troughJuice.Poke(0.4f, 1f);
            if (troughLevel >= 1f && isActiveAndEnabled) pouring = StartCoroutine(PourTrough());
        }

        IEnumerator PourTrough()
        {
            Sfx.Play(Cue.FxPour);
            troughJuice.Poke(2f, -1f);
            yield return new WaitForSeconds(0.5f);
            troughLevel = 0f;
            troughJuice.Fill = 0f;
            UiSwing.KickAll(80f);
            pouring = null;
        }

        void OnBonusRound()
        {
            if (flood == null || FarmQuality.Liquid < 1) return;
            flood.fillSpeed = 1.2f;
            flood.Fill = 0.55f;
            flood.Poke(1.5f, 1f);
            Sfx.Play(Cue.LiquidPour);
        }

        void OnGameOver(GameOverInfo info)
        {
            if (flood != null) flood.Fill = 0f;
        }

        /// <summary>The cloth unrolls from the top edge as the level starts.</summary>
        IEnumerator Unfurl()
        {
            if (FarmQuality.CalmMotion || cloth == null) yield break;
            var t = cloth.transform;
            var size = board.Size;
            float top = size.y * 0.5f + 0.5f;
            for (float time = 0f; time < 0.42f; time += Time.deltaTime)
            {
                float k = time / 0.42f;
                float e = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);   // ease out with a small overshoot
                float sy = Mathf.Max(0.001f, e);
                t.localScale = new Vector3(1f, sy, 1f);
                t.localPosition = new Vector3(0f, top * (1f - sy), 0f);
                yield return null;
            }
            t.localScale = Vector3.one;
            t.localPosition = Vector3.zero;
            unfurl = null;
        }

        void ApplyBrand()
        {
            if (!hasBrand) brand = FarmBrands.Current;
            var T = FarmTheme.Active;
            clothMat.SetColor(ID_ClothInk, brand.cloth);
            clothMat.SetColor(ID_ClothBase, FarmTheme.Light(T.labelPaper, 0.55f));
            clothMat.SetColor(ID_Stitch, FarmTheme.Alpha(brand.cloth, 0.8f));
            if (stencil != null) stencil.text = brand.name.ToUpperInvariant() + " FRUIT CO.";
        }

        /// <summary>Rebuilds the mask and the two quads for the current board shape.</summary>
        public void Rebuild()
        {
            if (board == null || crateMat == null || crate == null || cloth == null) return;
            var size = board.Size;
            bool any = size.x > 0 && size.y > 0;
            crate.gameObject.SetActive(any);
            cloth.gameObject.SetActive(any);
            if (stencil != null) stencil.gameObject.SetActive(any);
            if (boardSprite != null) boardSprite.enabled = !any;   // the cloth replaces the painted board
            if (!any) return;

            int mw = size.x + 2, mh = size.y + 2;
            if (mask == null || mask.width != mw || mask.height != mh)
            {
                if (mask != null) Destroy(mask);
                mask = new Texture2D(mw, mh, TextureFormat.R8, false, true)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    name = "Board Cell Mask",
                    hideFlags = HideFlags.DontSave
                };
            }
            var px = new Color32[mw * mh];
            for (int y = 0; y < size.y; y++)
                for (int x = 0; x < size.x; x++)
                    px[(y + 1) * mw + x + 1] = board.IsCellActive(x, y) ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
            mask.SetPixels32(px);
            mask.Apply(false, false);

            // board cells are one world unit, centred on this transform (the board sprite's pivot)
            var bl = new Vector2(-size.x * 0.5f, -size.y * 0.5f);
            var boardCells = new Vector4(size.x, size.y, mw, mh);
            var m = crateMargin;
            SetQuad(crate, crateMat, bl, size, new Vector4(-m.x, -m.w, size.x + m.x + m.y, size.y + m.z + m.w), boardCells);
            SetQuad(cloth, clothMat, bl, size, new Vector4(-0.5f, -0.5f, size.x + 1f, size.y + 1f), boardCells);

            BoardWidth = size.x;
            LayoutJuice(bl, size);
            var slatLocal = new Vector3(0f, bl.y - m.w * 0.5f, -0.02f);
            SlatCentre = transform.TransformPoint(slatLocal);
            if (stencil != null)
            {
                stencil.transform.localPosition = slatLocal + new Vector3(0f, 0.02f, 0f);
                stencil.rectTransform.sizeDelta = new Vector2(size.x, m.w);
                stencil.fontSize = Mathf.Clamp(size.x * 0.42f, 2.2f, 3.4f);
            }
            ApplyBrand();
        }

        void SetQuad(MeshRenderer r, Material mat, Vector2 boardBL, Vector2Int size, Vector4 rectCells, Vector4 boardCells)
        {
            // rectCells: (x, y) origin in board cells from the bottom-left, (z, w) size in cells
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            float x0 = boardBL.x + rectCells.x, y0 = boardBL.y + rectCells.y;
            float x1 = x0 + rectCells.z, y1 = y0 + rectCells.w;
            mesh.Clear();
            mesh.vertices = new[] { new Vector3(x0, y0, -0.01f), new Vector3(x0, y1, -0.01f), new Vector3(x1, y1, -0.01f), new Vector3(x1, y0, -0.01f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 2, 3, 0 };
            mesh.RecalculateBounds();
            mat.SetTexture(ID_CellMask, mask);
            mat.SetVector(ID_BoardCells, boardCells);
            mat.SetVector(ID_QuadCells, new Vector4(rectCells.z, rectCells.w, rectCells.x, rectCells.y));
        }
    }
}
