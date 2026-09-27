// LostOasis.TextEffector — TextEffectorStyle.cs
// Drives the "Lost Oasis/TMP/SDF Effects" shader from the component, so the per-pixel
// features (outline, bevel, cel shading, specular lights, glint) can be animated and
// previewed in edit mode without hand-editing the material.
//
// If the font material does not use the LostOasis shader this whole block quietly does
// nothing, and every vertex-side module keeps working as normal.
using System;
using UnityEngine;
using TMPro;

namespace LostOasis.TextEffector
{
    [Serializable]
    public struct LOShaderLight
    {
        public bool enabled;
        [Tooltip("Direction around the text plane, in degrees. 0 = from the right, 90 = from above.")]
        [Range(-180f, 180f)] public float azimuth;
        [Tooltip("How far the light is tilted towards the viewer. 90 = straight on.")]
        [Range(0f, 90f)] public float elevation;
        [Tooltip("Higher = tighter, sharper highlight.")]
        [Range(1f, 128f)] public float power;
        [Range(0f, 4f)] public float intensity;
        [ColorUsage(true, true)] public Color color;
        [Tooltip("Degrees per second. Animates the azimuth.")]
        public float orbitSpeed;

        public static LOShaderLight Make(float az, float el, float pow, float inten, Color c) => new LOShaderLight
        {
            enabled = true, azimuth = az, elevation = el, power = pow, intensity = inten, color = c, orbitSpeed = 0f
        };

        public Vector4 Params(float time) => new Vector4(azimuth + orbitSpeed * time, elevation, power, enabled ? intensity : 0f);
    }

    [Serializable]
    public class TextEffectorStyle
    {
        // ------------------------------------------------------------------ setup

        [Tooltip("Master switch. When off, the material is left completely alone.")]
        public bool enabled = false;

        [Tooltip("Writes to a per-object material instance (TMP's own fontMaterial). Turn this off to edit the shared font material asset directly, which affects every object using it.")]
        public bool instanceMaterial = true;

        // ------------------------------------------------------------------ face

        [Header("Face")]
        public bool overrideFace = false;
        [ColorUsage(true, true)] public Color faceColor = Color.white;
        [Range(-0.4f, 0.4f)] public float faceDilate = 0f;
        [Range(0f, 0.5f)] public float faceSoftness = 0f;

        [Header("Gradient")]
        public bool gradient = false;
        [ColorUsage(true, true)] public Color gradientTop = Color.white;
        [ColorUsage(true, true)] public Color gradientBottom = new Color(0.55f, 0.6f, 0.85f, 1f);
        [Range(-180f, 180f)] public float gradientAngle = 90f;
        [Range(0.1f, 8f)] public float gradientTiling = 1f;
        public float gradientScrollSpeed = 0f;

        // ------------------------------------------------------------------ outline

        [Header("Outline (per pixel)")]
        public bool outline = false;
        [ColorUsage(true, true)] public Color outlineColor = Color.black;
        [Range(0f, 0.5f)] public float outlineWidth = 0.15f;
        [Range(0f, 0.5f)] public float outlineSoftness = 0f;
        [ColorUsage(true, true)] public Color outlineInnerColor = Color.black;
        [Range(0f, 1f)] public float outlineGradient = 0f;

        [Tooltip("Adds a second ring outside the first, with an optional transparent gap between them.")]
        public bool outlineSecond = false;
        [ColorUsage(true, true)] public Color outlineSecondColor = Color.white;
        [Range(0f, 0.5f)] public float outlineSecondWidth = 0.08f;
        [Range(0f, 0.5f)] public float outlineSecondGap = 0.02f;

        // ------------------------------------------------------------------ bevel

        [Header("Bevel")]
        public bool bevel = false;
        [Range(0f, 1f)] public float bevelAmount = 0.5f;
        [Range(0.001f, 0.5f)] public float bevelWidth = 0.12f;
        [Range(0.05f, 4f)] public float bevelRoundness = 1f;
        [Range(-0.5f, 0.5f)] public float bevelOffset = 0f;
        [Range(0f, 1f)] public float bevelClamp = 1f;

        // ------------------------------------------------------------------ cel

        [Header("Cel Shading (per pixel)")]
        public bool celShading = false;
        [Range(2, 12)] public int celBands = 3;
        [Range(0f, 1f)] public float celSharpness = 0.9f;
        [Range(0f, 1f)] public float celWrap = 0.25f;
        [ColorUsage(true, true)] public Color celLightColor = Color.white;
        [ColorUsage(true, true)] public Color celShadowColor = new Color(0.30f, 0.34f, 0.55f, 1f);
        [Range(0f, 1f)] public float celStrength = 1f;

