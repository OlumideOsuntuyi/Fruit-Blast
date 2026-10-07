using UnityEditor;
using UnityEditor.UI;
using UnityEngine;

namespace LostOasis.SDF.Editor
{
    /// <summary>
    /// Shared inspector for every SDF widget: fill, gradation, outline, bevel,
    /// shadow, specular highlights, procedural pattern and animation, plus a
    /// live read-out of what the current settings actually cost on the GPU.
    /// Shape-specific controls come from the derived editors.
    /// </summary>
    public abstract class SDFGraphicEditor : GraphicEditor
    {
        SerializedProperty m_Sprite, m_Opacity, m_AA, m_Expand, m_ShapeRaycast;
        SerializedProperty m_Fill, m_Gradient, m_Outline, m_Bevel, m_Shadow, m_Highlights, m_Pattern, m_Animation;

        protected override void OnEnable()
        {
            base.OnEnable();

            // Base fields carry an m_Sdf prefix so no derived shape can ever
            // collide with them in Unity's flattened serialization namespace.
            m_Sprite       = serializedObject.FindProperty("m_SdfSprite");
            m_Opacity      = serializedObject.FindProperty("m_SdfOpacity");
            m_AA           = serializedObject.FindProperty("m_SdfAntiAliasWidth");
            m_Expand       = serializedObject.FindProperty("m_SdfExpand");
            m_ShapeRaycast = serializedObject.FindProperty("m_SdfShapeRaycast");

            m_Fill       = serializedObject.FindProperty("m_SdfFill");
            m_Gradient   = serializedObject.FindProperty("m_SdfGradient");
            m_Outline    = serializedObject.FindProperty("m_SdfOutline");
            m_Bevel      = serializedObject.FindProperty("m_SdfBevel");
            m_Shadow     = serializedObject.FindProperty("m_SdfShadow");
            m_Highlights = serializedObject.FindProperty("m_SdfHighlights");
            m_Pattern    = serializedObject.FindProperty("m_SdfPattern");
            m_Animation  = serializedObject.FindProperty("m_SdfAnimation");
        }

        /// <summary>Derived editors draw their shape controls here.</summary>
        protected abstract void DrawShapeSection();

        /// <summary>Optional preset buttons drawn at the very top.</summary>
        protected virtual void DrawPresets() { }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawDiagnostics();
            DrawPresets();

            // ---- shape -----------------------------------------------------
            if (SDFEditorUtil.Group(serializedObject, "shape", "Shape"))
                SDFEditorUtil.Indented(DrawShapeSection);

            // ---- fill ------------------------------------------------------
            if (SDFEditorUtil.Group(serializedObject, "fill", "Fill"))
                SDFEditorUtil.Indented(DrawFill);

            // ---- gradation -------------------------------------------------
            if (SDFEditorUtil.Group(serializedObject, "grad", "Gradation"))
                SDFEditorUtil.Indented(DrawGradient);

            // ---- outline ---------------------------------------------------
            var outlineOn = m_Outline.FindPropertyRelative("enabled");
            if (SDFEditorUtil.Group(serializedObject, "outline", "Outline", outlineOn))
                SDFEditorUtil.Indented(DrawOutline);

            // ---- bevel -----------------------------------------------------
            var bevelOn = m_Bevel.FindPropertyRelative("enabled");
            if (SDFEditorUtil.Group(serializedObject, "bevel", "Bevel", bevelOn))
                SDFEditorUtil.Indented(DrawBevel);

            // ---- shadow ----------------------------------------------------
            if (SDFEditorUtil.Group(serializedObject, "shadow", "Shadow"))
                SDFEditorUtil.Indented(DrawShadow);

            // ---- highlights ------------------------------------------------
            if (SDFEditorUtil.Group(serializedObject, "hl", "Specular Highlights"))
                SDFEditorUtil.Indented(DrawHighlights);

            // ---- pattern ---------------------------------------------------
            if (SDFEditorUtil.Group(serializedObject, "pat", "Procedural Pattern"))
                SDFEditorUtil.Indented(DrawPattern);

            // ---- animation -------------------------------------------------
            var animOn = m_Animation.FindPropertyRelative("enabled");
            if (SDFEditorUtil.Group(serializedObject, "anim", "Animation", animOn))
                SDFEditorUtil.Indented(DrawAnimation);

