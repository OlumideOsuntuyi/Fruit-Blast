using FruitBlast.Quality;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Liquid
{
    /// <summary>
    /// A container of juice for the interface: jam jars, jam-drop buttons, poured transitions.
    /// One quad drawn by <c>FruitBlast/Liquid UI</c>; fill, slosh, colours and flags travel in the
    /// vertex stream, so every liquid on a canvas shares one material (and batches).
    /// <para>
    /// The surface is a damped spring: changing <see cref="Fill"/> makes the liquid rise and slop,
    /// <see cref="Poke"/> sloshes it on a tap or an impact, and with the quality service's tilt on
    /// the phone's accelerometer tips it. With physics off (Saver, Calm motion) the level moves
    /// straight to its target and the surface stays flat.
    /// </para>
    /// </summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LiquidGraphic : MaskableGraphic
    {
        public const string MaterialPath = "FarmUI/LiquidUI";
        public const AdditionalCanvasShaderChannels Channels =
            AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;

        static Material s_Material;

        [Tooltip("Target fill level, 0 empty to 1 full.")]
        [Range(0f, 1f)] public float fill = 0.5f;
        [Tooltip("Colour at the bottom of the liquid (the Graphic colour is the surface).")]
        public Color deep = new Color(0.55f, 0.08f, 0.05f, 1f);
        [Tooltip("Corner radius as a fraction of the height (0.5 = pill ends).")]
        [Range(0f, 1f)] public float cornerRadius = 0.25f;
        [Tooltip("Draw the empty part as a glass wall with a rim and a highlight.")]
        public bool glass = true;
        public bool bubbles = true;
        [Tooltip("Fills left to right (a tube lying on its side) instead of bottom to top.")]
        public bool horizontal;
        [Tooltip("How quickly the level follows its target (per second). 0 = instant.")]
        public float fillSpeed = 2.2f;
        [Tooltip("Slosh spring frequency (Hz) and damping ratio.")]
        public float sloshFrequency = 1.6f, sloshDamping = 0.18f;
        [Tooltip("Resting wave energy; pokes and fills add to it and it decays back.")]
        public float restEnergy = 0.25f;

        float level = -1f, levelVel;
        float tilt, tiltVel;
        float energy;
        float seed;

        public float Fill
        {
            get => fill;
            set { fill = Mathf.Clamp01(value); enabled = true; }
        }

        /// <summary>The level currently drawn (lags <see cref="Fill"/> while it pours).</summary>
        public float Level => level < 0f ? fill : level;

        /// <summary>Sloshes the liquid. Direction is -1 (left) to 1 (right); 0 just stirs the waves.</summary>
        public void Poke(float strength = 1f, float direction = 0f)
        {
            energy = Mathf.Min(energy + strength, 3f);
            if (FarmQuality.Physics) tiltVel += direction * strength * 1.4f;
        }

        /// <summary>Sets the level without pouring.</summary>
        public void Snap(float value)
        {
            fill = Mathf.Clamp01(value);
            level = fill;
            levelVel = 0f;
            SetVerticesDirty();
        }

        public void SetColours(Color surface, Color deepColour)
        {
            color = surface;
            deep = deepColour;
            SetVerticesDirty();
        }

        public override Material defaultMaterial
        {
            get
            {
                if (s_Material == null) s_Material = Resources.Load<Material>(MaterialPath);
                return s_Material != null ? s_Material : base.defaultMaterial;
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
            seed = Random.Range(0f, 50f);
            if (canvas != null) canvas.additionalShaderChannels |= Channels;
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            if (canvas != null) canvas.additionalShaderChannels |= Channels;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (level < 0f) level = fill;
            bool physics = FarmQuality.Physics;
            float before = level;

            if (!physics || fillSpeed <= 0f)
            {
                level = Mathf.MoveTowards(level, fill, dt * 1.5f);
                tilt = tiltVel = 0f;
            }
            else
            {
                // critically damped approach to the target, with the pour's speed feeding the slosh
                float k = fillSpeed * fillSpeed, c = 2f * fillSpeed;
                levelVel += (k * (fill - level) - c * levelVel) * dt;
                level += levelVel * dt;
                float w = sloshFrequency * Mathf.PI * 2f;
                float accel = -w * w * tilt - 2f * sloshDamping * w * tiltVel;
                if (FarmQuality.Tilt) accel += Input.acceleration.x * 1.8f;
                tiltVel += accel * dt;
                tilt = Mathf.Clamp(tilt + tiltVel * dt, -0.45f, 0.45f);
                energy += Mathf.Abs(levelVel) * dt * 6f;
            }
            energy = Mathf.MoveTowards(energy, restEnergy, dt * 0.8f);

            if (Mathf.Abs(level - before) > 1e-5f || Mathf.Abs(tiltVel) > 1e-4f || Mathf.Abs(energy - restEnergy) > 1e-3f)
                SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            float aspect = r.height > 0.01f ? r.width / r.height : 1f;
            var p1 = new Vector4(Level, tilt, energy, seed);
            // bubbles keep a real size (about 32 px across) however big the container is
            float bubbleScale = bubbles ? Mathf.Clamp(160f / Mathf.Max(1f, horizontal ? r.width : r.height), 0.02f, 1f) : 0f;
            var p2 = new Vector4(aspect, cornerRadius * 2f, glass ? 1f : 0f, bubbleScale);
            // uv3 is not colour-converted like the vertex colour is, so match the colour space here
            var d = QualitySettings.activeColorSpace == ColorSpace.Linear ? deep.linear : deep;
            var p3 = new Vector4(d.r, d.g, d.b, horizontal ? 1f : 0f);
            Color32 c = color;
            Add(vh, new Vector2(r.xMin, r.yMin), new Vector2(0f, 0f), p1, p2, p3, c);
            Add(vh, new Vector2(r.xMin, r.yMax), new Vector2(0f, 1f), p1, p2, p3, c);
            Add(vh, new Vector2(r.xMax, r.yMax), new Vector2(1f, 1f), p1, p2, p3, c);
            Add(vh, new Vector2(r.xMax, r.yMin), new Vector2(1f, 0f), p1, p2, p3, c);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        static void Add(VertexHelper vh, Vector2 pos, Vector2 uv, Vector4 p1, Vector4 p2, Vector4 p3, Color32 c)
        {
            var v = UIVertex.simpleVert;
            v.position = pos;
            v.color = c;
            v.uv0 = uv;
            v.uv1 = p1;
            v.uv2 = p2;
            v.uv3 = p3;
            vh.AddVert(v);
        }
    }
}
