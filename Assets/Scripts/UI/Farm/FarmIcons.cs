using System.Collections.Generic;

using LostOasis.SDF;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    public enum FarmIcon { Heart, Coin, Star, Gear, Pause, Close, Play, Lock, Left, Right, Check, Plus, Paw, Basket, Drop, Map, Crown, Shuffle, Snow, Chain, Sparkle, Crate }

    /// <summary>
    /// Icons drawn from a few SDF primitives (circles, rounded bars, stars), so they stay crisp at
    /// any size and batch with the rest of the UI - no icon atlas needed. Each icon is a container
    /// RectTransform of the requested size.
    /// </summary>
    public static class FarmIcons
    {
        static FarmTheme T => FarmTheme.Active;

        static readonly Dictionary<FarmIcon, Sprite> icons8 = new Dictionary<FarmIcon, Sprite>();

        /// <summary>
        /// The Icons8 picture for this icon, from <c>Resources/FarmUI/Icons8/&lt;icon&gt;.png</c>, or null to draw
        /// the SDF glyph. The free Icons8 licence needs the "Icons by Icons8" credit (see the README there).
        /// </summary>
        public static Sprite Icons8(FarmIcon icon)
        {
            if (icons8.TryGetValue(icon, out var s)) return s;
            var tex = Resources.Load<Texture2D>("FarmUI/Icons8/" + icon);
            s = tex != null ? Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
            if (s != null) s.name = "Icons8 " + icon;
            icons8[icon] = s;
            return s;
        }

        public static RectTransform Build(FarmIcon icon, Transform parent, float size, Color color)
        {
            var root = FarmUi.Rect(parent, icon + " Icon");
            root.sizeDelta = new Vector2(size, size);
            var art = Icons8(icon);
            if (art != null)
            {
                // hand-drawn Icons8 art (Doodle style) replaces the generic SDF glyph; it keeps its own colours
                var img = root.gameObject.AddComponent<Image>();
                img.sprite = art;
                img.preserveAspect = true;
                img.raycastTarget = false;
                return root;
            }
            switch (icon)
            {
                case FarmIcon.Heart: Heart(root, size, color); break;
                case FarmIcon.Coin: Coin(root, size); break;
                case FarmIcon.Star:
                    var st = FarmUi.Star(root, "Star", size * 0.95f, true);
                    FarmUi.Place(st.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, st.rectTransform.sizeDelta);
                    break;
                case FarmIcon.Gear: Gear(root, size, color); break;
                case FarmIcon.Pause:
                    Bar(root, color, new Vector2(-size * 0.17f, 0f), size * 0.2f, size * 0.7f, 0f);
                    Bar(root, color, new Vector2(size * 0.17f, 0f), size * 0.2f, size * 0.7f, 0f);
                    break;
                case FarmIcon.Close:
                    Bar(root, color, Vector2.zero, size * 0.2f, size * 0.85f, 45f);
                    Bar(root, color, Vector2.zero, size * 0.2f, size * 0.85f, -45f);
                    break;
                case FarmIcon.Plus:
                    Bar(root, color, Vector2.zero, size * 0.22f, size * 0.8f, 0f);
                    Bar(root, color, Vector2.zero, size * 0.22f, size * 0.8f, 90f);
                    break;
                case FarmIcon.Check:
                    Bar(root, color, new Vector2(-size * 0.2f, -size * 0.06f), size * 0.2f, size * 0.46f, 45f);
                    Bar(root, color, new Vector2(size * 0.1f, 0.02f * size), size * 0.2f, size * 0.8f, -40f);
                    break;
                case FarmIcon.Play: Chevron(root, color, Vector2.zero, size * 0.8f, 1f); break;
                case FarmIcon.Right: Chevron(root, color, new Vector2(-size * 0.04f, 0f), size * 0.8f, 1f); break;
                case FarmIcon.Left: Chevron(root, color, new Vector2(size * 0.04f, 0f), size * 0.8f, -1f); break;
                case FarmIcon.Lock: Lock(root, size, color); break;
                case FarmIcon.Paw: Paw(root, size, color); break;
                case FarmIcon.Basket: Basket(root, size, color); break;
                case FarmIcon.Drop: Drop(root, size, color); break;
                case FarmIcon.Map: Pin(root, size, color); break;
                case FarmIcon.Crown: Crown(root, size); break;
                case FarmIcon.Snow:
                    for (int i = 0; i < 3; i++) Bar(root, color, Vector2.zero, size * 0.16f, size * 0.9f, i * 60f);
                    Dot(root, color, Vector2.zero, size * 0.3f);
                    break;
                case FarmIcon.Chain:
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var link = FarmUi.Round(root, "Link", FarmTheme.Alpha(color, 0f), size * 0.17f);
                        FarmUi.Place(link.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(i * size * 0.17f, i * size * 0.17f), new Vector2(size * 0.62f, size * 0.36f));
                        link.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
                        FarmUi.Outline(link, color, size * 0.1f);
                    }
                    break;
                case FarmIcon.Sparkle:
                    var sp = FarmUi.Shape<SDFStar>(root, "Sparkle");
                    FarmUi.Place(sp.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
                    sp.points = 4;
                    sp.innerRadius = 0.32f;
                    sp.tipRound = size * 0.03f;
                    sp.innerRound = size * 0.05f;
                    var spf = sp.Fill; spf.color = color; sp.Fill = spf;
                    break;
                case FarmIcon.Crate:
                    var box = FarmUi.Round(root, "Box", color, size * 0.08f);
                    FarmUi.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.8f, size * 0.8f));
                    FarmUi.Outline(box, FarmTheme.Shade(color, 0.35f), size * 0.07f);
                    Bar(root, FarmTheme.Shade(color, 0.35f), Vector2.zero, size * 0.09f, size * 0.95f, 45f);
                    break;
                case FarmIcon.Shuffle:
                    Bar(root, color, new Vector2(-size * 0.05f, size * 0.2f), size * 0.16f, size * 0.62f, 90f);
                    Chevron(root, color, new Vector2(size * 0.2f, size * 0.2f), size * 0.4f, 1f);
                    Bar(root, color, new Vector2(size * 0.05f, -size * 0.2f), size * 0.16f, size * 0.62f, 90f);
                    Chevron(root, color, new Vector2(-size * 0.2f, -size * 0.2f), size * 0.4f, -1f);
                    break;
            }
            return root;
        }

        static SDFRectangle Bar(RectTransform root, Color color, Vector2 pos, float thickness, float length, float angle)
        {
            var b = FarmUi.Round(root, "Bar", color, FarmUi.Pill);
            FarmUi.Place(b.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(thickness, length));
            b.rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
            return b;
        }

        static SDFRectangle Dot(RectTransform root, Color color, Vector2 pos, float size)
        {
            var c = FarmUi.Circle(root, "Dot", color, size);
            FarmUi.Place(c.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            return c;
        }

        /// <summary>
        /// An arrow head from two rounded bars meeting at the tip; <paramref name="dir"/> +1 points right,
        /// -1 left. <paramref name="size"/> is the arrow's height; <paramref name="pos"/> is its visual centre.
        /// </summary>
        static void Chevron(RectTransform root, Color color, Vector2 pos, float size, float dir)
        {
            float t = size * 0.26f;
            float len = size * 0.62f;
            float dy = len * 0.3536f;   // half a bar's reach along each axis at 45 degrees
            // the bars' centres share x; they meet at the tip, dy to the right (or left) of it
            Bar(root, color, pos + new Vector2(0f, dy - t * 0.12f), t, len, dir * 45f);
            Bar(root, color, pos + new Vector2(0f, -dy + t * 0.12f), t, len, -dir * 45f);
        }

        /// <summary>A rounded square turned 45 degrees: the point of drops, pins and crown spikes.</summary>
        static SDFRectangle Diamond(RectTransform root, Color color, Vector2 pos, float size, float round = 0.12f)
        {
            var d = FarmUi.Round(root, "Diamond", color, size * round);
            FarmUi.Place(d.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            d.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            return d;
        }

        /// <summary>Two circles over a square turned 45°.</summary>
        static void Heart(RectTransform root, float size, Color color)
        {
            float a = size / 1.707f;
            float d = 0.0732f * a;
            float k = a / (2f * Mathf.Sqrt(2f));
            var sq = FarmUi.Round(root, "Point", color, a * 0.08f);
            FarmUi.Place(sq.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -d), new Vector2(a, a));
            sq.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            var l = Dot(root, color, new Vector2(-k, -d + k), a);
            var r = Dot(root, color, new Vector2(k, -d + k), a);
            FarmUi.Gloss(l, 0.55f, 0.3f, 0.18f);
            FarmUi.Gradient(sq, color, FarmTheme.Shade(color, 0.15f));
            FarmUi.Gradient(r, FarmTheme.Light(color, 0.08f), color);
        }

        static void Coin(RectTransform root, float size)
        {
            var outer = Dot(root, T.sunflower, Vector2.zero, size * 0.9f);
            FarmUi.Gradient(outer, FarmTheme.Light(T.sunflower, 0.3f), T.sunflowerDark);
            FarmUi.Outline(outer, FarmTheme.Shade(T.sunflowerDark, 0.3f), size * 0.05f);
            var inner = Dot(root, FarmTheme.Light(T.sunflower, 0.15f), Vector2.zero, size * 0.58f);
            FarmUi.Outline(inner, FarmTheme.Alpha(T.sunflowerDark, 0.8f), size * 0.035f);
            FarmUi.Gloss(outer, 0.5f, 0.35f, 0.2f);
            var star = FarmUi.Star(root, "Mark", size * 0.34f, true);
            FarmUi.Place(star.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, star.rectTransform.sizeDelta);
        }

        /// <summary>A cog: a disc with eight rounded teeth and a hub.</summary>
        static void Gear(RectTransform root, float size, Color color)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                float rad = a * Mathf.Deg2Rad;
                var dir = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
                var tooth = FarmUi.Round(root, "Tooth", color, size * 0.05f);
                FarmUi.Place(tooth.rectTransform, new Vector2(0.5f, 0.5f), dir * size * 0.36f, new Vector2(size * 0.2f, size * 0.24f));
                tooth.rectTransform.localEulerAngles = new Vector3(0f, 0f, a);
            }
            var disc = Dot(root, color, Vector2.zero, size * 0.74f);
            FarmUi.Gloss(disc, 0.3f, 0.35f, 0.18f);
            var hub = Dot(root, FarmTheme.Shade(color, 0.35f), Vector2.zero, size * 0.3f);
            hub.color = Color.white;
        }

        static void Lock(RectTransform root, float size, Color color)
        {
            var shackle = FarmUi.Round(root, "Shackle", FarmTheme.Alpha(color, 0f), size * 0.25f);
            FarmUi.Place(shackle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, size * 0.16f), new Vector2(size * 0.5f, size * 0.6f));
            FarmUi.Outline(shackle, color, size * 0.11f);
            var body = FarmUi.Round(root, "Body", color, size * 0.1f);
            FarmUi.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -size * 0.17f), new Vector2(size * 0.72f, size * 0.52f));
            FarmUi.Gloss(body, 0.35f, 0.4f, 0.18f);
            var hole = Dot(root, FarmTheme.Shade(color, 0.45f), new Vector2(0f, -size * 0.15f), size * 0.14f);
            hole.color = Color.white;
        }

        static void Paw(RectTransform root, float size, Color color)
        {
            var pad = FarmUi.Round(root, "Pad", color, size * 0.22f);
            FarmUi.Place(pad.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -size * 0.14f), new Vector2(size * 0.52f, size * 0.44f));
            Dot(root, color, new Vector2(-size * 0.33f, size * 0.08f), size * 0.2f);
            Dot(root, color, new Vector2(-size * 0.12f, size * 0.27f), size * 0.21f);
            Dot(root, color, new Vector2(size * 0.12f, size * 0.27f), size * 0.21f);
            Dot(root, color, new Vector2(size * 0.33f, size * 0.08f), size * 0.2f);
        }

        /// <summary>A wide woven basket with a hoop handle (reads as "shop", not as a padlock).</summary>
        static void Basket(RectTransform root, float size, Color color)
        {
            var handle = FarmUi.Round(root, "Handle", FarmTheme.Alpha(color, 0f), FarmUi.Pill);
            FarmUi.Place(handle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, size * 0.06f), new Vector2(size * 0.7f, size * 0.62f));
            FarmUi.Outline(handle, color, size * 0.075f);
            var body = FarmUi.Round(root, "Body", color, size * 0.14f);
            FarmUi.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -size * 0.2f), new Vector2(size * 0.96f, size * 0.42f));
            var weave = body.Pattern;
            weave.type = SDFPatternType.Checker;
            weave.colorA = FarmTheme.Shade(color, 0.3f);
            weave.colorB = color;
            weave.scale = new Vector2(6f, 3f);
            weave.contrast = 1f;
            weave.softness = 0.2f;
            weave.strength = 0.35f;
            weave.blend = SDFPatternBlend.Mix;
            weave.octaves = 1;
            weave.thickness = 0.5f;
            body.Pattern = weave;
            var rim = FarmUi.Round(root, "Rim", FarmTheme.Shade(color, 0.2f), FarmUi.Pill);
            FarmUi.Place(rim.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, size * 0.01f), new Vector2(size * 1.02f, size * 0.13f));
        }

        static void Drop(RectTransform root, float size, Color color)
        {
            var ball = Dot(root, color, new Vector2(0f, -size * 0.12f), size * 0.66f);
            Diamond(root, color, new Vector2(0f, size * 0.1f), size * 0.466f, 0.04f);
            FarmUi.Gloss(ball, 0.55f, 0.25f, 0.2f);
        }

        static void Pin(RectTransform root, float size, Color color)
        {
            Diamond(root, color, new Vector2(0f, -size * 0.1f), size * 0.42f, 0.06f);
            Dot(root, color, new Vector2(0f, size * 0.1f), size * 0.6f);
            var hole = Dot(root, Color.white, new Vector2(0f, size * 0.1f), size * 0.24f);
            hole.color = Color.white;
        }

        static void Crown(RectTransform root, float size)
        {
            var band = FarmUi.Round(root, "Band", T.sunflower, size * 0.06f);
            FarmUi.Place(band.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -size * 0.2f), new Vector2(size * 0.8f, size * 0.28f));
            for (int i = -1; i <= 1; i++)
            {
                Diamond(root, T.sunflower, new Vector2(i * size * 0.28f, size * 0.04f), size * 0.3f, 0.1f);
                Dot(root, i == 0 ? T.strawberry : T.sky, new Vector2(i * size * 0.28f, size * 0.3f), size * 0.13f);
            }
            FarmUi.Gloss(band, 0.45f, 0.3f, 0.2f);
        }
    }
}