            // ---- rendering / raycast ---------------------------------------
            if (SDFEditorUtil.Group(serializedObject, "render", "Rendering"))
            {
                SDFEditorUtil.Indented(() =>
                {
                    EditorGUILayout.PropertyField(m_Color, new GUIContent("Tint"));
                    EditorGUILayout.PropertyField(m_Opacity);
                    EditorGUILayout.PropertyField(m_AA, new GUIContent("Antialias Width"));
                    EditorGUILayout.PropertyField(m_Expand, new GUIContent("Expand / Contract"));
                    EditorGUILayout.PropertyField(m_Sprite, new GUIContent("Fill Texture"));
                    EditorGUILayout.Space(2f);
                    EditorGUILayout.PropertyField(m_RaycastTarget);
                    EditorGUILayout.PropertyField(m_ShapeRaycast, new GUIContent("Shape-Accurate Raycast"));
                    if (m_RaycastPadding != null) EditorGUILayout.PropertyField(m_RaycastPadding);
                    if (m_Maskable != null) EditorGUILayout.PropertyField(m_Maskable);
                });
            }

            DrawCostReadout();

            serializedObject.ApplyModifiedProperties();
        }

        // -------------------------------------------------------------------
        void DrawFill()
        {
            SDFEditorUtil.Prop(m_Fill, "color", "Color");
            SDFEditorUtil.Prop(m_Fill, "inset", "Inset");
            SDFEditorUtil.Prop(m_Fill, "useTexture", "Multiply By Texture");

            SDFEditorUtil.Prop(m_Fill, "shapeMode", "Rounded Edges");

            var mode = (SDFFillShapeMode)m_Fill.FindPropertyRelative("shapeMode").enumValueIndex;
            if (mode == SDFFillShapeMode.Independent)
            {
                EditorGUILayout.HelpBox(
                    "Independent re-evaluates the shape a second time with its own corner set. " +
                    "The fill can be round while the silhouette is chamfered, but the shape cost doubles. " +
                    "If you only want the fill pulled in, leave this on FollowOuter and use Inset.",
                    MessageType.Info);

                SDFEditorUtil.Indented(() =>
                {
                    SDFEditorUtil.Prop(m_Fill, "round",   "Round (TR,TL,BL,BR)");
                    SDFEditorUtil.Prop(m_Fill, "chamfer", "Chamfer (TR,TL,BL,BR)");
                    SDFEditorUtil.Prop(m_Fill, "stepCut", "Step (TR,TL,BL,BR)");
                    SDFEditorUtil.Prop(m_Fill, "scoop",   "Scoop (TR,TL,BL,BR)");
                });
            }
        }

        void DrawGradient()
        {
            SDFEditorUtil.Prop(m_Gradient, "mode", "Mode");
            var mode = (SDFGradientMode)m_Gradient.FindPropertyRelative("mode").enumValueIndex;
            if (mode == SDFGradientMode.None)
            {
                EditorGUILayout.LabelField("Off - the Fill colour is used flat.", EditorStyles.miniLabel);
                return;
            }

            SDFEditorUtil.Prop(m_Gradient, "colorA", "Color A");
            SDFEditorUtil.Prop(m_Gradient, "colorB", "Color B");
            SDFEditorUtil.Prop(m_Gradient, "useMidColor", "Three Stops");
            if (m_Gradient.FindPropertyRelative("useMidColor").boolValue)
            {
                SDFEditorUtil.Indented(() =>
                {
                    SDFEditorUtil.Prop(m_Gradient, "colorMid", "Color Mid");
                    SDFEditorUtil.Prop(m_Gradient, "midPoint", "Mid Point");
                });
            }

            if (mode == SDFGradientMode.Linear || mode == SDFGradientMode.Angular)
                SDFEditorUtil.Prop(m_Gradient, "angle", "Angle");

            SDFEditorUtil.Prop(m_Gradient, "offset", "Offset");
            SDFEditorUtil.Prop(m_Gradient, "scale", "Scale");
            SDFEditorUtil.Prop(m_Gradient, "power", "Power");
            SDFEditorUtil.Prop(m_Gradient, "dither", "Dither");

            if (mode == SDFGradientMode.AlongShape)
                EditorGUILayout.LabelField("Follows the distance field contour - reads as moulded plastic.",
                    EditorStyles.miniLabel);
        }

