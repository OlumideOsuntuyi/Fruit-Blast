using System.Collections.Generic;

using LostOasis.TextEffector;

using TMPro;

using UnityEngine;

namespace FruitBlast.FX
{
    /// <summary>
    /// World-space text for the board: big combo words (LostOasis TextEffector: staggered
    /// pop-in, wave, juicy gradient, glint, plus an outline + extrude layer pass) and small
    /// score popups (plain TMP with an SDF outline, animated by hand — no per-popup effector,
    /// so a flurry of them stays cheap).
    /// Everything is pooled and created once.
    /// </summary>
    sealed class FXText
    {
        static readonly int ID_OutlineColor = Shader.PropertyToID("_OutlineColor");
        static readonly int ID_OutlineWidth = Shader.PropertyToID("_OutlineWidth");
        static readonly int ID_FaceDilate = Shader.PropertyToID("_FaceDilate");
        static readonly int ID_UnderlayColor = Shader.PropertyToID("_UnderlayColor");
        static readonly int ID_UnderlayOffsetY = Shader.PropertyToID("_UnderlayOffsetY");
        static readonly int ID_UnderlaySoftness = Shader.PropertyToID("_UnderlaySoftness");

        const int ScorePoolSize = 10;
        const float ComboHold = 0.95f;
        const float ComboIn = 0.42f;
        const float ComboOut = 0.32f;

        readonly Transform root;
        readonly TMP_FontAsset font;
        readonly Material scoreMaterial;
        readonly Material comboMaterial;
        readonly int sortingOrder;

