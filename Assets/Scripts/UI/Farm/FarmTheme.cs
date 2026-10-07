using TMPro;

using UnityEngine;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// Design tokens for the farm UI: palette, type, shape and motion. Every widget reads from
    /// <see cref="Active"/>, so the whole look can be retuned from one asset
    /// (<c>Resources/FarmUI/FarmTheme</c>, created by Tools ▸ Fruit Blast ▸ UI ▸ Create Theme).
    /// Without the asset an in-memory default is used and the fonts are picked up from the scene.
    /// <para>
    /// The structure follows the Lost Oasis "Firmament" rules - one warm primary action per screen,
    /// soft rounded shapes that share a radius family, small eyebrow labels over titles, springy
    /// press feedback and staggered reveals - re-skinned as a cartoony farm: cream and butter
    /// panels with chunky barn-brown outlines, meadow greens, sky blue and strawberry-red buttons.
    /// </para>
    /// </summary>
    /// <summary>Which look the factory builds: the original glossy farm UI or the Fruit Stand.</summary>
    public enum UiStyle { Classic, Stand }

    [CreateAssetMenu(menuName = "Fruit Blast/UI/Farm Theme", fileName = "FarmTheme")]
    public sealed class FarmTheme : ScriptableObject
    {
        public const string ResourcePath = "FarmUI/FarmTheme";
        public const string TextureFolder = "FarmUI/Textures/";

        // ── Look ──────────────────────────────────────────────────────────────
        [Header("Look")]
        [Tooltip("Stand: the Fruit Stand look (matte paper, felt, stamps; gloss only on juice, jam and glass). Classic: the original glossy farm UI.")]
        public UiStyle style = UiStyle.Stand;

        public bool IsStand => style == UiStyle.Stand;

        // ── Palette ───────────────────────────────────────────────────────────
        [Header("Panels")]
        public Color cream = Hex("FFF7E3");
        public Color butter = Hex("FFE9A8");
        public Color parchment = Hex("F7E2B5");
        public Color wheat = Hex("EDC57A");

        [Header("Barn wood (outlines, text)")]
        public Color wood = Hex("C07F4C");
        public Color woodDark = Hex("7A4A2A");
        public Color outline = Hex("6B4225");
        public Color ink = Hex("5A391D");
        public Color inkSoft = Hex("6B4A2E");   // captions: 6.3:1 on label paper (was 8C6642, 4.1:1)
        public Color inkMuted = Hex("B39574");

        [Header("Meadow")]
        public Color meadow = Hex("7CC45A");
        public Color meadowDark = Hex("4C9637");
        public Color leaf = Hex("B5E27A");

        [Header("Sky")]
        public Color sky = Hex("9BD9F6");
        public Color skyDeep = Hex("4FA9E2");

        [Header("Accents")]
        public Color strawberry = Hex("F2585A");
        public Color strawberryDark = Hex("C03440");
        public Color sunflower = Hex("FFC93C");
        public Color sunflowerDark = Hex("E8962A");
        public Color orange = Hex("FF9F43");
        public Color berry = Hex("9C6AD6");
        public Color mint = Hex("67D3B4");
        public Color juice = Hex("FF8A3D");

        [Header("Depth")]
        public Color shadow = Hex("5A391D", 0.28f);
        public Color scrim = Hex("3A2512", 0.55f);
        public Color white = Color.white;

        // ── Fruit Stand inks ──────────────────────────────────────────────────
        // Flat printing inks and paper stocks from citrus crate labels, seed packets, kraft tags
        // and county-fair ribbons. Dry things print in these; wet things keep the gloss.
        [Header("Fruit Stand: inks and stocks")]
        public Color crateBlue = Hex("1B2F57");
        public Color crateBlueLight = Hex("274577");
        public Color labelPaper = Hex("F5E4C3");
        public Color kraft = Hex("D4AD72");
        public Color kraftDark = Hex("A9824A");
        public Color inkDark = Hex("2B1D12");
        public Color tomato = Hex("D8412C");
        public Color tomatoDeep = Hex("8E1F14");
        public Color citrus = Hex("F08A24");
        public Color leafInk = Hex("4D8B3A");
        public Color sunInk = Hex("F5C542");
        public Color twine = Hex("8A6A43");
        [Tooltip("Warnings in big numerals on kraft (the last moves): 3.4:1, readable as large text.")]
        public Color warnInk = Hex("A8261A");
        public Color feltCream = Hex("EFE3C8");
        [Tooltip("Fair-ribbon colours by stars: 1 white, 2 red, 3 blue (first prize).")]
        public Color ribbonWhite = Hex("F3EAD6"), ribbonRed = Hex("D8412C"), ribbonBlue = Hex("2F6FD0");

        [Header("Fruit Stand: hand-made")]
        [Tooltip("How far cut edges wander (px).")]
        public float wobble = 2.2f;
        [Tooltip("Bumps per 100 px of cut edge.")]
        public float wobbleFrequency = 2.4f;
        [Tooltip("Boiling-line rate on hero moments (the quality setting can hold it still).")]
        public float boilFps = 6f;
        [Tooltip("Largest resting tilt of a sheet or label, in degrees.")]
        public float maxTilt = 1.4f;
        [Tooltip("Where an off-register ink line lands relative to its fill (px).")]
        public Vector2 printOffset = new Vector2(2.5f, -2.5f);

        [Header("Fruit Stand: materials")]
        [Tooltip("Tileable grain textures (Resources/FarmUI/Textures; Repeat wrap). Found automatically when empty.")]
        public Sprite paperTexture;
        public Sprite kraftTexture, feltTexture;
        [Tooltip("Pixels per texture tile.")]
        public float grainTile = 256f;
        [Range(0f, 1f)] public float paperGrain = 0.5f, kraftGrain = 0.85f, feltGrain = 0.9f;

        // ── Type ──────────────────────────────────────────────────────────────
        [Header("Type")]
        [Tooltip("Chunky rounded face for titles, numbers and buttons (fFeelingSoon SDF).")]
        public TMP_FontAsset displayFont;
        [Tooltip("Hand-written face for tips, descriptions and speech bubbles (October Night SDF).")]
        public TMP_FontAsset bodyFont;
        public float hero = 96f, title = 64f, heading = 46f, button = 44f, body = 36f, label = 28f, caption = 24f;
        [Tooltip("Extra letter spacing on uppercase button labels and eyebrows.")]
        public float buttonTracking = 4f, eyebrowTracking = 10f;

        // ── Shape ─────────────────────────────────────────────────────────────
        [Header("Shape")]
        public float radius = 36f;
        public float outlineWidth = 6f;
        public float buttonHeight = 128f, buttonHeightSmall = 96f, chipHeight = 84f;
        [Tooltip("Height of the darker 'lip' under buttons that makes them look pressable.")]
        public float lip = 10f;

        // ── Motion (seconds) ──────────────────────────────────────────────────
        [Header("Motion")]
        public float tap = 0.08f, enter = 0.34f, exit = 0.2f, stagger = 0.035f;
        [Tooltip("Press / release spring: frequency (Hz) and damping ratio. Low damping = bouncier.")]
        public float springFrequency = 4.2f, springDamping = 0.45f;
        [Tooltip("Player setting: calmer transitions, no idle bobbing.")]
        public bool reduceMotion;

        public bool MotionReduced => reduceMotion || FarmPrefs.ReduceMotion;

        // ── Access ────────────────────────────────────────────────────────────
        static FarmTheme s_Active;

        /// <summary>The theme asset in Resources, or a default made on first use.</summary>
        public static FarmTheme Active
        {
            get
            {
                if (s_Active != null) return s_Active;
                s_Active = Resources.Load<FarmTheme>(ResourcePath);
                if (s_Active == null)
                {
                    s_Active = CreateInstance<FarmTheme>();
                    s_Active.name = "FarmTheme (default)";
                    s_Active.hideFlags = HideFlags.DontSave;
                }
                s_Active.ResolveFonts();
                s_Active.ResolveTextures();
                return s_Active;
            }
        }

        /// <summary>Fills missing fonts from font assets that are already loaded (the scene uses both).</summary>
        public void ResolveFonts()
        {
            if (displayFont == null) displayFont = FindLoadedFont("fFeelingSoon") ?? FindLoadedFont("Candy");
            if (bodyFont == null) bodyFont = FindLoadedFont("October Night") ?? displayFont;
            if (displayFont == null) displayFont = TMP_Settings.defaultFontAsset;
            if (bodyFont == null) bodyFont = displayFont;
        }

        /// <summary>Fills missing grain textures from Resources.</summary>
        public void ResolveTextures()
        {
            if (paperTexture == null) paperTexture = Resources.Load<Sprite>(TextureFolder + "paper");
            if (kraftTexture == null) kraftTexture = Resources.Load<Sprite>(TextureFolder + "kraft");
            if (feltTexture == null) feltTexture = Resources.Load<Sprite>(TextureFolder + "felt");
        }

        static TMP_FontAsset FindLoadedFont(string namePart)
        {
            foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                if (f != null && f.name.IndexOf(namePart, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return f;
            return null;
        }

        /// <summary>"RRGGBB" to a colour. Pure C#, so it is safe in field initialisers.</summary>
        public static Color Hex(string rgb, float a = 1f)
        {
            int v = System.Convert.ToInt32(rgb, 16);
            return new Color(((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f, a);
        }

        public static Color Alpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        /// <summary>A darker, slightly warmer shade for outlines, lips and pressed states.</summary>
        public static Color Shade(Color c, float amount = 0.28f)
        {
            Color.RGBToHSV(c, out var h, out var s, out var v);
            var d = Color.HSVToRGB(h, Mathf.Clamp01(s + amount * 0.25f), Mathf.Clamp01(v * (1f - amount)));
            d.a = c.a;
            return d;
        }

        /// <summary>A lighter shade for highlights and gradient tops.</summary>
        public static Color Light(Color c, float amount = 0.25f)
        {
            var l = Color.Lerp(c, Color.white, amount);
            l.a = c.a;
            return l;
        }
    }
}