        void DrawOutline()
        {
            using (new EditorGUI.DisabledScope(!m_Outline.FindPropertyRelative("enabled").boolValue))
            {
                SDFEditorUtil.Prop(m_Outline, "color", "Color");
                SDFEditorUtil.Prop(m_Outline, "width", "Width");
                SDFEditorUtil.Prop(m_Outline, "align", "Align");
                SDFEditorUtil.Prop(m_Outline, "softness", "Softness");
                SDFEditorUtil.Prop(m_Outline, "gradient", "Two-Tone");
                if (m_Outline.FindPropertyRelative("gradient").boolValue)
                    SDFEditorUtil.Indented(() => SDFEditorUtil.Prop(m_Outline, "color2", "Color 2"));
                SDFEditorUtil.Prop(m_Outline, "patternOnOutline", "Apply Pattern");
            }
        }

        void DrawBevel()
        {
            using (new EditorGUI.DisabledScope(!m_Bevel.FindPropertyRelative("enabled").boolValue))
            {
                SDFEditorUtil.Prop(m_Bevel, "width", "Width");
                SDFEditorUtil.Prop(m_Bevel, "profile", "Profile");
                SDFEditorUtil.Prop(m_Bevel, "strength", "Strength");
                SDFEditorUtil.Prop(m_Bevel, "invert", "Invert (deboss)");
                SDFEditorUtil.Prop(m_Bevel, "lightAngle", "Light Angle");
                SDFEditorUtil.Prop(m_Bevel, "lightElevation", "Light Elevation");
                SDFEditorUtil.Prop(m_Bevel, "highlightColor", "Highlight");
                SDFEditorUtil.Prop(m_Bevel, "shadowColor", "Shadow");
                SDFEditorUtil.Prop(m_Bevel, "specularIntensity", "Specular");
                if (m_Bevel.FindPropertyRelative("specularIntensity").floatValue > 0f)
                    SDFEditorUtil.Indented(() => SDFEditorUtil.Prop(m_Bevel, "specularPower", "Specular Power"));
                SDFEditorUtil.Prop(m_Bevel, "opacity", "Opacity");
            }
        }

        void DrawShadow()
        {
            SDFEditorUtil.Prop(m_Shadow, "drop", "Drop Shadow");
            if (m_Shadow.FindPropertyRelative("drop").boolValue)
            {
                SDFEditorUtil.Indented(() =>
                {
                    SDFEditorUtil.Prop(m_Shadow, "color", "Color");
                    SDFEditorUtil.Prop(m_Shadow, "offset", "Offset");
                    SDFEditorUtil.Prop(m_Shadow, "blur", "Blur");
                    SDFEditorUtil.Prop(m_Shadow, "spread", "Spread");
                    SDFEditorUtil.Prop(m_Shadow, "quality", "Quality");

                    var q = (SDFShadowQuality)m_Shadow.FindPropertyRelative("quality").enumValueIndex;
                    if (q == SDFShadowQuality.Exact)
                        EditorGUILayout.HelpBox(
                            "Exact evaluates the shape a second time. Use it only when the offset is large " +
                            "relative to the shape's detail (spiky stars, thin ribbon tails).",
                            MessageType.Warning);
                });
            }

            EditorGUILayout.Space(2f);
            SDFEditorUtil.Prop(m_Shadow, "inner", "Inner Shadow");
            if (m_Shadow.FindPropertyRelative("inner").boolValue)
            {
                SDFEditorUtil.Indented(() =>
                {
                    SDFEditorUtil.Prop(m_Shadow, "innerColor", "Color");
                    SDFEditorUtil.Prop(m_Shadow, "innerOffset", "Offset");
                    SDFEditorUtil.Prop(m_Shadow, "innerBlur", "Blur");
                    SDFEditorUtil.Prop(m_Shadow, "innerSpread", "Spread");
                });
            }
        }