        // ------------------------------------------------------------------ specular

        [Header("Specular Lights")]
        public bool specular = false;
        [Range(0f, 1f)] public float diffuseContribution = 0.35f;
        public LOShaderLight light0 = LOShaderLight.Make(120f, 45f, 24f, 1f, Color.white);
        public LOShaderLight light1 = LOShaderLight.Make(-40f, 30f, 40f, 0.7f, new Color(0.45f, 0.75f, 1f));
        public LOShaderLight light2 = LOShaderLight.Make(200f, 15f, 12f, 0.35f, new Color(1f, 0.6f, 0.35f));

        [Header("Rim")]
        public bool rim = false;
        [ColorUsage(true, true)] public Color rimColor = new Color(0.6f, 0.85f, 1f, 1f);
        [Range(0.2f, 12f)] public float rimPower = 3f;
        [Range(0f, 4f)] public float rimIntensity = 1f;

        // ------------------------------------------------------------------ glint

        [Header("Glint (per pixel)")]
        public bool glint = false;
        [ColorUsage(true, true)] public Color glintColor = Color.white;
        [Range(-180f, 180f)] public float glintAngle = 70f;
        [Range(0.01f, 1f)] public float glintWidth = 0.12f;
        [Range(0f, 1f)] public float glintSoftness = 0.6f;
        [Range(0f, 6f)] public float glintIntensity = 1.5f;
        public float glintSpeed = 0.5f;
        [Range(0f, 0.95f)] public float glintInterval = 0.5f;
        [Range(0f, 1f)] public float glintOffset = 0f;
        [Range(1, 4)] public int glintCount = 1;
        [Range(0f, 1f)] public float glintFollowsBevel = 0.5f;

        // ------------------------------------------------------------------ underlay

        [Header("Underlay (per pixel shadow)")]
        public bool underlay = false;
        [ColorUsage(true, true)] public Color underlayColor = new Color(0f, 0f, 0f, 0.6f);
        [Tooltip("Offset in atlas texels.")]
        public Vector2 underlayOffset = new Vector2(2f, -2f);
        [Range(-0.4f, 0.4f)] public float underlayDilate = 0f;
        [Range(0f, 0.5f)] public float underlaySoftness = 0.1f;

        // ------------------------------------------------------------------ depth state

        [Header("Depth")]
        [Tooltip("Overrides the material's ZTest. Always is right for screen-space UI; Less Equal is right for world-space text sitting in a 3D scene.")]
        public bool overrideDepthState = false;
        public UnityEngine.Rendering.CompareFunction zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
        public bool zWrite = false;

        // ------------------------------------------------------------------ ids

        static readonly int ID_FaceColor = Shader.PropertyToID("_FaceColor");
        static readonly int ID_FaceDilate = Shader.PropertyToID("_FaceDilate");
        static readonly int ID_FaceSoftness = Shader.PropertyToID("_FaceSoftness");

        static readonly int ID_GradTop = Shader.PropertyToID("_GradTopColor");
        static readonly int ID_GradBottom = Shader.PropertyToID("_GradBottomColor");
        static readonly int ID_GradParams = Shader.PropertyToID("_GradientParams");

        static readonly int ID_OutlineColor = Shader.PropertyToID("_OutlineColor");
        static readonly int ID_OutlineColor2 = Shader.PropertyToID("_OutlineColor2");
        static readonly int ID_OutlineWidth = Shader.PropertyToID("_OutlineWidth");
        static readonly int ID_OutlineSoftness = Shader.PropertyToID("_OutlineSoftness");
        static readonly int ID_OutlineGradient = Shader.PropertyToID("_OutlineGradient");

        static readonly int ID_BevelAmount = Shader.PropertyToID("_BevelAmount");
        static readonly int ID_BevelWidth = Shader.PropertyToID("_BevelWidth");
        static readonly int ID_BevelRoundness = Shader.PropertyToID("_BevelRoundness");
        static readonly int ID_BevelOffset = Shader.PropertyToID("_BevelOffset");
        static readonly int ID_BevelClamp = Shader.PropertyToID("_BevelClamp");

