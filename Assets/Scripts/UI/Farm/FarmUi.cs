using LostOasis.SDF;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>Colour roles for buttons. One <see cref="Primary"/> per screen.</summary>
    public enum ButtonStyle { Primary, Secondary, Cream, Sun, Sky, Wood, Berry }

    /// <summary>
    /// Factory for the farm UI: rect helpers, SDF shapes with the farm recipe (chunky barn-brown
    /// outline, soft pillow bevel, a darker "lip" shadow under anything pressable, a glossy top
    /// highlight) and the composite widgets built from them. All widgets are plain uGUI plus
    /// LostOasis SDF graphics, so a screen is a handful of batched quads.
    /// <para>
    /// Material discipline: every look resolves to one shared SDF material, so states never touch
    /// SDF settings at runtime - presses move and scale transforms, fades use CanvasGroups and tints
    /// use the vertex colour (<see cref="Graphic.color"/>).
    /// </para>
    /// </summary>
    public static partial class FarmUi
    {
        static FarmTheme T => FarmTheme.Active;

        /// <summary>
        /// Corner radius for pills and circles. The shader clamps the radius to half the shape's
        /// size, and the radius is part of the material, so one huge value lets every pill and circle
        /// of every size share one material (one batch).
        /// </summary>
        public const float Pill = 4096f;

        // ── Rects ─────────────────────────────────────────────────────────────

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Fills the parent, inset by the given margins.</summary>
        public static RectTransform Stretch(RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Anchors to one point of the parent (0..1 each axis) with a fixed size.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Spans the parent's width at a fixed height, pinned to the top (1) or bottom (0).</summary>
        public static RectTransform Band(RectTransform rt, float edge, float height, float offset = 0f, float side = 0f)
        {
            rt.anchorMin = new Vector2(0f, edge);
            rt.anchorMax = new Vector2(1f, edge);
            rt.pivot = new Vector2(0.5f, edge);
            rt.sizeDelta = new Vector2(-side * 2f, height);
            rt.anchoredPosition = new Vector2(0f, edge > 0.5f ? -offset : offset);
            return rt;
        }

        public static CanvasGroup Group(Component c)
        {
            var g = c.GetComponent<CanvasGroup>();
            return g != null ? g : c.gameObject.AddComponent<CanvasGroup>();
        }

        // ── SDF shapes ────────────────────────────────────────────────────────

        public static TShape Shape<TShape>(Transform parent, string name) where TShape : SDFGraphic
        {
            var rt = Rect(parent, name);
            var g = rt.gameObject.AddComponent<TShape>();
            g.raycastTarget = false;
            g.color = Color.white;
            return g;
        }

        public static SDFRectangle Round(Transform parent, string name, Color fill, float radius)
        {
            var r = Shape<SDFRectangle>(parent, name);
            r.SetCornerRadius(radius);
            var f = r.Fill;
            f.color = fill;
            r.Fill = f;
            return r;
        }

        public static SDFRectangle Circle(Transform parent, string name, Color fill, float size)
        {
            var c = Round(parent, name, fill, Pill);
            c.rectTransform.sizeDelta = new Vector2(size, size);
            return c;
        }

        public static void Outline(SDFGraphic g, Color color, float width, SDFOutlineAlign align = SDFOutlineAlign.Inner)
        {
            var o = g.Outline;
            o.enabled = width > 0f;
            o.color = color;
            o.width = width;
            o.align = align;
            o.softness = 0f;
            g.Outline = o;
        }

        /// <summary>Linear gradient, <paramref name="top"/> above <paramref name="bottom"/>.</summary>
        public static void Gradient(SDFGraphic g, Color top, Color bottom)
        {
            var gr = g.Gradient;
            gr.mode = SDFGradientMode.Linear;
            gr.angle = 90f;
            gr.colorA = top;
            gr.colorB = bottom;
            gr.scale = 1f;
            gr.power = 1f;
            gr.dither = 1f;
            g.Gradient = gr;
        }

        /// <summary>Drop shadow. A zero-blur shadow straight down reads as a chunky 3D lip.</summary>
        public static void Shadow(SDFGraphic g, Color color, Vector2 offset, float blur, float spread = 0f)
        {
            var s = g.Shadow;
            s.drop = true;
            s.color = color;
            s.offset = offset;
            s.blur = blur;
            s.spread = spread;
            s.quality = SDFShadowQuality.Approximate;
            g.Shadow = s;
        }

        public static void InnerShadow(SDFGraphic g, Color color, Vector2 offset, float blur)
        {
            var s = g.Shadow;
            s.inner = true;
            s.innerColor = color;
            s.innerOffset = offset;
            s.innerBlur = blur;
            g.Shadow = s;
        }

        /// <summary>Soft pillow bevel lit from the top left: makes flat shapes look squishy.</summary>
        public static void Pillow(SDFGraphic g, float width, float opacity = 0.5f)
        {
            var b = g.Bevel;
            b.enabled = true;
            b.width = width;
            b.strength = 0.9f;
            b.profile = SDFBevelProfile.Pillow;
            b.lightAngle = 115f;
            b.lightElevation = 50f;
            b.highlightColor = new Color(1f, 1f, 1f, 1f);
            b.shadowColor = FarmTheme.Alpha(T.woodDark, 1f);
            b.specularPower = 40f;
            b.specularIntensity = 0.35f;
            b.opacity = opacity;
            g.Bevel = b;
        }

        /// <summary>A glossy candy highlight band across the top.</summary>
        public static void Gloss(SDFGraphic g, float intensity = 0.4f, float y = 0.5f, float halfHeight = 0.16f)
        {
            var h = g.Highlights;
            h.mode = SDFHighlightMode.Rectangle;
            h.rect = new Vector4(0f, y, 0.74f, halfHeight);
            h.rectRound = 1f;
            h.softness = 0.35f;
            h.intensity = intensity;
            h.tint = Color.white;
            g.Highlights = h;
        }

        public static void Idle(SDFGraphic g, float shimmer, float glow = 0f, float pulse = 0f)
        {
            var a = g.Animation;
            a.enabled = true;
            a.idle = new SDFAnimationChannel { speed = 0.5f, shimmerSpeed = 0.6f, shimmer = shimmer, glow = glow, pulse = pulse };
            a.active = new SDFAnimationChannel { speed = 1.4f, shimmerSpeed = 1.6f, shimmer = Mathf.Max(shimmer, 0.45f), glow = Mathf.Max(glow, 0.3f), pulse = 0.02f };
            a.blendDuration = 0.16f;
            a.randomizePhase = true;
            g.Animation = a;
        }

        // ── Surfaces ──────────────────────────────────────────────────────────

        /// <summary>The main cream card: brown outline, pillow edge, soft drop shadow.</summary>
        public static SDFRectangle Card(Transform parent, string name, Color? fill = null, float? radius = null)
        {
            if (T.IsStand) return Sheet(parent, name, fill, radius ?? 14f);
            var c = Round(parent, name, fill ?? T.cream, radius ?? T.radius);
            Gradient(c, FarmTheme.Light(fill ?? T.cream, 0.35f), fill ?? T.cream);
            Outline(c, T.outline, T.outlineWidth);
            Pillow(c, 18f, 0.35f);
            Shadow(c, T.shadow, new Vector2(0f, -12f), 18f);
            return c;
        }

        /// <summary>A recessed well inside a card (goal boxes, rows).</summary>
        public static SDFRectangle Well(Transform parent, string name, Color? fill = null, float? radius = null)
        {
            if (T.IsStand) return StandWell(parent, name, fill, radius);
            var w = Round(parent, name, fill ?? T.parchment, radius ?? T.radius * 0.7f);
            InnerShadow(w, FarmTheme.Alpha(T.woodDark, 0.35f), new Vector2(0f, -4f), 8f);
            Outline(w, FarmTheme.Alpha(T.wood, 0.55f), 3f);
            return w;
        }

        /// <summary>A wooden sign plank with grain and two nails.</summary>
        public static SDFRectangle Plank(Transform parent, string name, Color? wood = null)
        {
            var baseColor = wood ?? T.wood;
            var p = Round(parent, name, baseColor, 22f);
            Gradient(p, FarmTheme.Light(baseColor, 0.12f), FarmTheme.Shade(baseColor, 0.1f));
            Outline(p, T.woodDark, 6f);
            if (T.IsStand)
            {
                // dry wood: matte, a little hand-cut, printed outline
                Print(p);
                Wobble(p, 1.2f);
                Shadow(p, FarmTheme.Alpha(T.inkDark, 0.3f), new Vector2(4f, -8f), 5f);
            }
            else
            {
                Pillow(p, 12f, 0.4f);
                Shadow(p, T.shadow, new Vector2(0f, -10f), 12f);
            }
            var pat = p.Pattern;
            pat.type = SDFPatternType.Stripes;
            pat.colorA = FarmTheme.Shade(baseColor, 0.18f);
            pat.colorB = baseColor;
            pat.scale = new Vector2(1f, 7f);
            pat.angle = 0f;
            pat.contrast = 1f;
            pat.softness = 0.6f;
            pat.strength = 0.22f;
            pat.blend = SDFPatternBlend.Multiply;
            pat.warp = 0.35f;
            pat.octaves = 1;
            pat.thickness = 0.35f;
            p.Pattern = pat;
            for (int i = 0; i < 2; i++)
            {
                var nail = Circle(p.transform, "Nail", FarmTheme.Shade(T.woodDark, 0.1f), 14f);
                Place(nail.rectTransform, new Vector2(i == 0 ? 0f : 1f, 0.5f), new Vector2(i == 0 ? 24f : -24f, 0f), new Vector2(14f, 14f));
                if (!T.IsStand) Gloss(nail, 0.5f, 0.35f, 0.25f);
            }
            return p;
        }

        // ── Text ──────────────────────────────────────────────────────────────

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
                                           bool display = true, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = display ? T.displayFont : T.bodyFont;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.enableAutoSizing = false;
            rt.gameObject.AddComponent<FarmTextFit>();
            return t;
        }

        /// <summary>Display text with a soft offset copy behind it: readable on any colour without cloning the font material.</summary>
        public static FarmLabel Label(Transform parent, string name, string text, float size, Color color, Color? shadow = null,
                                      bool display = true, TextAlignmentOptions align = TextAlignmentOptions.Center, float shadowOffset = 4f)
        {
            var rt = Rect(parent, name);
            var label = rt.gameObject.AddComponent<FarmLabel>();
            if (shadow.HasValue)
            {
                label.shadow = Text(rt, "Shadow", text, size, shadow.Value, display, align);
                Stretch(label.shadow.rectTransform);
                label.shadow.rectTransform.anchoredPosition = new Vector2(0f, -shadowOffset);
            }
            label.face = Text(rt, "Face", text, size, color, display, align);
            Stretch(label.face.rectTransform);
            return label;
        }

        /// <summary>Small uppercase tracked label above a title ("AREA 3", "GOAL").</summary>
        public static TextMeshProUGUI Eyebrow(Transform parent, string text, Color? color = null)
        {
            var t = Text(parent, "Eyebrow", text.ToUpperInvariant(), T.caption, color ?? T.inkSoft);
            t.characterSpacing = T.eyebrowTracking;
            return t;
        }

        // ── Buttons ───────────────────────────────────────────────────────────

        public static void StyleColors(ButtonStyle style, out Color fill, out Color text, out Color textShadow)
        {
            if (T.IsStand) { StandColors(style, out fill, out text, out textShadow, out _); return; }
            switch (style)
            {
                case ButtonStyle.Primary: fill = T.strawberry; text = Color.white; textShadow = FarmTheme.Alpha(T.strawberryDark, 0.9f); break;
                case ButtonStyle.Secondary: fill = T.meadow; text = Color.white; textShadow = FarmTheme.Alpha(T.meadowDark, 0.9f); break;
                case ButtonStyle.Sun: fill = T.sunflower; text = T.ink; textShadow = FarmTheme.Alpha(Color.white, 0.55f); break;
                case ButtonStyle.Sky: fill = T.skyDeep; text = Color.white; textShadow = FarmTheme.Alpha(FarmTheme.Shade(T.skyDeep, 0.35f), 0.9f); break;
                case ButtonStyle.Berry: fill = T.berry; text = Color.white; textShadow = FarmTheme.Alpha(FarmTheme.Shade(T.berry, 0.4f), 0.9f); break;
                case ButtonStyle.Wood: fill = T.wood; text = Color.white; textShadow = FarmTheme.Alpha(T.woodDark, 0.9f); break;
                default: fill = T.cream; text = T.ink; textShadow = FarmTheme.Alpha(Color.white, 0.6f); break;
            }
        }

        /// <summary>
        /// A chunky candy pill button: gradient body, brown outline, dark lip underneath, gloss band.
        /// The root is the hit area; everything visible sits on a child "Face" that springs.
        /// </summary>
        public static FarmButton Button(Transform parent, string name, string text, ButtonStyle style, float width, float? height = null)
        {
            float h = height ?? T.buttonHeight;
            if (T.IsStand) return StandButton(parent, name, text, style, width, h);
            var root = Rect(parent, name);
            root.sizeDelta = new Vector2(width, h);
            var hit = root.gameObject.AddComponent<UiHitArea>();

            var face = Rect(root, "Face");
            Stretch(face);
            StyleColors(style, out var fill, out var ink, out var inkShadow);
            var body = Round(face, "Body", fill, Pill);
            Stretch(body.rectTransform);
            Gradient(body, FarmTheme.Light(fill, 0.22f), FarmTheme.Shade(fill, 0.08f));
            Outline(body, T.outline, T.outlineWidth);
            Pillow(body, 18f, 0.45f);
            Shadow(body, FarmTheme.Shade(fill, 0.45f), new Vector2(0f, -T.lip), 0f, 0f);
            Gloss(body, 0.42f, 0.46f, 0.15f);

            var button = root.gameObject.AddComponent<FarmButton>();
            button.targetGraphic = hit;
            button.face = face;
            button.body = body;
            if (!string.IsNullOrEmpty(text))
            {
                var label = Label(face, "Label", text.ToUpperInvariant(), h > T.buttonHeightSmall ? T.button : T.button * 0.8f, ink, inkShadow);
                Stretch(label.rectTransform, 24f, 0f, 24f, T.lip * 0.35f);
                label.face.characterSpacing = T.buttonTracking;
                if (label.shadow != null) label.shadow.characterSpacing = T.buttonTracking;
                button.label = label;
            }
            return button;
        }

        /// <summary>A round button holding an icon (pause, settings, close, arrows).</summary>
        public static FarmButton IconButton(Transform parent, string name, FarmIcon icon, ButtonStyle style, float size, Color? iconColor = null)
        {
            var b = Button(parent, name, null, style, size, size);
            StyleColors(style, out _, out var ink, out _);
            var ic = FarmIcons.Build(icon, b.face, size * 0.52f, iconColor ?? ink);
            ic.anchoredPosition = new Vector2(0f, T.lip * 0.2f);
            b.icon = ic;
            return b;
        }

        // ── Pieces ────────────────────────────────────────────────────────────

        /// <summary>A golden star; unfilled stars are a faint socket.</summary>
        public static SDFStar Star(Transform parent, string name, float size, bool filled)
        {
            var s = Shape<SDFStar>(parent, name);
            s.rectTransform.sizeDelta = new Vector2(size, size);
            s.points = 5;
            s.innerRadius = 0.52f;
            s.tipRound = size * 0.06f;
            s.innerRound = size * 0.04f;
            SetStarFilled(s, filled);
            return s;
        }

        public static void SetStarFilled(SDFStar s, bool filled)
        {
            if (T.IsStand) { StandStar(s, filled); return; }
            var f = s.Fill;
            f.color = filled ? T.sunflower : FarmTheme.Alpha(T.woodDark, 0.25f);
            s.Fill = f;
            if (filled)
            {
                Gradient(s, FarmTheme.Light(T.sunflower, 0.35f), T.sunflowerDark);
                Outline(s, FarmTheme.Shade(T.sunflowerDark, 0.35f), 4f);
                Gloss(s, 0.4f, 0.3f, 0.2f);
            }
            else
            {
                var g = s.Gradient; g.mode = SDFGradientMode.None; s.Gradient = g;
                Outline(s, FarmTheme.Alpha(T.woodDark, 0.35f), 3f);
                var h = s.Highlights; h.mode = SDFHighlightMode.Off; s.Highlights = h;
            }
        }

        /// <summary>A progress meter: recessed track and a sprung pill fill.</summary>
        public static FarmMeter Meter(Transform parent, string name, Color fill, float height)
        {
            if (T.IsStand) return StandMeter(parent, name, fill, height);
            var track = Round(parent, name, FarmTheme.Alpha(T.woodDark, 0.22f), Pill);
            InnerShadow(track, FarmTheme.Alpha(T.woodDark, 0.45f), new Vector2(0f, -3f), 6f);
            var fillShape = Round(track.transform, "Fill", fill, Pill);
            var frt = fillShape.rectTransform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(0f, 1f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.offsetMin = new Vector2(3f, 3f);
            frt.offsetMax = new Vector2(0f, -3f);
            Gradient(fillShape, FarmTheme.Light(fill, 0.3f), FarmTheme.Shade(fill, 0.08f));
            Gloss(fillShape, 0.45f, 0.45f, 0.14f);
            var meter = track.gameObject.AddComponent<FarmMeter>();
            meter.fill = frt;
            return meter;
        }

        /// <summary>A banner ribbon with swallow tails for titles ("Level 34", "Level Complete!").</summary>
        public static FarmLabel Ribbon(Transform parent, string name, string text, Color color, float width, float height = 132f)
        {
            if (T.IsStand) return CrateLabel(parent, name, text, color, width, height);
            var bar = Shape<SDFTitleBar>(parent, name);
            bar.rectTransform.sizeDelta = new Vector2(width, height);
            bar.ApplyClassicRibbonPreset();
            bar.arcTop = 10f;
            bar.arcBottom = -6f;
            bar.edgeWidth = 64f;
            bar.edgeOffset = -18f;
            var f = bar.Fill;
            f.color = color;
            bar.Fill = f;
            Gradient(bar, FarmTheme.Light(color, 0.2f), FarmTheme.Shade(color, 0.1f));
            Outline(bar, T.outline, T.outlineWidth);
            Pillow(bar, 14f, 0.4f);
            Shadow(bar, T.shadow, new Vector2(0f, -10f), 12f);
            Gloss(bar, 0.35f, 0.42f, 0.14f);
            var label = Label(bar.transform, "Title", text, T.title, Color.white, FarmTheme.Alpha(FarmTheme.Shade(color, 0.45f), 0.95f));
            Stretch(label.rectTransform, 40f, 0f, 40f, 12f);
            return label;
        }

        /// <summary>A counter pill for the top bar: icon on the left, value on the right, optional plus button.</summary>
        public static FarmLabel Chip(Transform parent, string name, FarmIcon icon, Color iconColor, float width, out RectTransform root)
        {
            if (T.IsStand) return StandTag(parent, name, icon, iconColor, width, out root);
            float h = T.chipHeight;
            var body = Round(parent, name, T.cream, Pill);
            root = body.rectTransform;
            root.sizeDelta = new Vector2(width, h);
            Outline(body, T.outline, 5f);
            Shadow(body, FarmTheme.Alpha(T.woodDark, 0.35f), new Vector2(0f, -6f), 0f);
            Pillow(body, 10f, 0.35f);
            var ic = FarmIcons.Build(icon, root, h * 0.95f, iconColor);
            Place(ic, new Vector2(0f, 0.5f), new Vector2(h * 0.35f, 2f), ic.sizeDelta);
            var value = Label(root, "Value", "0", T.heading * 0.9f, T.ink, FarmTheme.Alpha(Color.white, 0.8f), true, TextAlignmentOptions.Center, 3f);
            Stretch(value.rectTransform, h * 0.85f, 0f, 16f, 4f);
            return value;
        }

        /// <summary>A speech bubble with a tail pointing down-left toward a character.</summary>
        public static TextMeshProUGUI Bubble(Transform parent, string name, float width, float height, out RectTransform root)
        {
            if (T.IsStand) return StandBubble(parent, name, width, height, out root);
            var body = Round(parent, name, T.white, 34f);
            root = body.rectTransform;
            root.sizeDelta = new Vector2(width, height);
            Outline(body, T.outline, 5f);
            Shadow(body, T.shadow, new Vector2(0f, -8f), 10f);
            var tail = Round(root, "Tail", T.white, 6f);
            Place(tail.rectTransform, new Vector2(0f, 0f), new Vector2(70f, 4f), new Vector2(40f, 40f));
            tail.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            Outline(tail, T.outline, 5f);
            tail.transform.SetAsFirstSibling();
            var text = Text(root, "Text", "", T.body, T.ink, false);
            Stretch(text.rectTransform, 30f, 18f, 30f, 18f);
            FarmTextFit.For(text).Grow(root, height * 1.8f);
            return text;
        }
    }

    /// <summary>A display label: a face text with an optional offset shadow copy.</summary>
    [AddComponentMenu("")]
    public sealed class FarmLabel : MonoBehaviour
    {
        public TextMeshProUGUI face, shadow;
        string current;

        public RectTransform rectTransform => (RectTransform)transform;

        public string text
        {
            get => current;
            set
            {
                if (current == value) return;
                current = value;
                if (face != null) face.text = value;
                if (shadow != null) shadow.text = value;
            }
        }

        public Color color
        {
            get => face != null ? face.color : Color.white;
            set { if (face != null) face.color = value; }
        }

        public float fontSize
        {
            set
            {
                if (face != null) face.fontSize = value;
                if (shadow != null) shadow.fontSize = value;
            }
        }
    }

    /// <summary>An invisible graphic that only catches raycasts (button hit areas, blockers).</summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiHitArea : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();

        public override void SetMaterialDirty() { }
        public override void SetVerticesDirty() { }
    }
}