        void DrawHighlights()
        {
            SDFEditorUtil.Prop(m_Highlights, "mode", "Mode");
            var mode = (SDFHighlightMode)m_Highlights.FindPropertyRelative("mode").enumValueIndex;
            if (mode == SDFHighlightMode.Off) return;

            SDFEditorUtil.Prop(m_Highlights, "tint", "Tint");
            SDFEditorUtil.Prop(m_Highlights, "intensity", "Intensity");
            SDFEditorUtil.Prop(m_Highlights, "softness", "Softness");

            if (mode == SDFHighlightMode.Ovals || mode == SDFHighlightMode.Both)
            {
                EditorGUILayout.LabelField("Ovals", EditorStyles.boldLabel);
                SDFEditorUtil.Indented(() =>
                {
                    SDFEditorUtil.Prop(m_Highlights, "amount", "Amount");
                    SDFEditorUtil.Prop(m_Highlights, "size", "Size");
                    SDFEditorUtil.Prop(m_Highlights, "spread", "Spread");
                    SDFEditorUtil.Prop(m_Highlights, "aspect", "Aspect");
                    SDFEditorUtil.Prop(m_Highlights, "rotationJitter", "Rotation Jitter");

                    var seed = m_Highlights.FindPropertyRelative("seed");
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PropertyField(seed, new GUIContent("Seed"));
                        if (GUILayout.Button("Reroll", GUILayout.Width(58f)))
                            seed.intValue = Random.Range(0, 9999);
                    }
                });
            }

            if (mode == SDFHighlightMode.Rectangle || mode == SDFHighlightMode.Both)
            {
                EditorGUILayout.LabelField("Rectangle", EditorStyles.boldLabel);
                SDFEditorUtil.Indented(() =>
                {
                    SDFEditorUtil.Prop(m_Highlights, "rect", "Centre XY / Half WH");
                    SDFEditorUtil.Prop(m_Highlights, "rectRotation", "Rotation");
                    SDFEditorUtil.Prop(m_Highlights, "rectRound", "Round");
                });
            }

