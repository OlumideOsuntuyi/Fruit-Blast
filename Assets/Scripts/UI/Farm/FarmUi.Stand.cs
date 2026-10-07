using FruitBlast.UI.Liquid;

using LostOasis.SDF;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// The Fruit Stand recipes: everything dry is printed or sewn (paper sheets, kraft tags, felt
    /// patches, crate labels, ink stamps) and only what is wet, glass or sugary keeps the glossy
    /// look (the jam-drop primary button, jars, juice). The public factory methods in
    /// <see cref="FarmUi"/> route here when <see cref="FarmTheme.IsStand"/>, so screens get the new
    /// look without code changes; the extra pieces (tags on twine, rosettes, stamps, bunting,
    /// stickers, tape) are new methods screens call directly.
    /// </summary>
    public static partial class FarmUi
    {
        // ── Material helpers ──────────────────────────────────────────────────

        /// <summary>Multiplies a tiling grain texture (paper, kraft, felt) over the fill.</summary>
        public static void Grain(SDFGraphic g, Sprite texture, float strength)
        {
            if (texture == null) return;
            g.sprite = texture;
            var f = g.Fill;
            f.useTexture = true;
            f.textureTile = T.grainTile;
            f.textureStrength = strength;
            g.Fill = f;
        }

        /// <summary>A hand-cut edge. <paramref name="boil"/> lets it re-seed a few times a second on hero moments.</summary>
        public static void Wobble(SDFGraphic g, float amount = -1f, bool boil = false)
        {
            var w = g.Wobble;
            w.enabled = true;
            w.amount = amount < 0f ? T.wobble : amount;
            w.frequency = T.wobbleFrequency;
            w.boilFps = boil ? T.boilFps : 0f;
            g.Wobble = w;
        }

        /// <summary>A running stitch inset from the edge.</summary>
        public static void Stitch(SDFGraphic g, Color color, float width = 3f, float inset = 9f, float dash = 11f, float gap = 7f)
        {
            var s = g.Stitch;
            s.enabled = true;
            s.color = color;
            s.width = width;
            s.inset = inset;
            s.dash = dash;
            s.gap = gap;
            g.Stitch = s;
        }

        /// <summary>A continuous printed rule inset from the edge (a stitch with no gaps).</summary>
        public static void Rule(SDFGraphic g, Color color, float inset, float width = 3f) =>
            Stitch(g, color, width, inset, 4000f, 0f);

        /// <summary>Prints the outline slightly off register from the fill.</summary>
        public static void Print(SDFGraphic g, Vector2? offset = null)
        {
            var p = g.Print;
            p.enabled = true;
            p.offset = offset ?? T.printOffset;
            g.Print = p;
        }

        /// <summary>A small random resting tilt, as if placed by hand.</summary>
        public static void Tilt(Transform t, float maxDegrees = -1f)
        {
            float m = maxDegrees < 0f ? T.maxTilt : maxDegrees;
            if (T.MotionReduced) m *= 0.5f;
            t.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-m, m));
        }

        static void Pattern(SDFGraphic g, SDFPatternType type, Color a, Color b, Vector2 scale, float strength, float thickness = 0.4f, SDFPatternBlend blend = SDFPatternBlend.Mix)
        {
            var p = g.Pattern;
            p.type = type;
            p.colorA = a;
            p.colorB = b;
            p.scale = scale;
            p.strength = strength;
            p.thickness = thickness;
            p.softness = 0.08f;
            p.contrast = 1f;
            p.blend = blend;
            p.warp = 0f;
            p.octaves = 2;
            g.Pattern = p;
        }

        /// <summary>Prints a brand's motif over a shape (gingham, dots, woodtype stripes or a sunburst).</summary>
        public static void BrandPrint(SDFGraphic g, AreaBrand brand, Color ink, float strength, float size = 34f)
        {
            switch (brand.pattern)
            {
                case BrandPattern.Gingham: Pattern(g, SDFPatternType.Gingham, new Color(1f, 1f, 1f, 0f), ink, new Vector2(size, size), strength); break;
                case BrandPattern.Dots: Pattern(g, SDFPatternType.PolkaDots, new Color(1f, 1f, 1f, 0f), ink, new Vector2(7f, 7f), strength, 0.22f); break;
                case BrandPattern.Woodtype: Pattern(g, SDFPatternType.Stripes, new Color(1f, 1f, 1f, 0f), ink, new Vector2(14f, 1f), strength, 0.25f); break;
                default: Pattern(g, SDFPatternType.Rays, new Color(1f, 1f, 1f, 0f), ink, new Vector2(18f, 18f), strength); break;
            }
        }

        // ── Surfaces ──────────────────────────────────────────────────────────

        /// <summary>A paper sheet: label stock with grain, a hand-cut edge and a soft cast shadow.</summary>
        public static SDFRectangle Sheet(Transform parent, string name, Color? fill = null, float radius = 14f, bool kraft = false)
        {
            var c = Round(parent, name, fill ?? (kraft ? T.kraft : T.labelPaper), radius);
            Grain(c, kraft ? T.kraftTexture : T.paperTexture, kraft ? T.kraftGrain : T.paperGrain);
            Wobble(c);
            Shadow(c, FarmTheme.Alpha(T.inkDark, 0.3f), new Vector2(5f, -9f), 7f);
            return c;
        }

        static SDFRectangle StandWell(Transform parent, string name, Color? fill, float? radius)
        {
            var w = Round(parent, name, fill ?? FarmTheme.Shade(T.labelPaper, 0.07f), radius ?? 12f);
            Grain(w, T.paperTexture, T.paperGrain);
            InnerShadow(w, FarmTheme.Alpha(T.inkDark, 0.22f), new Vector2(0f, -3f), 6f);
            Outline(w, FarmTheme.Alpha(T.inkDark, 0.35f), 2.5f);
            Print(w, new Vector2(1.5f, -1.5f));
            Wobble(w, 1.2f);
            return w;
        }

        // ── Buttons ───────────────────────────────────────────────────────────

        static void StandColors(ButtonStyle style, out Color fill, out Color text, out Color textShadow, out Color thread)
        {
            switch (style)
            {
                case ButtonStyle.Primary: fill = T.tomato; text = Color.white; textShadow = FarmTheme.Alpha(T.tomatoDeep, 0.95f); thread = FarmTheme.Alpha(Color.white, 0.9f); break;
                case ButtonStyle.Secondary: fill = T.leafInk; text = Color.white; textShadow = FarmTheme.Alpha(FarmTheme.Shade(T.leafInk, 0.5f), 0.95f); thread = FarmTheme.Alpha(T.feltCream, 0.85f); break;
                case ButtonStyle.Sun: fill = T.sunInk; text = T.inkDark; textShadow = FarmTheme.Alpha(Color.white, 0.5f); thread = FarmTheme.Alpha(T.inkDark, 0.55f); break;
                case ButtonStyle.Sky: fill = T.crateBlueLight; text = Color.white; textShadow = FarmTheme.Alpha(T.crateBlue, 0.95f); thread = FarmTheme.Alpha(T.sunInk, 0.85f); break;
                case ButtonStyle.Berry: fill = T.berry; text = Color.white; textShadow = FarmTheme.Alpha(FarmTheme.Shade(T.berry, 0.5f), 0.95f); thread = FarmTheme.Alpha(Color.white, 0.8f); break;
                case ButtonStyle.Wood: fill = T.kraft; text = T.inkDark; textShadow = FarmTheme.Alpha(Color.white, 0.4f); thread = FarmTheme.Alpha(T.inkDark, 0.45f); break;
                default: fill = T.feltCream; text = T.inkDark; textShadow = FarmTheme.Alpha(Color.white, 0.6f); thread = FarmTheme.Alpha(T.tomato, 0.7f); break;
            }
        }

        /// <summary>
        /// Felt patches for every button, and a glossy jam drop for the one primary action: jam
        /// that sloshes inside a stitched rim. The root is the hit area; the art springs on "Face".
        /// </summary>
        static FarmButton StandButton(Transform parent, string name, string text, ButtonStyle style, float width, float h)
        {
            var root = Rect(parent, name);
            root.sizeDelta = new Vector2(width, h);
            var hit = root.gameObject.AddComponent<UiHitArea>();

            var face = Rect(root, "Face");
            Stretch(face);
            StandColors(style, out var fill, out var ink, out var inkShadow, out var thread);
            bool jam = style == ButtonStyle.Primary;
            float inset = Mathf.Clamp(Mathf.Min(width, h) * 0.075f, 6f, 11f);

            var body = Round(face, "Body", fill, Pill);
            Stretch(body.rectTransform);
            LiquidGraphic jamLiquid = null;
            if (jam)
            {
                // the wet one: glossy jam in a jar-lid rim
                Gradient(body, FarmTheme.Light(T.tomato, 0.1f), T.tomatoDeep);
                Shadow(body, FarmTheme.Shade(T.tomato, 0.55f), new Vector2(0f, -T.lip), 0f, 0f);

                var jamRt = Rect(face, "Jam");
                Stretch(jamRt, 5f, 5f, 5f, 5f);
                jamLiquid = jamRt.gameObject.AddComponent<LiquidGraphic>();
                jamLiquid.cornerRadius = 0.5f;
                jamLiquid.glass = false;
                jamLiquid.bubbles = true;
                jamLiquid.restEnergy = 0.35f;
                jamLiquid.SetColours(FarmTheme.Light(T.tomato, 0.28f), FarmTheme.Shade(T.tomato, 0.25f));
                jamLiquid.Snap(0.64f);

                var shine = Round(face, "Shine", FarmTheme.Alpha(Color.white, 0f), Pill);
                Stretch(shine.rectTransform);
                Gloss(shine, 0.5f, 0.48f, 0.13f);
                Pillow(shine, 14f, 0.3f);

                var seam = Round(face, "Seam", new Color(1f, 1f, 1f, 0f), Pill);
                Stretch(seam.rectTransform);
                Stitch(seam, thread, 3f, inset, 12f, 7f);
            }
            else
            {
                Grain(body, T.feltTexture, T.feltGrain);
                Shadow(body, FarmTheme.Shade(fill, 0.5f), new Vector2(0f, -T.lip * 0.8f), 0f, 0f);
                Stitch(body, thread, 3f, inset, 11f, 7f);
                Wobble(body, 1.1f);
            }

            var button = root.gameObject.AddComponent<FarmButton>();
            button.targetGraphic = hit;
            button.face = face;
            button.body = body;
            button.jam = jamLiquid;
            if (!string.IsNullOrEmpty(text))
            {
                var label = Label(face, "Label", text.ToUpperInvariant(), h > T.buttonHeightSmall ? T.button : T.button * 0.8f, ink, inkShadow, true, TextAlignmentOptions.Center, 4f);
                Stretch(label.rectTransform, 24f, 0f, 24f, T.lip * 0.35f);
                label.face.characterSpacing = T.buttonTracking;
                if (label.shadow != null) label.shadow.characterSpacing = T.buttonTracking;
                button.label = label;
            }
            return button;
        }

        // ── Labels, tags and meters ───────────────────────────────────────────

        /// <summary>
        /// A crate label for titles: the area brand's ground, an accent border with a printed inner
        /// rule, a faint print of the brand's motif, and the title in cream with an off-register
        /// shadow. Replaces the ribbon; <paramref name="accent"/> is the popup's colour.
        /// </summary>
        public static FarmLabel CrateLabel(Transform parent, string name, string text, Color accent, float width, float height = 132f, AreaBrand? brand = null)
        {
            var b = brand ?? FarmBrands.Current;
            var bar = Round(parent, name, b.ground, 16f);
            bar.rectTransform.sizeDelta = new Vector2(width, height * 0.9f);
            Outline(bar, b.accent, 5f);
            Print(bar);
            Rule(bar, FarmTheme.Alpha(accent, 0.95f), 13f, 3f);
            BrandPrint(bar, b, FarmTheme.Alpha(b.accent, 0.16f), 1f, 28f);
            Wobble(bar, 1.4f);
            Shadow(bar, FarmTheme.Alpha(T.inkDark, 0.32f), new Vector2(4f, -8f), 4f);
            var label = Label(bar.transform, "Title", text, T.title * 0.92f, b.title, FarmTheme.Alpha(accent, 0.95f), true, TextAlignmentOptions.Center, 5f);
            if (label.shadow != null) label.shadow.rectTransform.anchoredPosition = new Vector2(4f, -5f);
            Stretch(label.rectTransform, 44f, 4f, 44f, 10f);
            return label;
        }

        /// <summary>
        /// A kraft price tag hanging by a string from its punched hole (left end), for counters.
        /// The art swings about the hole (<see cref="UiSwing"/>); the root stays put for layout.
        /// </summary>
        static FarmLabel StandTag(Transform parent, string name, FarmIcon icon, Color iconColor, float width, out RectTransform root)
        {
            float h = T.chipHeight;
            root = Rect(parent, name);
            root.sizeDelta = new Vector2(width, h);

            var swingRt = Rect(root, "Swing");
            Stretch(swingRt);
            swingRt.pivot = new Vector2(22f / width, 0.62f);
            swingRt.anchoredPosition = Vector2.zero;
            var swing = swingRt.gameObject.AddComponent<UiSwing>();

            var body = Round(swingRt, "Tag", T.kraft, 10f);
            Stretch(body.rectTransform);
            body.topLeft = new SDFCorner { type = SDFCornerType.Chamfer, size = h * 0.34f };
            body.bottomLeft = new SDFCorner { type = SDFCornerType.Chamfer, size = h * 0.34f };
            body.topRight = SDFCorner.Round(10f);
            body.bottomRight = SDFCorner.Round(10f);
            body.uniformCorners = false;
            Grain(body, T.kraftTexture, T.kraftGrain);
            Wobble(body, 1f);
            Shadow(body, FarmTheme.Alpha(T.inkDark, 0.28f), new Vector2(3f, -6f), 4f);
            body.raycastTarget = true;   // so the tag can be flicked

            var hole = Circle(swingRt, "Hole", FarmTheme.Alpha(T.inkDark, 0.6f), 16f);
            Place(hole.rectTransform, new Vector2(0f, 0.62f), new Vector2(22f, 0f), new Vector2(16f, 16f));
            Outline(hole, FarmTheme.Alpha(T.labelPaper, 0.8f), 3f, SDFOutlineAlign.Outer);
            var str = Round(swingRt, "String", T.twine, Pill);
            Place(str.rectTransform, new Vector2(0f, 0.62f), new Vector2(22f, 0f), new Vector2(4f, 60f), new Vector2(0.5f, 0f));
            str.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            str.transform.SetSiblingIndex(0);

            var ic = FarmIcons.Build(icon, swingRt, h * 0.78f, iconColor);
            Place(ic, new Vector2(0f, 0.5f), new Vector2(h * 0.35f + 30f, 2f), ic.sizeDelta);
            var value = Label(swingRt, "Value", "0", T.heading * 0.86f, T.inkDark, FarmTheme.Alpha(Color.white, 0.55f), true, TextAlignmentOptions.Center, 3f);
            Stretch(value.rectTransform, h * 0.85f + 26f, 0f, 14f, 4f);
            swing.KickOnChange(value);
            return value;
        }

        /// <summary>A tall kraft tag for the HUD: an eyebrow, a big value, room for an icon.</summary>
        public static RectTransform HangTag(Transform parent, string name, Vector2 size, out UiSwing swing, Color? paper = null)
        {
            var root = Rect(parent, name);
            root.sizeDelta = size;
            var swingRt = Rect(root, "Swing");
            Stretch(swingRt);
            swingRt.pivot = new Vector2(0.5f, 1f);
            swingRt.anchoredPosition = Vector2.zero;
            swing = swingRt.gameObject.AddComponent<UiSwing>();

            var body = Round(swingRt, "Tag", paper ?? T.kraft, 12f);
            Stretch(body.rectTransform);
            body.topLeft = new SDFCorner { type = SDFCornerType.Chamfer, size = 30f };
            body.topRight = new SDFCorner { type = SDFCornerType.Chamfer, size = 30f };
            body.bottomLeft = SDFCorner.Round(12f);
            body.bottomRight = SDFCorner.Round(12f);
            body.uniformCorners = false;
            Grain(body, T.kraftTexture, T.kraftGrain);
            Wobble(body, 1.2f);
            Shadow(body, FarmTheme.Alpha(T.inkDark, 0.3f), new Vector2(4f, -8f), 5f);
            body.raycastTarget = true;   // so the tag can be flicked

            var hole = Circle(swingRt, "Hole", FarmTheme.Alpha(T.inkDark, 0.6f), 18f);
            Place(hole.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(18f, 18f));
            Outline(hole, FarmTheme.Alpha(T.labelPaper, 0.85f), 3f, SDFOutlineAlign.Outer);
            var str = Round(swingRt, "String", T.twine, Pill);
            Place(str.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(4f, 70f), new Vector2(0.5f, 0f));
            str.transform.SetSiblingIndex(0);
            return swingRt;
        }

        /// <summary>A length of twine between two points in the parent (a thin sagging pair of segments).</summary>
        public static void Twine(Transform parent, Vector2 from, Vector2 to, float sag = 18f)
        {
            var mid = (from + to) * 0.5f + new Vector2(0f, -sag);
            Segment(parent, from, mid);
            Segment(parent, mid, to);
        }

        static void Segment(Transform parent, Vector2 a, Vector2 b)
        {
            var d = b - a;
            var s = Round(parent, "Twine", T.twine, Pill);
            var rt = s.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = a;
            rt.sizeDelta = new Vector2(d.magnitude + 2f, 5f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            var p = s.Pattern;
            p.type = SDFPatternType.Stripes;
            p.colorA = new Color(1f, 1f, 1f, 0f);
            p.colorB = FarmTheme.Alpha(FarmTheme.Shade(T.twine, 0.4f), 1f);
            p.scale = new Vector2(40f, 1f);
            p.angle = 50f;
            p.thickness = 0.35f;
            p.softness = 0.1f;
            p.strength = 0.6f;
            p.contrast = 1f;
            s.Pattern = p;
        }

        /// <summary>A glass tube of juice for progress (replaces the pill meter).</summary>
        static FarmMeter StandMeter(Transform parent, string name, Color fill, float height)
        {
            var track = Round(parent, name, FarmTheme.Alpha(Color.white, 0.25f), Pill);
            Outline(track, FarmTheme.Alpha(T.inkDark, 0.45f), 2.5f);
            var liquidRt = Rect(track.transform, "Juice");
            Stretch(liquidRt, 3f, 3f, 3f, 3f);
            var juice = liquidRt.gameObject.AddComponent<LiquidGraphic>();
            juice.cornerRadius = 0.5f;
            juice.glass = true;
            juice.bubbles = true;
            juice.horizontal = true;
            juice.SetColours(FarmTheme.Light(fill, 0.25f), FarmTheme.Shade(fill, 0.2f));
            juice.Snap(0f);
            var meter = track.gameObject.AddComponent<FarmMeter>();
            meter.liquid = juice;
            return meter;
        }

        /// <summary>A jam jar: glass with jam, a gingham lid, and room for marks on the glass.</summary>
        public static LiquidGraphic Jar(Transform parent, string name, Vector2 size, Color surface, Color deep, AreaBrand? brand = null)
        {
            var b = brand ?? FarmBrands.Current;
            var root = Rect(parent, name);
            root.sizeDelta = size;
            var glassRt = Rect(root, "Glass");
            Stretch(glassRt, 0f, size.y * 0.16f, 0f, 0f);
            var jar = glassRt.gameObject.AddComponent<LiquidGraphic>();
            jar.cornerRadius = 0.22f;
            jar.glass = true;
            jar.bubbles = true;
            jar.SetColours(surface, deep);
            jar.Snap(0f);

            var lid = Round(root, "Lid", Color.white, 8f);
            Place(lid.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(size.x * 1.12f, size.y * 0.2f), new Vector2(0.5f, 1f));
            BrandPrint(lid, new AreaBrand(b.area, b.name, b.line, b.ground, b.accent, b.title, b.ink, b.cloth, b.stamp, b.juiceSurface, b.juiceDeep, BrandPattern.Gingham, b.flavour),
                       FarmTheme.Alpha(b.cloth, 0.85f), 1f, 12f);
            Wobble(lid, 1.2f);
            Shadow(lid, FarmTheme.Alpha(T.inkDark, 0.3f), new Vector2(0f, -5f), 2f);
            var band = Round(root, "Twine", T.twine, Pill);
            Place(band.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -size.y * 0.19f), new Vector2(size.x * 1.02f, 6f));
            return jar;
        }

        static void StandStar(SDFStar s, bool filled)
        {
            var f = s.Fill;
            f.color = filled ? T.sunInk : FarmTheme.Alpha(T.inkDark, 0.12f);
            s.Fill = f;
            var g = s.Gradient; g.mode = SDFGradientMode.None; s.Gradient = g;
            var h = s.Highlights; h.mode = SDFHighlightMode.Off; s.Highlights = h;
            var bv = s.Bevel; bv.enabled = false; s.Bevel = bv;
            Outline(s, filled ? T.inkDark : FarmTheme.Alpha(T.inkDark, 0.3f), filled ? 3f : 2f);
            if (filled) Print(s, new Vector2(2f, -2f));
            else { var p = s.Print; p.enabled = false; s.Print = p; }
        }

        /// <summary>A handwritten note on paper, taped down, with a tail toward whoever speaks.</summary>
        static TextMeshProUGUI StandBubble(Transform parent, string name, float width, float height, out RectTransform root)
        {
            var body = Round(parent, name, T.labelPaper, 12f);
            root = body.rectTransform;
            root.sizeDelta = new Vector2(width, height);
            Grain(body, T.paperTexture, T.paperGrain);
            Wobble(body, 1.6f);
            Shadow(body, FarmTheme.Alpha(T.inkDark, 0.28f), new Vector2(3f, -7f), 5f);
            var tail = Round(root, "Tail", T.labelPaper, 4f);
            Place(tail.rectTransform, new Vector2(0f, 0f), new Vector2(70f, 6f), new Vector2(38f, 38f));
            tail.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            tail.transform.SetAsFirstSibling();
            Tape(root, new Vector2(0.18f, 1f), -7f);
            var text = Text(root, "Text", "", T.body, T.inkDark, false);
            Stretch(text.rectTransform, 30f, 18f, 30f, 18f);
            FarmTextFit.For(text).Grow(root, height * 1.8f);
            return text;
        }

        /// <summary>A strip of masking tape across an edge (anchor 0..1 on the parent).</summary>
        public static SDFRectangle Tape(Transform parent, Vector2 anchor, float angle, float length = 110f)
        {
            var t = Round(parent, "Tape", FarmTheme.Alpha(FarmTheme.Light(T.labelPaper, 0.4f), 0.8f), 3f);
            Place(t.rectTransform, anchor, Vector2.zero, new Vector2(length, 30f));
            t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            Wobble(t, 1.5f);
            return t;
        }

        // ── Fair and market pieces ────────────────────────────────────────────

        /// <summary>An ink stamp: an outlined, slightly worn box of text in one ink (rewards, grades, HARD).</summary>
        public static FarmLabel Stamp(Transform parent, string name, string text, Color ink, float fontSize, Vector2 size)
        {
            var box = Round(parent, name, new Color(1f, 1f, 1f, 0f), 10f);
            box.rectTransform.sizeDelta = size;
            Outline(box, FarmTheme.Alpha(ink, 0.9f), 5f);
            Rule(box, FarmTheme.Alpha(ink, 0.9f), 11f, 2f);
            Wobble(box, 1.3f);
            var p = box.Pattern;
            p.type = SDFPatternType.Noise;
            p.colorA = new Color(1f, 1f, 1f, 0f);
            p.colorB = new Color(1f, 1f, 1f, 1f);
            p.scale = new Vector2(9f, 9f);
            p.contrast = 3f;
            p.softness = 0.2f;
            p.strength = 0.35f;
            p.octaves = 2;
            p.blend = SDFPatternBlend.Mix;
            box.Pattern = p;
            var label = Label(box.transform, "Text", text.ToUpperInvariant(), fontSize, FarmTheme.Alpha(ink, 0.92f), null, true);
            Stretch(label.rectTransform, 16f, 6f, 16f, 6f);
            label.face.characterSpacing = 3f;
            box.gameObject.AddComponent<UiStamp>();
            return label;
        }

        /// <summary>A county-fair rosette with a star in the middle; the colour is the prize.</summary>
        public static RectTransform Rosette(Transform parent, string name, Color ribbon, float size, bool starFilled = true)
        {
            var root = Rect(parent, name);
            root.sizeDelta = new Vector2(size, size * 1.35f);
            for (int i = 0; i < 2; i++)
            {
                var tail = Round(root, "Tail", ribbon, 4f);
                Place(tail.rectTransform, new Vector2(0.5f, 1f), new Vector2(i == 0 ? -size * 0.14f : size * 0.14f, -size * 0.55f), new Vector2(size * 0.26f, size * 0.72f), new Vector2(0.5f, 1f));
                tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -12f : 12f);
                tail.bottomLeft = new SDFCorner { type = SDFCornerType.Step, size = size * 0.1f };
                tail.bottomRight = new SDFCorner { type = SDFCornerType.Step, size = size * 0.1f };
                tail.uniformCorners = false;
                Outline(tail, FarmTheme.Alpha(T.inkDark, 0.8f), 2.5f);
                Grain(tail, T.feltTexture, 0.5f);
            }
            var petals = Shape<SDFStar>(root, "Petals");
            Place(petals.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -size * 0.5f), new Vector2(size, size));
            petals.points = 18;
            petals.innerRadius = 0.93f;
            petals.tipRound = size * 0.05f;
            petals.innerRound = size * 0.02f;
            var pf = petals.Fill; pf.color = ribbon; petals.Fill = pf;
            Outline(petals, FarmTheme.Alpha(T.inkDark, 0.8f), 2.5f);
            Grain(petals, T.feltTexture, 0.45f);
            var disc = Circle(root, "Disc", T.labelPaper, size * 0.58f);
            Place(disc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -size * 0.5f), new Vector2(size * 0.58f, size * 0.58f));
            Outline(disc, FarmTheme.Alpha(T.inkDark, 0.8f), 2.5f);
            Rule(disc, FarmTheme.Alpha(ribbon, 0.9f), size * 0.05f, 2f);
            var star = Star(root, "Star", size * 0.42f, starFilled);
            Place(star.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -size * 0.5f), new Vector2(size * 0.42f, size * 0.42f));
            return root;
        }

        /// <summary>A string of bunting pennants across the top of a parent.</summary>
        public static RectTransform Bunting(Transform parent, float width, int flags, float y = 0f)
        {
            var root = Rect(parent, "Bunting");
            Place(root, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(width, 90f), new Vector2(0.5f, 1f));
            Twine(root, new Vector2(0f, -8f), new Vector2(width, -8f), 14f);
            var brand = FarmBrands.Current;
            Color[] inks = { T.tomato, T.labelPaper, brand.ground, T.sunInk, T.leafInk };
            float step = width / flags;
            for (int i = 0; i < flags; i++)
            {
                float x = step * (i + 0.5f);
                float sag = Mathf.Sin((x / width) * Mathf.PI) * 14f;
                // a rounded triangle pointing down: a three-point star with straight sides
                var flag = Shape<SDFStar>(root, "Flag");
                var rt = flag.rectTransform;
                float fs = Mathf.Min(step * 0.9f, 78f);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.78f);
                rt.anchoredPosition = new Vector2(x, -8f - sag);
                rt.sizeDelta = new Vector2(fs, fs);
                flag.points = 3;
                flag.innerRadius = 1f;
                flag.rotation = 180f;
                flag.tipRound = fs * 0.05f;
                var f = flag.Fill; f.color = inks[i % inks.Length]; flag.Fill = f;
                Grain(flag, T.feltTexture, 0.6f);
                Outline(flag, FarmTheme.Alpha(T.inkDark, 0.4f), 2f);
                rt.gameObject.AddComponent<UiSwing>().amplitude = 0.6f;
            }
            return root;
        }

        /// <summary>A die-cut sticker: art with a white border and a lifted corner.</summary>
        public static RectTransform Sticker(Transform parent, string name, Vector2 size, Color backing)
        {
            var root = Rect(parent, name);
            root.sizeDelta = size;
            var edge = Round(root, "Edge", Color.white, Mathf.Min(size.x, size.y) * 0.22f);
            Stretch(edge.rectTransform, -8f, -8f, -8f, -8f);
            Shadow(edge, FarmTheme.Alpha(T.inkDark, 0.3f), new Vector2(3f, -6f), 4f);
            Wobble(edge, 1.4f);
            var bg = Round(root, "Backing", backing, Mathf.Min(size.x, size.y) * 0.18f);
            Stretch(bg.rectTransform);
            var curl = Round(root, "Curl", FarmTheme.Hex("E9E2D2"), 6f);
            Place(curl.rectTransform, new Vector2(1f, 0f), new Vector2(-6f, 6f), new Vector2(size.x * 0.24f, size.x * 0.24f));
            curl.topRight = new SDFCorner { type = SDFCornerType.Chamfer, size = size.x * 0.24f };
            curl.uniformCorners = false;
            Shadow(curl, FarmTheme.Alpha(T.inkDark, 0.25f), new Vector2(-3f, 3f), 3f);
            return root;
        }
    }
}
