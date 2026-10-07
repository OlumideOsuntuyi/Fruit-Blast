using UnityEngine;

namespace LostOasis.SDF
{
    /// <summary>
    /// Cached <see cref="Shader.PropertyToID"/> handles and keyword name constants.
    /// Everything is resolved once in the static constructor so the per-frame /
    /// per-rebuild path never touches a string.
    /// </summary>
    public static class SDFShaderIDs
    {
        public const string ShaderName = "Lost Oasis/SDF UI";

        // ---- global ----
        public static readonly int Opacity     = Shader.PropertyToID("_Opacity");
        public static readonly int AAWidth     = Shader.PropertyToID("_AAWidth");
        public static readonly int ShapeExpand = Shader.PropertyToID("_ShapeExpand");
        public static readonly int MainTex     = Shader.PropertyToID("_MainTex");

        // ---- handmade ----
        public static readonly int WobbleParams = Shader.PropertyToID("_WobbleParams");
        public static readonly int StitchColor  = Shader.PropertyToID("_StitchColor");
        public static readonly int StitchParams = Shader.PropertyToID("_StitchParams");
        public static readonly int PrintOffset  = Shader.PropertyToID("_PrintOffset");
        public static readonly int TexParams    = Shader.PropertyToID("_TexParams");

        // ---- fill ----
        public static readonly int FillColor   = Shader.PropertyToID("_FillColor");
        public static readonly int FillInset   = Shader.PropertyToID("_FillInset");
        public static readonly int FillRound   = Shader.PropertyToID("_FillRound");
        public static readonly int FillChamfer = Shader.PropertyToID("_FillChamfer");
        public static readonly int FillStep    = Shader.PropertyToID("_FillStep");
        public static readonly int FillScoop   = Shader.PropertyToID("_FillScoop");

        // ---- rectangle ----
        public static readonly int CornerRound   = Shader.PropertyToID("_CornerRound");
        public static readonly int CornerChamfer = Shader.PropertyToID("_CornerChamfer");
        public static readonly int CornerStep    = Shader.PropertyToID("_CornerStep");
        public static readonly int CornerScoop   = Shader.PropertyToID("_CornerScoop");
        public static readonly int RectSkew      = Shader.PropertyToID("_RectSkew");
        public static readonly int RectTaper     = Shader.PropertyToID("_RectTaper");

        // ---- star ----
        public static readonly int StarPoints     = Shader.PropertyToID("_StarPoints");
        public static readonly int StarM          = Shader.PropertyToID("_StarM");
        public static readonly int StarRotation   = Shader.PropertyToID("_StarRotation");
        public static readonly int StarTipRound   = Shader.PropertyToID("_StarTipRound");
        public static readonly int StarInnerRound = Shader.PropertyToID("_StarInnerRound");
        public static readonly int StarTwist      = Shader.PropertyToID("_StarTwist");
        public static readonly int StarJitter     = Shader.PropertyToID("_StarJitter");
        public static readonly int StarSeed       = Shader.PropertyToID("_StarSeed");

        // ---- title bar ----
        public static readonly int ArcTop         = Shader.PropertyToID("_ArcTop");
        public static readonly int ArcBottom      = Shader.PropertyToID("_ArcBottom");
        public static readonly int ArcSharpTop    = Shader.PropertyToID("_ArcSharpTop");
        public static readonly int ArcSharpBottom = Shader.PropertyToID("_ArcSharpBottom");
        public static readonly int ArcBias        = Shader.PropertyToID("_ArcBias");
        public static readonly int BodyRound      = Shader.PropertyToID("_BodyRound");
        public static readonly int EdgeWidth      = Shader.PropertyToID("_EdgeWidth");
        public static readonly int EdgeHeight     = Shader.PropertyToID("_EdgeHeight");
        public static readonly int EdgeOffset     = Shader.PropertyToID("_EdgeOffset");
        public static readonly int EdgeArc        = Shader.PropertyToID("_EdgeArc");
        public static readonly int EdgeArcSharp   = Shader.PropertyToID("_EdgeArcSharp");
        public static readonly int EdgeRound      = Shader.PropertyToID("_EdgeRound");
        public static readonly int EdgeSlant      = Shader.PropertyToID("_EdgeSlant");
        public static readonly int FoldSize       = Shader.PropertyToID("_FoldSize");
        public static readonly int PartTint       = Shader.PropertyToID("_PartTint");
        public static readonly int PartDarken     = Shader.PropertyToID("_PartDarken");