            EditorGUILayout.LabelField("Motion", EditorStyles.boldLabel);
            SDFEditorUtil.Indented(() =>
            {
                SDFEditorUtil.Prop(m_Highlights, "animSpeed", "Speed");
                SDFEditorUtil.Prop(m_Highlights, "animAmount", "Amount");
                EditorGUILayout.LabelField("Runs off the shader clock - no CPU cost.", EditorStyles.miniLabel);
            });
        }

        void DrawPattern()
        {
            SDFEditorUtil.Prop(m_Pattern, "type", "Type");
            var type = (SDFPatternType)m_Pattern.FindPropertyRelative("type").enumValueIndex;
            if (type == SDFPatternType.None) return;

            SDFEditorUtil.Prop(m_Pattern, "colorA", "Color A");
            SDFEditorUtil.Prop(m_Pattern, "colorB", "Color B");
            SDFEditorUtil.Prop(m_Pattern, "blend", "Blend");
            SDFEditorUtil.Prop(m_Pattern, "strength", "Strength");
            SDFEditorUtil.Prop(m_Pattern, "scale", "Scale");
            SDFEditorUtil.Prop(m_Pattern, "angle", "Angle");
            SDFEditorUtil.Prop(m_Pattern, "contrast", "Contrast");
            SDFEditorUtil.Prop(m_Pattern, "softness", "Softness");

            if (type == SDFPatternType.Stripes || type == SDFPatternType.PolkaDots ||
                type == SDFPatternType.Grid || type == SDFPatternType.Rings ||
                type == SDFPatternType.Sparkle)
                SDFEditorUtil.Prop(m_Pattern, "thickness", "Thickness");

            if (type == SDFPatternType.Noise)
                SDFEditorUtil.Prop(m_Pattern, "octaves", "Octaves");

            SDFEditorUtil.Prop(m_Pattern, "scroll", "Scroll");
            SDFEditorUtil.Prop(m_Pattern, "warp", "Warp");
            if (type == SDFPatternType.Noise || type == SDFPatternType.Sparkle)
                SDFEditorUtil.Prop(m_Pattern, "seed", "Seed");
        }

        void DrawAnimation()
        {
            var enabled = m_Animation.FindPropertyRelative("enabled");
            using (new EditorGUI.DisabledScope(!enabled.boolValue))
            {
                SDFAnimationQuickSetup.Draw(m_Animation, (target as SDFGraphic));

                EditorGUILayout.Space(2f);
                SDFEditorUtil.Prop(m_Animation, "blendDuration", "Idle <-> Active Blend");
                SDFEditorUtil.Prop(m_Animation, "randomizePhase", "Randomise Phase");

                EditorGUILayout.LabelField(
                    "Idle animation is evaluated from the shader clock: zero CPU, no canvas rebuilds. " +
                    "Only the idle/active blend touches the mesh, and only while it is changing.",
                    EditorStyles.wordWrappedMiniLabel);
            }
        }

        // -------------------------------------------------------------------
        /// <summary>
        /// Catches the two setup mistakes that make an SDF graphic render as
        /// nothing at all, and offers a one-click fix for each.
        /// </summary>
        void DrawDiagnostics()
        {
            var g = target as SDFGraphic;
            if (g == null) return;

            if (g.GetComponent<CanvasRenderer>() == null)
            {
                EditorGUILayout.HelpBox(
                    "No CanvasRenderer on this GameObject. uGUI cannot draw anything without one.",
                    MessageType.Error);
                if (GUILayout.Button("Add CanvasRenderer"))
                {
                    foreach (var t in targets)
                    {
                        var go = (t as Component)?.gameObject;
                        if (go != null && go.GetComponent<CanvasRenderer>() == null)
                            Undo.AddComponent<CanvasRenderer>(go);
                    }
                    return;
                }
            }

            if (!g.HasRequiredChannels)
            {
                EditorGUILayout.HelpBox(
                    "The Canvas is not supplying TexCoord1 / TexCoord2. The shader gets a zero " +
                    "size and draws nothing. Normally this is set automatically - if you see it, " +
                    "something reset the Canvas after the widget was enabled.",
                    MessageType.Error);
                if (GUILayout.Button("Fix Canvas Shader Channels"))
                {
                    foreach (var t in targets)
                    {
                        var sg = t as SDFGraphic;
                        if (sg == null) continue;
                        var c = sg.canvas;
                        if (c != null) Undo.RecordObject(c, "Set Canvas Shader Channels");
                        sg.EnsureCanvasChannels();
                        sg.SetAllDirty();
                    }
                    return;
                }
            }

            if (SDFMaterialCache.Shader == null)
            {
                EditorGUILayout.HelpBox(
                    "Shader \"" + SDFShaderIDs.ShaderName + "\" not found. The widget is falling " +
                    "back to UI/Default and will render as a plain white quad.",
                    MessageType.Error);
            }
        }

        void DrawCostReadout()
        {
            var g = target as SDFGraphic;
            if (g == null) return;

            int shapeEvals = 1;
            var fillMode = (SDFFillShapeMode)m_Fill.FindPropertyRelative("shapeMode").enumValueIndex;
            if (fillMode == SDFFillShapeMode.Independent) shapeEvals++;

            bool dropShadow = m_Shadow.FindPropertyRelative("drop").boolValue;
            var shadowQ = (SDFShadowQuality)m_Shadow.FindPropertyRelative("quality").enumValueIndex;
            if (dropShadow && shadowQ == SDFShadowQuality.Exact) shapeEvals++;

            bool bevel = m_Bevel.FindPropertyRelative("enabled").boolValue;
            bool inner = m_Shadow.FindPropertyRelative("inner").boolValue;
            bool needsGrad = bevel || dropShadow || inner;

            var hlMode = (SDFHighlightMode)m_Highlights.FindPropertyRelative("mode").enumValueIndex;
            int ovals = 0;
            if (hlMode == SDFHighlightMode.Ovals || hlMode == SDFHighlightMode.Both)
                ovals = Mathf.CeilToInt(m_Highlights.FindPropertyRelative("amount").floatValue);

            var patType = (SDFPatternType)m_Pattern.FindPropertyRelative("type").enumValueIndex;

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Cost", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Shape evaluations", shapeEvals.ToString());
                EditorGUILayout.LabelField("Gradient reconstruction", needsGrad ? "yes (~10 ALU)" : "no");
                EditorGUILayout.LabelField("Highlight primitives",
                    (hlMode == SDFHighlightMode.Off ? "0" :
                     (ovals + ((hlMode == SDFHighlightMode.Rectangle || hlMode == SDFHighlightMode.Both) ? 1 : 0)).ToString()));
                EditorGUILayout.LabelField("Pattern", patType == SDFPatternType.None ? "none" : patType.ToString());
                EditorGUILayout.LabelField("Live SDF materials", SDFMaterialCache.Count.ToString());

                if (shapeEvals >= 3)
                    EditorGUILayout.HelpBox(
                        "Three shape evaluations per pixel. On a full-screen panel this is the one thing here " +
                        "that will actually show up in a mobile frame capture. Consider Approximate shadow " +
                        "or FollowOuter fill.", MessageType.Warning);
            }
        }
    }
}