        static readonly int ID_CelBands = Shader.PropertyToID("_CelBands");
        static readonly int ID_CelSharpness = Shader.PropertyToID("_CelSharpness");
        static readonly int ID_CelWrap = Shader.PropertyToID("_CelWrap");
        static readonly int ID_CelLight = Shader.PropertyToID("_CelLightColor");
        static readonly int ID_CelShadow = Shader.PropertyToID("_CelShadowColor");
        static readonly int ID_CelStrength = Shader.PropertyToID("_CelStrength");

        static readonly int ID_L0C = Shader.PropertyToID("_Light0Color");
        static readonly int ID_L0P = Shader.PropertyToID("_Light0Params");
        static readonly int ID_L1C = Shader.PropertyToID("_Light1Color");
        static readonly int ID_L1P = Shader.PropertyToID("_Light1Params");
        static readonly int ID_L2C = Shader.PropertyToID("_Light2Color");
        static readonly int ID_L2P = Shader.PropertyToID("_Light2Params");
        static readonly int ID_DiffuseWrap = Shader.PropertyToID("_DiffuseWrap");

        static readonly int ID_RimColor = Shader.PropertyToID("_RimColor");
        static readonly int ID_RimPower = Shader.PropertyToID("_RimPower");
        static readonly int ID_RimIntensity = Shader.PropertyToID("_RimIntensity");

        static readonly int ID_GlintColor = Shader.PropertyToID("_GlintColor");
        static readonly int ID_GlintParams = Shader.PropertyToID("_GlintParams");
        static readonly int ID_GlintTiming = Shader.PropertyToID("_GlintTiming");
        static readonly int ID_GlintBevelMask = Shader.PropertyToID("_GlintBevelMask");

        static readonly int ID_Outline2Color = Shader.PropertyToID("_Outline2Color");
        static readonly int ID_Outline2Width = Shader.PropertyToID("_Outline2Width");
        static readonly int ID_Outline2Gap = Shader.PropertyToID("_Outline2Gap");

        static readonly int ID_ZTest = Shader.PropertyToID("_ZTestMode");
        static readonly int ID_ZWrite = Shader.PropertyToID("_ZWrite");

        static readonly int ID_UnderlayColor = Shader.PropertyToID("_UnderlayColor");
        static readonly int ID_UnderlayParams = Shader.PropertyToID("_UnderlayParams");

        static readonly int ID_Bounds = Shader.PropertyToID("_LOBounds");
        static readonly int ID_Time = Shader.PropertyToID("_LOTime");

        public const string ShaderName = "Lost Oasis/TMP/SDF Effects";

        // ------------------------------------------------------------------ binding

        Material m_Material;

        public Material BoundMaterial => m_Material;

        public static bool IsLostOasisShader(Material m)
            => m != null && m.shader != null && m.shader.name == ShaderName;

        public void Bind(TMP_Text text)
        {
            m_Material = null;
            if (!enabled || text == null) return;

            Material shared = text.fontSharedMaterial;
            if (!IsLostOasisShader(shared)) return;

            m_Material = instanceMaterial ? text.fontMaterial : shared;
        }

        public void Unbind()
        {
            m_Material = null;
        }

