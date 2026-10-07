using FruitBlast.Backdrops;

using LostOasis.SDF;

using UnityEngine;

namespace FruitBlast.UI.Farm
{
    /// <summary>The printed pattern an area's labels and picnic cloth use.</summary>
    public enum BrandPattern { Gingham, Dots, Woodtype, Sunburst }

    /// <summary>
    /// One area's crate-label brand: the inks its labels are printed in, its pattern and its juice.
    /// Each world has its own print tradition (Sunny Farm: feed-sack pastels and gingham; Tropical
    /// Beach: risograph fluoro and teal; Fruit Orchard: early crate-label greens and golds; Sunset
    /// Bay: deco crate blues and citrus) and every area within it is nudged by a seed, so no two
    /// neighbouring areas print quite alike. Nothing here needs new art.
    /// </summary>
    public readonly struct AreaBrand
    {
        public readonly int area;
        public readonly string name, line;
        public readonly Color ground, groundLight, accent, title, ink, cloth, stamp, juiceSurface, juiceDeep;
        public readonly BrandPattern pattern;
        public readonly int flavour;   // matches the board fluid's flavours (1 orange, 2 berry, 3 apple, 4 grape)

        public AreaBrand(int area, string name, string line, Color ground, Color accent, Color title, Color ink, Color cloth,
                         Color stamp, Color juiceSurface, Color juiceDeep, BrandPattern pattern, int flavour)
        {
            this.area = area;
            this.name = name;
            this.line = line;
            this.ground = ground;
            groundLight = FarmTheme.Light(ground, 0.18f);
            this.accent = accent;
            this.title = title;
            this.ink = ink;
            this.cloth = cloth;
            this.stamp = stamp;
            this.juiceSurface = juiceSurface;
            this.juiceDeep = juiceDeep;
            this.pattern = pattern;
            this.flavour = flavour;
        }

        /// <summary>The SDF pattern type that prints this brand's motif.</summary>
        public SDFPatternType PatternType => pattern switch
        {
            BrandPattern.Gingham => SDFPatternType.Gingham,
            BrandPattern.Dots => SDFPatternType.PolkaDots,
            BrandPattern.Woodtype => SDFPatternType.Stripes,
            _ => SDFPatternType.Rays
        };
    }

    public static class FarmBrands
    {
        static readonly string[] Grades = { "Fancy", "Extra Fancy", "Choice", "Sun-Kissed", "Hand Picked", "Grade A" };
        static AreaBrand[] cache;

        public static AreaBrand For(int area)
        {
            int count = Mathf.Max(1, FarmProgress.AreaCount);
            if (cache == null || cache.Length != count) cache = new AreaBrand[count];
            area = Mathf.Clamp(area, 0, count - 1);
            if (cache[area].name == null) cache[area] = Make(area);
            return cache[area];
        }

        /// <summary>The brand of the area the player is in now.</summary>
        public static AreaBrand Current => For(FarmProgress.CurrentArea);

        static AreaBrand Make(int area)
        {
            var theme = FarmProgress.ThemeOf(area);
            uint h = Hash((uint)area * 2654435761u + 17u);
            float shift = ((h & 0xFF) / 255f - 0.5f) * 0.035f;          // a small hue nudge per area
            float value = (((h >> 8) & 0xFF) / 255f - 0.5f) * 0.08f;
            string name = FarmProgress.AreaName(area);
            string line = $"{name} Brand  ·  {Grades[(h >> 16) % (uint)Grades.Length]}";
            var T = FarmTheme.Active;

            switch (theme)
            {
                case BackdropTheme.Beach:
                    return new AreaBrand(area, name, line,
                        Nudge(FarmTheme.Hex("0E7C7B"), shift, value), FarmTheme.Hex("FF5C8A"), FarmTheme.Hex("FFF3E0"), T.inkDark,
                        FarmTheme.Hex("1FA3A0"), FarmTheme.Hex("0E7C7B"),
                        FarmTheme.Hex("FFB347"), FarmTheme.Hex("D9651A"), BrandPattern.Dots, 1);
                case BackdropTheme.Orchard:
                    return new AreaBrand(area, name, line,
                        Nudge(FarmTheme.Hex("3E5B2A"), shift, value), FarmTheme.Hex("E0B040"), FarmTheme.Hex("F7EBC8"), T.inkDark,
                        FarmTheme.Hex("4D8B3A"), FarmTheme.Hex("3E5B2A"),
                        FarmTheme.Hex("F4C95D"), FarmTheme.Hex("B8781C"), BrandPattern.Woodtype, 3);
                case BackdropTheme.Sunset:
                    return new AreaBrand(area, name, line,
                        Nudge(FarmTheme.Hex("1B2F57"), shift, value), FarmTheme.Hex("F08A24"), FarmTheme.Hex("FBEED3"), T.inkDark,
                        FarmTheme.Hex("3B4F9A"), FarmTheme.Hex("1B2F57"),
                        FarmTheme.Hex("A566D9"), FarmTheme.Hex("4B1F7A"), BrandPattern.Sunburst, 4);
                default:
                    return new AreaBrand(area, name, line,
                        Nudge(FarmTheme.Hex("2F5D8C"), shift, value), FarmTheme.Hex("F5C542"), FarmTheme.Hex("FBEED3"), T.inkDark,
                        FarmTheme.Hex("D8412C"), FarmTheme.Hex("C2362A"),
                        FarmTheme.Hex("F2585A"), FarmTheme.Hex("8E1F14"), BrandPattern.Gingham, 2);
            }
        }

        static Color Nudge(Color c, float hue, float value)
        {
            Color.RGBToHSV(c, out var hh, out var ss, out var vv);
            hh = Mathf.Repeat(hh + hue, 1f);
            vv = Mathf.Clamp01(vv + value);
            return Color.HSVToRGB(hh, ss, vv);
        }

        static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7FEB352Du;
            x ^= x >> 15; x *= 0x846CA68Bu;
            x ^= x >> 16;
            return x;
        }

        /// <summary>Forget cached brands (after the level pack changes).</summary>
        public static void Clear() => cache = null;
    }
}