        // ---- gradient ----
        public static readonly int GradColorA   = Shader.PropertyToID("_GradColorA");
        public static readonly int GradColorB   = Shader.PropertyToID("_GradColorB");
        public static readonly int GradColorMid = Shader.PropertyToID("_GradColorMid");
        public static readonly int GradMidPoint = Shader.PropertyToID("_GradMidPoint");
        public static readonly int GradMode     = Shader.PropertyToID("_GradMode");
        public static readonly int GradAngle    = Shader.PropertyToID("_GradAngle");
        public static readonly int GradOffset   = Shader.PropertyToID("_GradOffset");
        public static readonly int GradScale    = Shader.PropertyToID("_GradScale");
        public static readonly int GradPower    = Shader.PropertyToID("_GradPower");
        public static readonly int GradDither   = Shader.PropertyToID("_GradDither");

        // ---- outline ----
        public static readonly int OutlineColor    = Shader.PropertyToID("_OutlineColor");
        public static readonly int OutlineColor2   = Shader.PropertyToID("_OutlineColor2");
        public static readonly int OutlineWidth    = Shader.PropertyToID("_OutlineWidth");
        public static readonly int OutlineAlign    = Shader.PropertyToID("_OutlineAlign");
        public static readonly int OutlineSoftness = Shader.PropertyToID("_OutlineSoftness");
        public static readonly int OutlineGradient = Shader.PropertyToID("_OutlineGradient");

        // ---- bevel ----
        public static readonly int BevelWidth          = Shader.PropertyToID("_BevelWidth");
        public static readonly int BevelStrength       = Shader.PropertyToID("_BevelStrength");
        public static readonly int BevelProfile        = Shader.PropertyToID("_BevelProfile");
        public static readonly int BevelInvert         = Shader.PropertyToID("_BevelInvert");
        public static readonly int BevelLightAngle     = Shader.PropertyToID("_BevelLightAngle");
        public static readonly int BevelLightElev      = Shader.PropertyToID("_BevelLightElev");
        public static readonly int BevelHighlightColor = Shader.PropertyToID("_BevelHighlightColor");
        public static readonly int BevelShadowColor    = Shader.PropertyToID("_BevelShadowColor");
        public static readonly int BevelSpecPower      = Shader.PropertyToID("_BevelSpecPower");
        public static readonly int BevelSpecIntensity  = Shader.PropertyToID("_BevelSpecIntensity");
        public static readonly int BevelOpacity        = Shader.PropertyToID("_BevelOpacity");

        // ---- shadow ----
        public static readonly int ShadowColor       = Shader.PropertyToID("_ShadowColor");
        public static readonly int ShadowOffset      = Shader.PropertyToID("_ShadowOffset");
        public static readonly int ShadowBlur        = Shader.PropertyToID("_ShadowBlur");
        public static readonly int ShadowSpread      = Shader.PropertyToID("_ShadowSpread");
        public static readonly int InnerShadowColor  = Shader.PropertyToID("_InnerShadowColor");
        public static readonly int InnerShadowOffset = Shader.PropertyToID("_InnerShadowOffset");
        public static readonly int InnerShadowBlur   = Shader.PropertyToID("_InnerShadowBlur");
        public static readonly int InnerShadowSpread = Shader.PropertyToID("_InnerShadowSpread");

        // ---- highlights ----
        public static readonly int HLAmount    = Shader.PropertyToID("_HLAmount");
        public static readonly int HLSize      = Shader.PropertyToID("_HLSize");
        public static readonly int HLSpread    = Shader.PropertyToID("_HLSpread");
        public static readonly int HLSoftness  = Shader.PropertyToID("_HLSoftness");
        public static readonly int HLIntensity = Shader.PropertyToID("_HLIntensity");
        public static readonly int HLTint      = Shader.PropertyToID("_HLTint");
        public static readonly int HLSeed      = Shader.PropertyToID("_HLSeed");
        public static readonly int HLRotJitter = Shader.PropertyToID("_HLRotJitter");
        public static readonly int HLAspect    = Shader.PropertyToID("_HLAspect");
        public static readonly int HLRect      = Shader.PropertyToID("_HLRect");
        public static readonly int HLRectRot   = Shader.PropertyToID("_HLRectRot");
        public static readonly int HLRectRound = Shader.PropertyToID("_HLRectRound");
        public static readonly int HLAnimSpeed = Shader.PropertyToID("_HLAnimSpeed");
        public static readonly int HLAnimAmp   = Shader.PropertyToID("_HLAnimAmp");