        /// <summary>Pushes every property. Called once per evaluation; all of it is cheap ID-based writes.</summary>
        public void Apply(TextEffectContext ctx)
        {
            if (!enabled) return;
            if (m_Material == null)
            {
                Bind(ctx.text);
                if (m_Material == null) return;
            }

            float t = ctx.time;

            m_Material.SetFloat(ID_Time, t);
            Bounds b = ctx.bounds;
            m_Material.SetVector(ID_Bounds, new Vector4(b.min.x, b.min.y,
                                                        Mathf.Max(1e-4f, b.size.x),
                                                        Mathf.Max(1e-4f, b.size.y)));

            if (overrideFace)
            {
                m_Material.SetColor(ID_FaceColor, faceColor);
                m_Material.SetFloat(ID_FaceDilate, faceDilate);
                m_Material.SetFloat(ID_FaceSoftness, faceSoftness);
            }

            SetKeyword("_GRADIENT_ON", gradient, "_GradientOn");
            if (gradient)
            {
                m_Material.SetColor(ID_GradTop, gradientTop);
                m_Material.SetColor(ID_GradBottom, gradientBottom);
                m_Material.SetVector(ID_GradParams, new Vector4(gradientAngle, gradientTiling, gradientScrollSpeed * t, 0f));
            }

            SetKeyword("_OUTLINE_ON", outline, "_OutlineOn");
            if (outline)
            {
                m_Material.SetColor(ID_OutlineColor, outlineColor);
                m_Material.SetColor(ID_OutlineColor2, outlineInnerColor);
                m_Material.SetFloat(ID_OutlineWidth, outlineWidth);
                m_Material.SetFloat(ID_OutlineSoftness, outlineSoftness);
                m_Material.SetFloat(ID_OutlineGradient, outlineGradient);
            }

            SetKeyword("_OUTLINE2_ON", outline && outlineSecond, "_Outline2On");
            if (outline && outlineSecond)
            {
                m_Material.SetColor(ID_Outline2Color, outlineSecondColor);
                m_Material.SetFloat(ID_Outline2Width, outlineSecondWidth);
                m_Material.SetFloat(ID_Outline2Gap, outlineSecondGap);
            }

            if (overrideDepthState)
            {
                if (m_Material.HasProperty(ID_ZTest)) m_Material.SetFloat(ID_ZTest, (float)(int)zTest);
                if (m_Material.HasProperty(ID_ZWrite)) m_Material.SetFloat(ID_ZWrite, zWrite ? 1f : 0f);
            }

            SetKeyword("_BEVEL_ON", bevel, "_BevelOn");
            if (bevel)
            {
                m_Material.SetFloat(ID_BevelAmount, bevelAmount);
                m_Material.SetFloat(ID_BevelWidth, bevelWidth);
                m_Material.SetFloat(ID_BevelRoundness, bevelRoundness);
                m_Material.SetFloat(ID_BevelOffset, bevelOffset);
                m_Material.SetFloat(ID_BevelClamp, bevelClamp);
            }

            SetKeyword("_CEL_ON", celShading, "_CelOn");
            if (celShading)
            {
                m_Material.SetFloat(ID_CelBands, celBands);
                m_Material.SetFloat(ID_CelSharpness, celSharpness);
                m_Material.SetFloat(ID_CelWrap, celWrap);
                m_Material.SetColor(ID_CelLight, celLightColor);
                m_Material.SetColor(ID_CelShadow, celShadowColor);
                m_Material.SetFloat(ID_CelStrength, celStrength);
            }

            SetKeyword("_SPECULAR_ON", specular, "_SpecularOn");
            // Light 0 also drives the cel shading direction, so it is always written.
            m_Material.SetColor(ID_L0C, light0.color);
            m_Material.SetVector(ID_L0P, light0.Params(t));
            if (specular)
            {
                m_Material.SetColor(ID_L1C, light1.color);
                m_Material.SetVector(ID_L1P, light1.Params(t));
                m_Material.SetColor(ID_L2C, light2.color);
                m_Material.SetVector(ID_L2P, light2.Params(t));
                m_Material.SetFloat(ID_DiffuseWrap, diffuseContribution);
            }

            SetKeyword("_RIM_ON", rim, "_RimOn");
            if (rim)
            {
                m_Material.SetColor(ID_RimColor, rimColor);
                m_Material.SetFloat(ID_RimPower, rimPower);
                m_Material.SetFloat(ID_RimIntensity, rimIntensity);
            }

            SetKeyword("_GLINT_ON", glint, "_GlintOn");
            if (glint)
            {
                m_Material.SetColor(ID_GlintColor, glintColor);
                m_Material.SetVector(ID_GlintParams, new Vector4(glintAngle, glintWidth, glintSoftness, glintIntensity));
                m_Material.SetVector(ID_GlintTiming, new Vector4(glintSpeed, glintInterval, glintOffset, glintCount));
                m_Material.SetFloat(ID_GlintBevelMask, glintFollowsBevel);
            }

            SetKeyword("_UNDERLAY_ON", underlay, "_UnderlayOn");
            if (underlay)
            {
                m_Material.SetColor(ID_UnderlayColor, underlayColor);
                m_Material.SetVector(ID_UnderlayParams,
                    new Vector4(underlayOffset.x, underlayOffset.y, underlayDilate, underlaySoftness));
            }
        }

        // Writes the keyword AND the paired float property, so the material inspector's
        // checkboxes stay in sync with whatever the component is doing.
        void SetKeyword(string keyword, bool on, string toggleProperty = null)
        {
            if (m_Material == null) return;
            if (on) m_Material.EnableKeyword(keyword);
            else m_Material.DisableKeyword(keyword);

            if (!string.IsNullOrEmpty(toggleProperty) && m_Material.HasProperty(toggleProperty))
                m_Material.SetFloat(toggleProperty, on ? 1f : 0f);
        }
    }
}
