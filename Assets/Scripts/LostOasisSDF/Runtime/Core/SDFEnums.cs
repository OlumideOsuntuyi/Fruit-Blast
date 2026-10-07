namespace LostOasis.SDF
{
    /// <summary>Which distance field the uber shader evaluates.</summary>
    public enum SDFShapeType { Rectangle = 0, Star = 1, TitleBar = 2 }

    /// <summary>Silhouette family for <see cref="SDFTitleBar"/>.</summary>
    public enum SDFRibbonPattern
    {
        /// <summary>Plain arched plaque - the red "LEVEL UP!" bar look.</summary>
        Plaque = 0,
        /// <summary>Body plus swallow-tail ends.</summary>
        ClassicRibbon = 1,
        /// <summary>Body with tails tucked behind and a shaded fold.</summary>
        FoldedBanner = 2,
        /// <summary>Body tapering to a point.</summary>
        Pennant = 3,
        /// <summary>Arrow bar; tiles seamlessly with itself.</summary>
        Chevron = 4,
        /// <summary>Body with rolled circular ends.</summary>
        Scroll = 5
    }

    /// <summary>Per-corner treatment for <see cref="SDFRectangle"/>.</summary>
    public enum SDFCornerType
    {
        Sharp = 0,
        /// <summary>Convex circular fillet.</summary>
        Round = 1,
        /// <summary>Straight 45 degree cut (slanted edge).</summary>
        Chamfer = 2,
        /// <summary>Rounded chamfer - a slanted edge with softened ends.</summary>
        RoundedChamfer = 3,
        /// <summary>Concave square bite; gives an L-shaped step.</summary>
        Step = 4,
        /// <summary>Concave circular bite.</summary>
        Scoop = 5
    }

    public enum SDFGradientMode
    {
        None = 0, Linear = 1, Radial = 2,
        /// <summary>Follows the distance field contour - "moulded" look.</summary>
        AlongShape = 3,
        Angular = 4, Diamond = 5
    }

    public enum SDFOutlineAlign { Inner = 0, Center = 1, Outer = 2 }

    public enum SDFBevelProfile { Round = 0, Linear = 1, Chisel = 2, Pillow = 3 }

    public enum SDFShadowQuality
    {
        /// <summary>First-order field expansion. Zero extra shape evaluations.</summary>
        Approximate = 0,
        /// <summary>Second shape evaluation at the offset position.</summary>
        Exact = 1
    }

    public enum SDFHighlightMode { Off = 0, Ovals = 1, Rectangle = 2, Both = 3 }

    public enum SDFPatternType
    {
        None = 0, Noise = 1, Stripes = 2, PolkaDots = 3, Checker = 4,
        Grid = 5, Rays = 6, Rings = 7, Sparkle = 8,
        /// <summary>Three-tone woven check in pixel space; scale.x is one check in pixels.</summary>
        Gingham = 9
    }

    public enum SDFPatternBlend { Mix = 0, Multiply = 1, Add = 2, Overlay = 3, Screen = 4 }

    /// <summary>How the inner fill shape is derived from the outer silhouette.</summary>
    public enum SDFFillShapeMode
    {
        /// <summary>dFill = d + inset. One add. Corner radii shrink naturally.</summary>
        FollowOuter = 0,
        /// <summary>A second shape evaluation with its own corner set. ~2x shape cost.</summary>
        Independent = 1
    }
}