        // ---- pattern ----
        public static readonly int PatColorA   = Shader.PropertyToID("_PatColorA");
        public static readonly int PatColorB   = Shader.PropertyToID("_PatColorB");
        public static readonly int PatScale    = Shader.PropertyToID("_PatScale");
        public static readonly int PatAngle    = Shader.PropertyToID("_PatAngle");
        public static readonly int PatContrast = Shader.PropertyToID("_PatContrast");
        public static readonly int PatSoftness = Shader.PropertyToID("_PatSoftness");
        public static readonly int PatStrength = Shader.PropertyToID("_PatStrength");
        public static readonly int PatBlend    = Shader.PropertyToID("_PatBlend");
        public static readonly int PatScroll   = Shader.PropertyToID("_PatScroll");
        public static readonly int PatWarp     = Shader.PropertyToID("_PatWarp");
        public static readonly int PatOctaves  = Shader.PropertyToID("_PatOctaves");
        public static readonly int PatThickness= Shader.PropertyToID("_PatThickness");
        public static readonly int PatSeed     = Shader.PropertyToID("_PatSeed");

        // ---- animation ----
        public static readonly int AnimIdle0   = Shader.PropertyToID("_AnimIdle0");
        public static readonly int AnimIdle1   = Shader.PropertyToID("_AnimIdle1");
        public static readonly int AnimIdle2   = Shader.PropertyToID("_AnimIdle2");
        public static readonly int AnimActive0 = Shader.PropertyToID("_AnimActive0");
        public static readonly int AnimActive1 = Shader.PropertyToID("_AnimActive1");
        public static readonly int AnimActive2 = Shader.PropertyToID("_AnimActive2");

        // ---- keywords ----
        // A null entry means "no keyword": the cheapest shape (Rectangle) and the
        // cheapest ribbon (Plaque) are the no-keyword state, so they add no variant.
        public static readonly string[] ShapeKeywords =
            { null, "_SHAPE_STAR", "_SHAPE_TITLEBAR" };

        public static readonly string[] RibbonKeywords =
            { null, "_RIB_CLASSIC", "_RIB_FOLDED", "_RIB_PENNANT", "_RIB_CHEVRON", "_RIB_SCROLL" };

        public static readonly string[] PatternKeywords =
        {
            null, "_PATTERN_NOISE", "_PATTERN_STRIPES", "_PATTERN_DOTS", "_PATTERN_CHECKER",
            "_PATTERN_GRID", "_PATTERN_RAYS", "_PATTERN_RINGS", "_PATTERN_SPARKLE", "_PATTERN_GINGHAM"
        };

        public static readonly string[] HighlightKeywords =
            { null, "_HL_OVALS", "_HL_RECT", "_HL_BOTH" };

        public const string KW_CornerRound   = "_CORNER_ROUND_ON";
        public const string KW_CornerChamfer = "_CORNER_CHAMFER_ON";
        public const string KW_CornerStep    = "_CORNER_STEP_ON";
        public const string KW_CornerScoop   = "_CORNER_SCOOP_ON";
        public const string KW_RectSkew      = "_RECT_SKEW_ON";
        public const string KW_StarTwist     = "_STAR_TWIST_ON";
        public const string KW_StarJitter    = "_STAR_JITTER_ON";
        public const string KW_FieldNorm     = "_FIELD_NORMALIZE";
        public const string KW_FillIndep     = "_FILLSHAPE_INDEPENDENT";
        public const string KW_Gradient      = "_GRADIENT_ON";
        public const string KW_GradientTri   = "_GRADIENT_TRICOLOR";
        public const string KW_Outline       = "_OUTLINE_ON";
        public const string KW_Bevel         = "_BEVEL_ON";
        public const string KW_Shadow        = "_SHADOW_ON";
        public const string KW_ShadowExact   = "_SHADOW_EXACT";
        public const string KW_InnerShadow   = "_INNERSHADOW_ON";
        public const string KW_PartTint      = "_PART_TINT_ON";
        public const string KW_PatternWarp   = "_PATTERN_WARP_ON";
        public const string KW_PatternOutline= "_PATTERN_ON_OUTLINE";
        public const string KW_Anim          = "_ANIM_ON";
        public const string KW_Texture       = "_TEXTURE_ON";
        public const string KW_TextureTiled  = "_TEXTURE_TILED";
        public const string KW_Wobble        = "_EDGE_WOBBLE";
        public const string KW_Stitch        = "_STITCH_ON";
        public const string KW_PrintOffset   = "_PRINT_OFFSET";
    }
}