        // combo word
        TextMeshPro comboText;
        TextEffector comboFx;
        AnimateInEffect comboIn;
        GradientTint comboGradient;
        float comboTime = -1f;
        // Fruit Stand "liquid text": the word fills with its juice colour, which sloshes as it tilts
        Gradient liquidGradient, sourceGradient;
        readonly GradientColorKey[] liquidKeys = new GradientColorKey[5];
        readonly GradientAlphaKey[] liquidAlpha = { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
        Vector3 comboAnchor;
        float comboScale = 1f;

        // score popups
        struct Score
        {
            public TextMeshPro text;
            public float age;
            public Vector3 start;
            public float cell;
            public bool live;
        }
        readonly Score[] scores = new Score[ScorePoolSize];
        int nextScore;

        public bool Ready => font != null;

        public FXText(Transform root, TMP_FontAsset font, Shader fallback, int sortingOrder)
        {
            this.root = root;
            this.font = font;
            this.sortingOrder = sortingOrder;
            if (font == null) return;

            scoreMaterial = MakeMaterial(font, fallback, "FruitFX Score");
            scoreMaterial.EnableKeyword("OUTLINE_ON");
            scoreMaterial.SetColor(ID_OutlineColor, Color.white);
            scoreMaterial.SetFloat(ID_OutlineWidth, 0.28f);
            scoreMaterial.SetFloat(ID_FaceDilate, 0.28f);
            scoreMaterial.EnableKeyword("UNDERLAY_ON");
            scoreMaterial.SetColor(ID_UnderlayColor, new Color(0.18f, 0.03f, 0.22f, 0.55f));
            scoreMaterial.SetFloat(ID_UnderlayOffsetY, -0.7f);
            scoreMaterial.SetFloat(ID_UnderlaySoftness, 0.25f);

            comboMaterial = MakeMaterial(font, fallback, "FruitFX Combo");
            comboMaterial.SetFloat(ID_FaceDilate, 0.12f);
        }

        static Material MakeMaterial(TMP_FontAsset font, Shader fallback, string name)
        {
            var m = new Material(font.material) { name = name, hideFlags = HideFlags.DontSave };
            var sh = m.shader;
            if ((sh == null || !sh.isSupported || sh.name.StartsWith("Hidden/")) && fallback != null)
                m.shader = fallback;
            return m;
        }

        TextMeshPro NewText(string name, Material mat, float fontSize)
        {
            var go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(root, false);
            var t = go.AddComponent<TextMeshPro>();
            t.font = font;
            t.fontSharedMaterial = mat;
            t.fontSize = fontSize;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.rectTransform.sizeDelta = new Vector2(20f, 4f);
            var r = t.GetComponent<MeshRenderer>();
            r.sortingOrder = sortingOrder;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            return t;
        }

        // ─────────────────────────────────────────────────────────── combo words

        void EnsureCombo()
        {
            if (comboText != null) return;
            comboText = NewText("FruitFX Combo", comboMaterial, 11f);
            comboText.fontStyle = FontStyles.Normal;
            comboText.characterSpacing = 4f;
            comboText.color = Color.white;

            comboFx = comboText.gameObject.AddComponent<TextEffector>();
            comboFx.UpdateMode = LOUpdateMode.LateUpdate;

            comboIn = comboFx.AddModule<AnimateInEffect>();
            comboIn.autoPlaySpeed = 0f;          // driven by hand so the exit can reverse it
            comboIn.progress = 0f;
            comboIn.stagger = 0.45f;
            comboIn.easing = LOEase.BackOut;
            comboIn.offset = new Vector2(0f, -0.9f);
            comboIn.scale = 0.1f;
            comboIn.rotation = -24f;
            comboIn.randomRotation = 14f;
            comboIn.startAlpha = 0f;
            comboIn.overshoot = 0.9f;

            var wave = comboFx.AddModule<WaveEffect>();
            wave.amplitude = new Vector2(0f, 0.11f);
            var tm = LOTimeSettings.Default;
            tm.speed = 1.3f;
            tm.perCharacterOffset = 0.35f;
            wave.timing = tm;

            comboGradient = comboFx.AddModule<GradientTint>();
            comboGradient.angle = 90f;
            comboGradient.blend = LOColorBlend.Replace;

            var glint = comboFx.AddModule<GlintEffect>();
            glint.angle = 65f;
            glint.width = 0.18f;
            glint.speed = 0.9f;
            glint.interval = 0.25f;
            glint.intensity = 1.25f;

            var L = comboFx.Layers;
            L.enabled = true;
            L.unit = LOSizeUnit.Em;
            L.outline.enabled = true;
            L.outline.mode = LOOutlineMode.Ring;
            L.outline.thickness = 0.085f;
            L.outline.quality = 12;
            L.outline.color = new Color(0.30f, 0.05f, 0.36f, 1f);
            L.outline.colorSecondary = new Color(0.52f, 0.10f, 0.42f, 1f);
            L.extrude.enabled = true;
            L.extrude.mode = LOExtrudeMode.Flat;
            L.extrude.angle = -90f;
            L.extrude.length = 0.12f;
            L.extrude.steps = 8;
            L.extrude.shading = LOExtrudeShading.Lit;
            L.extrude.nearColor = new Color(0.62f, 0.16f, 0.46f, 1f);
            L.extrude.farColor = new Color(0.22f, 0.03f, 0.26f, 1f);
            L.extrude.chamfer = false;
            L.shadow.enabled = true;
            L.shadow.offset = new Vector2(0.03f, -0.16f);
            L.shadow.color = new Color(0.1f, 0f, 0.15f, 0.45f);
            if (FruitBlast.UI.Farm.FarmTheme.Active.IsStand)
            {
                // printed in brown ink with a kraft-card edge instead of candy purple
                L.outline.color = new Color(0.17f, 0.11f, 0.07f, 1f);
                L.outline.colorSecondary = new Color(0.36f, 0.24f, 0.14f, 1f);
                L.extrude.nearColor = new Color(0.66f, 0.49f, 0.29f, 1f);
                L.extrude.farColor = new Color(0.36f, 0.24f, 0.13f, 1f);
                L.shadow.color = new Color(0.17f, 0.11f, 0.07f, 0.4f);
            }
            comboFx.SetDirty();
        }

        /// <summary>Shows a combo word centred on <paramref name="worldPos"/>.</summary>
        public void Combo(string word, Vector3 worldPos, Gradient gradient, float cellSize, float scale = 1f)
        {
            if (!Ready || string.IsNullOrEmpty(word)) return;
            EnsureCombo();
            comboText.text = word;
            sourceGradient = gradient;
            comboGradient.gradient = gradient;
            comboGradient.angle = 90f;
            comboAnchor = worldPos;
            comboScale = cellSize * scale;
            comboText.transform.position = worldPos;
            comboText.transform.localScale = Vector3.one * comboScale;
            comboText.gameObject.SetActive(true);
            comboIn.progress = 0f;
            comboFx.ResetTime();
            comboFx.SetDirty();
            comboTime = 0f;
        }

        // ─────────────────────────────────────────────────────────── score popups

        public void ScorePopup(int amount, Vector3 worldPos, Color color, float cellSize)
        {
            if (!Ready || amount <= 0) return;
            ref var s = ref scores[nextScore];
            nextScore = (nextScore + 1) % scores.Length;
            if (s.text == null) s.text = NewText("FruitFX Score", scoreMaterial, 6f);
            s.text.text = amount.ToString();
            s.text.color = color;
            s.start = worldPos;
            s.cell = cellSize;
            s.age = 0f;
            s.live = true;
            s.text.transform.position = worldPos;
            s.text.transform.localScale = Vector3.one * (cellSize * 0.35f);
            s.text.alpha = 1f;
            s.text.gameObject.SetActive(true);
        }

        /// <summary>
        /// Juice rises inside the letters and rocks from side to side: the gradient is rebuilt with a
        /// hard juice line (and a light foam band) and its angle tilts. Juicy tier and up only.
        /// </summary>
        void Slosh(float t)
        {
            if (sourceGradient == null || !FruitBlast.UI.Farm.FarmTheme.Active.IsStand || FruitBlast.Quality.FarmQuality.Liquid < 2) return;
            liquidGradient ??= new Gradient { mode = GradientMode.Blend };
            Color juice = sourceGradient.Evaluate(0f), top = Color.Lerp(sourceGradient.Evaluate(1f), Color.white, 0.55f);
            float level = Mathf.Clamp01(0.3f + (t - ComboIn) * 0.8f) * 0.62f + Mathf.Sin(t * 6f) * 0.03f;
            liquidKeys[0] = new GradientColorKey(juice * 0.8f, 0f);
            liquidKeys[1] = new GradientColorKey(juice, Mathf.Max(0.01f, level - 0.03f));
            liquidKeys[2] = new GradientColorKey(Color.Lerp(juice, Color.white, 0.75f), level);
            liquidKeys[3] = new GradientColorKey(top, Mathf.Min(0.99f, level + 0.05f));
            liquidKeys[4] = new GradientColorKey(top, 1f);
            liquidGradient.SetKeys(liquidKeys, liquidAlpha);
            comboGradient.gradient = liquidGradient;
            comboGradient.angle = 90f + Mathf.Sin(t * 4.2f) * 9f;
            comboFx.SetDirty();
        }

        // ─────────────────────────────────────────────────────────── tick

        public void Tick(float dt)
        {
            if (comboTime >= 0f)
            {
                comboTime += dt;
                float total = ComboIn + ComboHold + ComboOut;
                if (comboTime < ComboIn)
                {
                    comboIn.progress = comboTime / ComboIn;
                }
                else if (comboTime < ComboIn + ComboHold)
                {
                    comboIn.progress = 1f;
                    Slosh(comboTime);
                    float k = (comboTime - ComboIn) / ComboHold;
                    comboText.transform.position = comboAnchor + Vector3.up * (k * 0.25f * comboScale);
                }
                else if (comboTime < total)
                {
                    float k = (comboTime - ComboIn - ComboHold) / ComboOut;
                    comboIn.progress = 1f - k;
                    comboText.transform.position = comboAnchor + Vector3.up * ((0.25f + k * 0.5f) * comboScale);
                }
                else
                {
                    comboText.gameObject.SetActive(false);
                    comboTime = -1f;
                }
            }

            for (int i = 0; i < scores.Length; i++)
            {
                ref var s = ref scores[i];
                if (!s.live) continue;
                s.age += dt;
                const float life = 0.95f;
                if (s.age >= life)
                {
                    s.live = false;
                    s.text.gameObject.SetActive(false);
                    continue;
                }
                float t = s.age / life;
                // pop in with an overshoot, drift up, fade at the end
                float pop = t < 0.14f ? EaseOutBack(t / 0.14f) : 1f;
                float scale = s.cell * Mathf.LerpUnclamped(0.35f, 1f, pop);
                s.text.transform.localScale = new Vector3(scale, scale, scale);
                s.text.transform.position = s.start + Vector3.up * (s.cell * 0.75f * (1f - (1f - t) * (1f - t)));
                s.text.alpha = t < 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;
            }
        }

        static float EaseOutBack(float t)
        {
            const float c = 2.2f;
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }

        public void HideAll()
        {
            if (comboText != null) comboText.gameObject.SetActive(false);
            comboTime = -1f;
            for (int i = 0; i < scores.Length; i++)
            {
                if (scores[i].text != null) scores[i].text.gameObject.SetActive(false);
                scores[i].live = false;
            }
        }

        public void Dispose()
        {
            if (scoreMaterial != null) Object.Destroy(scoreMaterial);
            if (comboMaterial != null) Object.Destroy(comboMaterial);
        }
    }
}
