using System.Collections.Generic;

using LostOasis;

using UnityEngine;

namespace FruitBlast.Backdrops
{
    public enum BackdropTheme { Auto = 0, Farm = 1, Beach = 2, Orchard = 3, Sunset = 4 }

    /// <summary>
    /// Animated level backdrops (Sunny Farm, Tropical Beach, Fruit Orchard, Sunset Bay), drawn by the
    /// main camera behind the board. The theme comes from the running level
    /// (<see cref="LevelInfo.backdrop"/>, or one theme per 20-level chapter) and changes while the
    /// loading screen covers the view.
    /// <para>
    /// Mobile budget: one atlas per theme (loaded on demand, the previous one unloaded), a
    /// vertex-coloured sky mesh instead of a sky texture, tight sprite meshes, and every animation is a
    /// transform tweak or a vertex-shader sway - roughly 40 transforms per frame and no allocations.
    /// Boots itself; nothing in the scene changes.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(60)]
    [AddComponentMenu("")]
    public sealed class FruitBackdrop : MonoBehaviour
    {
        public const string Folder = "Backdrops/";
        const float DesignHeight = 20f;
        const float PixelsPerUnit = 96f;

        public static FruitBackdrop Instance { get; private set; }

        /// <summary>Forces a theme (menus, tests). <see cref="BackdropTheme.Auto"/> follows the level.</summary>
        public static BackdropTheme Forced = BackdropTheme.Auto;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Fruit Backdrop") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<FruitBackdrop>();
        }

        /// <summary>The theme a level shows: its own choice, or one per chapter of 20 levels.</summary>
        public static BackdropTheme ThemeFor(LevelInfo level)
        {
            if (level == null) return BackdropTheme.Farm;
            if (level.backdrop >= 1 && level.backdrop <= 4) return (BackdropTheme)level.backdrop;
            return (BackdropTheme)(Mathf.Max(0, level.level) / 20 % 4 + 1);
        }

        // ─────────────────────────────────────────────────────────── pieces

        enum Kind : byte { Static, Rays, Sun, Cloud, Bird, Butterfly, Petal, Sparkle, Firefly, Star, Balloon, Boat, Blades, Beam, Lantern, Foam }

        sealed class Piece
        {
            public Transform t;
            public SpriteRenderer sr;
            public Kind kind;
            public float ax;            // anchor: fraction of the view width from its centre (-0.5 .. 0.5)
            public Vector2 pos;         // design units: x from the anchor, y from the bottom of the view
            public float scale = 1f;
            public float angle;
            public float bob;           // extra vertical offset this frame
            public float alpha = 1f;
            public bool flip;
            public Color tint = Color.white;
            public Vector4 p;           // per-kind parameters
            public float timer;
            public Sprite a, b;         // animation frames
            public Vector2 area0, area1;
            public float halfWidth;
        }

        readonly List<Piece> pieces = new List<Piece>(64);
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        Texture themeTexture;
        Transform root;
        MeshRenderer sky;
        MeshFilter skyFilter;
        Mesh skyMesh;
        Material skyMat, grassMat, hangMat;
        int shown;                  // 0 = nothing, else a BackdropTheme
        float fade = 1f, fadeTarget = 1f;
        float waitedForCover;
        Camera cam;
        MatchBoard board;
        float boardSearch;
        Vector4 lastView;
        float time;

        static readonly int ID_Color = Shader.PropertyToID("_Color");
        static readonly int ID_Src = Shader.PropertyToID("_SrcBlend");
        static readonly int ID_Dst = Shader.PropertyToID("_DstBlend");

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            Clear();
            if (skyMesh != null) Destroy(skyMesh);
            if (skyMat != null) Destroy(skyMat);
            if (grassMat != null) Destroy(grassMat);
            if (hangMat != null) Destroy(hangMat);
            if (Instance == this) Instance = null;
        }

        // ─────────────────────────────────────────────────────────── theme selection

        int Desired()
        {
            if (Forced != BackdropTheme.Auto) return (int)Forced;
            if (board == null)
            {
                boardSearch -= Time.unscaledDeltaTime;
                if (boardSearch > 0f) return 0;
                boardSearch = 1f;
                board = FindAnyObjectByType<MatchBoard>();
                if (board == null) return 0;
            }
            var info = board._info;
            if (info == null || info.data == null) return 0;
            // a finished level keeps its backdrop behind the results until the map comes back
            if (info.state is GameData.GameState.none or GameData.GameState.quit
                && !FruitBlast.UI.Farm.FarmUiRoot.BoardOnScreen) return 0;
            return (int)ThemeFor(info.data);
        }

        static bool Covered()
        {
            var ls = LoadingScreen.Current;
            return ls != null && ls.IsOpen;
        }

        static bool Covering()
        {
            var ls = LoadingScreen.Current;
            return ls != null && ls.panel != null && ls.panel.activeInHierarchy && !ls.IsOpen;
        }

        void Update()
        {
            // unscaled so the scene lives on while the game is paused; a fixed step when frames are captured
            float dt = Mathf.Min(Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime, 0.1f);
            if (FruitBlast.Quality.FarmQuality.Current.backdrop > 0) time += dt;
            int want = Desired();
            if (want != shown)
            {
                // swap behind the loading screen when one is on its way in
                waitedForCover += dt;
                if (Covering() && waitedForCover < 3f) { }
                else if (want == 0)
                {
                    fadeTarget = 0f;
                    if (Covered() || fade <= 0.01f) { Clear(); shown = 0; }
                }
                else
                {
                    Build((BackdropTheme)want);
                    shown = want;
                    fade = Covered() ? 1f : 0f;
                    fadeTarget = 1f;
                }
            }
            else waitedForCover = 0f;

            if (!Mathf.Approximately(fade, fadeTarget)) fade = Mathf.MoveTowards(fade, fadeTarget, dt / 0.45f);
            if (shown == 0 || root == null) return;
            // Saver / "moving backgrounds" off: critters and clouds hold still (the sway shader reads a global)
            Animate(FruitBlast.Quality.FarmQuality.Current.backdrop > 0 ? dt : 0f);
        }

        Vector3 tiltOffset;

        void LateUpdate()
        {
            if (shown == 0 || root == null) return;
            if (cam == null || !cam.isActiveAndEnabled) cam = FindCamera();
            if (cam == null || !cam.orthographic) return;
            if (maskedCam != cam) HideMenuLayer(true);
            Layout();
            // tilt parallax: the whole scene drifts a touch against the phone's tilt (Tilt effects on)
            if (FruitBlast.Quality.FarmQuality.Tilt && FruitBlast.Quality.FarmQuality.Current.backdrop >= 2)
            {
                tiltOffset = Vector3.Lerp(tiltOffset, new Vector3(-Input.acceleration.x * 0.35f, -Input.acceleration.y * 0.12f, 0f), Time.unscaledDeltaTime * 4f);
                root.position += tiltOffset;
            }
        }

        static Camera FindCamera()
        {
            var main = Camera.main;
            if (main != null && main.orthographic) return main;
            Camera best = null;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c.orthographic && (best == null || c.depth > best.depth)) best = c;
            return best;
        }

        // ─────────────────────────────────────────────────────────── build

        // The old menu background (layer "MenuBG") is also drawn by the main camera, above our
        // sorting orders. While a backdrop shows, the main camera skips that layer; the menu
        // camera still draws it underneath, where our sky covers it.
        Camera maskedCam;
        int maskedBit;

        void HideMenuLayer(bool hide)
        {
            if (hide)
            {
                if (cam == null) cam = FindCamera();
                int layer = LayerMask.NameToLayer("MenuBG");
                if (cam == null || layer < 0 || maskedCam == cam) return;
                HideMenuLayer(false);
                int bit = 1 << layer;
                if ((cam.cullingMask & bit) == 0) return;
                cam.cullingMask &= ~bit;
                maskedCam = cam;
                maskedBit = bit;
            }
            else if (maskedCam != null)
            {
                maskedCam.cullingMask |= maskedBit;
                maskedCam = null;
            }
        }

        void Clear()
        {
            HideMenuLayer(false);
            foreach (var p in pieces) if (p.t != null) Destroy(p.t.gameObject);
            pieces.Clear();
            if (root != null) Destroy(root.gameObject);
            root = null;
            sky = null;
            sprites.Clear();
            if (themeTexture != null) Resources.UnloadAsset(themeTexture);
            themeTexture = null;
            lastView = Vector4.zero;
            skyFade = -1f;
        }

        void Load(string atlas, bool theme)
        {
            var list = Resources.LoadAll<Sprite>(Folder + atlas);
            foreach (var s in list)
            {
                sprites[s.name] = s;
                if (theme) themeTexture = s.texture;
            }
        }

        Sprite S(string name) => sprites.TryGetValue(name, out var s) ? s : null;

        Material Mat(ref Material m, string shader, float sway, float speed, float wave, float height, float hang)
        {
            if (m == null)
            {
                var sh = Shader.Find(shader);
                if (sh == null) return null;
                m = new Material(sh) { hideFlags = HideFlags.DontSave };
            }
            m.SetFloat("_Sway", sway);
            m.SetFloat("_SwaySpeed", speed);
            m.SetFloat("_Wave", wave);
            m.SetFloat("_Height", height);
            m.SetFloat("_Hang", hang);
            return m;
        }

        Piece Add(string sprite, Kind kind, float ax, float x, float y, float scale, int order, Material mat = null, bool flip = false)
        {
            var s = S(sprite);
            if (s == null) return null;
            var go = new GameObject(sprite);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            if (mat != null) sr.sharedMaterial = mat;
            var p = new Piece { t = go.transform, sr = sr, kind = kind, ax = ax, pos = new Vector2(x, y), scale = scale, flip = flip };
            p.halfWidth = s.rect.width / PixelsPerUnit * scale * 0.5f;
            pieces.Add(p);
            return p;
        }

        void Build(BackdropTheme theme)
        {
            Clear();
            Load("Common", false);
            Load("Clouds", false);
            Load(theme.ToString(), true);
            root = new GameObject(theme.ToString()) { hideFlags = HideFlags.DontSave }.transform;
            root.SetParent(transform, false);
            BuildSky(theme);
            HideMenuLayer(true);
            var rng = new System.Random(theme.GetHashCode() * 97 + 11);
            switch (theme)
            {
                case BackdropTheme.Farm: BuildFarm(rng); break;
                case BackdropTheme.Beach: BuildBeach(rng); break;
                case BackdropTheme.Orchard: BuildOrchard(rng); break;
                default: BuildSunset(rng); break;
            }
            Animate(0f);
        }

        // Sky stops (top to horizon) and where they sit (fraction of the view height).
        static readonly Dictionary<BackdropTheme, (string[] cols, float[] at)> Skies = new Dictionary<BackdropTheme, (string[], float[])>
        {
            { BackdropTheme.Farm, (new[] { "#4FAEF0", "#8ED2FB", "#D8F3FF" }, new[] { 1f, 0.7f, 0.35f }) },
            { BackdropTheme.Beach, (new[] { "#1FA8EE", "#6ED3FB", "#D2F6FF" }, new[] { 1f, 0.7f, 0.35f }) },
            { BackdropTheme.Orchard, (new[] { "#6DB9EC", "#B4DDF3", "#FFE6B8" }, new[] { 1f, 0.68f, 0.35f }) },
            { BackdropTheme.Sunset, (new[] { "#1E1446", "#6A2C7A", "#E8607A", "#FFB46A" }, new[] { 1f, 0.78f, 0.55f, 0.35f }) },
        };

        void BuildSky(BackdropTheme theme)
        {
            var go = new GameObject("Sky") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(root, false);
            skyFilter = go.AddComponent<MeshFilter>();
            sky = go.AddComponent<MeshRenderer>();
            if (skyMat == null)
            {
                var sh = Shader.Find("FruitBlast/Backdrop Sky");
                if (sh != null) skyMat = new Material(sh) { hideFlags = HideFlags.DontSave };
            }
            sky.sharedMaterial = skyMat;
            sky.sortingOrder = -1000;
            sky.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sky.receiveShadows = false;

            var (cols, at) = Skies[theme];
            if (skyMesh == null) skyMesh = new Mesh { name = "Backdrop Sky", hideFlags = HideFlags.DontSave };
            skyMesh.Clear();
            int rows = cols.Length + 1;
            var v = new Vector3[rows * 2];
            var c = new Color[rows * 2];
            var idx = new int[(rows - 1) * 6];
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int r = 0; r < rows; r++)
            {
                float y = r < cols.Length ? at[r] : -0.05f;
                ColorUtility.TryParseHtmlString(cols[Mathf.Min(r, cols.Length - 1)], out var col);
                if (linear) col = col.linear;
                // unit quad strip: x -0.5..0.5, y 0..1 (scaled to the view in Layout)
                v[r * 2] = new Vector3(-0.5f, y, 0f);
                v[r * 2 + 1] = new Vector3(0.5f, y, 0f);
                c[r * 2] = c[r * 2 + 1] = col;
            }
            v[0].y = v[1].y = 1.05f;
            for (int r = 0; r < rows - 1; r++)
            {
                int i = r * 6, a = r * 2;
                idx[i] = a; idx[i + 1] = a + 1; idx[i + 2] = a + 2;
                idx[i + 3] = a + 1; idx[i + 4] = a + 3; idx[i + 5] = a + 2;
            }
            skyMesh.vertices = v;
            skyMesh.colors = c;
            skyMesh.triangles = idx;
            skyMesh.RecalculateBounds();
            skyMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            skyFilter.sharedMesh = skyMesh;
        }

        // ── shared elements ──

        void SunAndRays(float ax, float y, Color tint)
        {
            var rays = Add("rays", Kind.Rays, ax, 0f, y, 0.9f, -994);
            if (rays != null) { rays.tint = tint; rays.alpha = 0.6f; }
            var sun = Add("sun", Kind.Sun, ax, 0f, y, 0.9f, -993);
            if (sun != null) sun.tint = tint;
        }

        void Clouds(System.Random rng, int count, Color tint, float yMin, float yMax)
        {
            for (int i = 0; i < count; i++)
            {
                float y = Mathf.Lerp(yMin, yMax, (i + 0.5f) / count) + (float)rng.NextDouble() * 0.6f;
                var c = Add("cloud_" + (i % 4), Kind.Cloud, 0f, Mathf.Lerp(-7f, 7f, (float)rng.NextDouble()), y,
                            0.3f + 0.28f * (float)rng.NextDouble(), -990 + i % 2);
                if (c == null) continue;
                c.tint = tint;
                c.p.x = 0.12f + 0.2f * (float)rng.NextDouble();       // drift speed
                c.p.y = (float)rng.NextDouble() * 6f;                  // bob phase
                c.flip = rng.NextDouble() < 0.5;
            }
        }

        void Birds(System.Random rng, int count, Color tint)
        {
            for (int i = 0; i < count; i++)
            {
                var b = Add("bird_up", Kind.Bird, 0f, 0f, 18f, 0.42f, -988);
                if (b == null) continue;
                b.a = S("bird_up");
                b.b = S("bird_down");
                b.tint = tint;
                b.timer = 2f + i * 4f + (float)rng.NextDouble() * 4f;  // until the first flight
                b.alpha = 0f;
            }
        }

        void Butterflies(System.Random rng, int count, float yMin, float yMax)
        {
            var tints = new[] { new Color(1f, 0.82f, 0.25f), new Color(1f, 0.55f, 0.75f), new Color(0.5f, 0.85f, 1f), new Color(0.75f, 1f, 0.5f) };
            for (int i = 0; i < count; i++)
            {
                var b = Add("butterfly_a", Kind.Butterfly, 0f, 0f, 0f, 0.42f, -955);
                if (b == null) continue;
                b.a = S("butterfly_a");
                b.b = S("butterfly_b");
                b.tint = tints[i % tints.Length];
                b.area0 = new Vector2(-0.46f, yMin);
                b.area1 = new Vector2(0.46f, yMax);
                b.pos = new Vector2(Mathf.Lerp(-4f, 4f, (float)rng.NextDouble()), Mathf.Lerp(yMin, yMax, (float)rng.NextDouble()));
                b.p = new Vector4(0f, 0f, (float)rng.NextDouble() * 10f, 0f);
            }
        }

        void Sparkles(System.Random rng, int count, float yMin, float yMax, Color tint, float scale = 0.3f)
        {
            for (int i = 0; i < count; i++)
            {
                var s = Add("sparkle", Kind.Sparkle, 0f, 0f, 0f, scale * (0.6f + 0.6f * (float)rng.NextDouble()), -979);
                if (s == null) continue;
                s.tint = tint;
                s.area0 = new Vector2(-0.5f, yMin);
                s.area1 = new Vector2(0.5f, yMax);
                s.p = new Vector4((float)rng.NextDouble() * 6.28f, 1.4f + (float)rng.NextDouble() * 1.6f, 0f, 0f);
                s.timer = -1f;
            }
        }

        void Grass(float sway)
        {
            Add("grass", Kind.Static, 0f, 0f, 0f, 1f, -960, Mat(ref grassMat, "FruitBlast/Backdrop Sway", sway, 1.4f, 0.55f, 1.5f, 0f));
        }

        void Canopies(float sway)
        {
            var m = Mat(ref hangMat, "FruitBlast/Backdrop Sway", sway, 0.9f, 0.25f, 6.5f, 1f);
            Add("canopy", Kind.Static, -0.5f, 0f, DesignHeight, 0.58f, -950, m);
            Add("canopy", Kind.Static, 0.5f, 0f, DesignHeight, 0.52f, -951, m, flip: true);
        }

        // ── themes ──

        void BuildFarm(System.Random rng)
        {
            SunAndRays(-0.28f, 17.2f, Color.white);
            Clouds(rng, 5, Color.white, 14.8f, 19.2f);
            Birds(rng, 2, new Color(0.3f, 0.34f, 0.48f));
            var balloon = Add("balloon", Kind.Balloon, 0f, 2.5f, 17.1f, 0.62f, -989);
            if (balloon != null) balloon.p.x = 0.11f;
            Add("far", Kind.Static, 0f, 0f, 5.2f, 1f, -980);
            Add("ground", Kind.Static, 0f, 0f, 0f, 1f, -970);
            Add("windmill", Kind.Static, -0.36f, 0f, 1.3f, 0.62f, -966);
            var blades = Add("blades", Kind.Blades, -0.36f, 0f, 1.3f + 372f / PixelsPerUnit * 0.62f, 0.62f, -965);
            if (blades != null) blades.p.x = -38f;
            Add("sunflower", Kind.Static, 0.36f, 0f, 0.35f, 0.72f, -963, SunflowerMat());
            Add("sunflower", Kind.Static, 0.43f, 0f, 0.15f, 0.82f, -962, SunflowerMat());
            Grass(0.06f);
            Canopies(0.12f);
            Butterflies(rng, 3, 0.6f, 3.8f);
        }

        Material sunflowerMat;
        Material SunflowerMat() => Mat(ref sunflowerMat, "FruitBlast/Backdrop Sway", 0.08f, 1.1f, 0.2f, 3.4f, 0f);

        void BuildBeach(System.Random rng)
        {
            SunAndRays(0.26f, 17.4f, Color.white);
            Clouds(rng, 4, Color.white, 15f, 19.2f);
            Birds(rng, 3, Color.white);
            Add("far", Kind.Static, 0f, 0f, 5.2f, 1f, -980);
            Sparkles(rng, 6, 5.4f, 8.4f, new Color(1f, 1f, 1f, 0.9f), 0.26f);
            var boat = Add("boat", Kind.Boat, 0.22f, 0f, 4.55f, 0.5f, -976);
            if (boat != null) boat.p.x = 0.22f;
            Add("ground", Kind.Static, 0f, 0f, 0f, 1f, -970);
            Sparkles(rng, 8, 4.25f, 5.6f, Color.white, 0.3f);
            var foam = Add("foam", Kind.Foam, 0f, 0f, 4.06f, 1f, -969);
            if (foam != null) foam.p.x = 4.06f;
            Add("umbrella", Kind.Static, -0.3f, 0f, 0.5f, 0.75f, -965);
            Grass(0.07f);
            Canopies(0.16f);
        }

        void BuildOrchard(System.Random rng)
        {
            SunAndRays(-0.28f, 17.2f, new Color(1f, 0.95f, 0.85f));
            Clouds(rng, 5, new Color(1f, 0.97f, 0.92f), 14.8f, 19.2f);
            Birds(rng, 2, new Color(0.32f, 0.3f, 0.4f));
            Add("far", Kind.Static, 0f, 0f, 5.2f, 1f, -980);
            Add("ground", Kind.Static, 0f, 0f, 0f, 1f, -970);
            Grass(0.06f);
            Canopies(0.12f);
            Butterflies(rng, 3, 0.6f, 3.8f);
            var tints = new[] { Color.white, new Color(1f, 0.82f, 0.9f), new Color(1f, 0.93f, 0.95f) };
            for (int i = 0; i < 10; i++)
            {
                var petal = Add("petal", Kind.Petal, 0f, 0f, 0f, 0.3f + 0.2f * (float)rng.NextDouble(), -955);
                if (petal == null) continue;
                petal.tint = tints[i % tints.Length];
                petal.p = new Vector4((float)rng.NextDouble() * 6.28f, 0.35f + 0.3f * (float)rng.NextDouble(), 90f * ((float)rng.NextDouble() - 0.5f), 0f);
                petal.pos = new Vector2(Mathf.Lerp(-6f, 6f, (float)rng.NextDouble()), Mathf.Lerp(0f, 21f, (float)rng.NextDouble()));
            }
        }

        void BuildSunset(System.Random rng)
        {
            Add("moon", Kind.Sun, -0.3f, 0f, 17.6f, 0.9f, -993);
            for (int i = 0; i < 28; i++)
            {
                var s = Add("sparkle", Kind.Star, 0f, 0f, 0f, 0.12f + 0.22f * (float)rng.NextDouble(), -995);
                if (s == null) continue;
                s.ax = Mathf.Lerp(-0.5f, 0.5f, (float)rng.NextDouble());
                s.pos = new Vector2(0f, Mathf.Lerp(13.5f, 19.8f, (float)rng.NextDouble()));
                s.p = new Vector4((float)rng.NextDouble() * 6.28f, 0.8f + (float)rng.NextDouble() * 1.8f, 0f, 0f);
                s.tint = new Color(1f, 0.95f, 0.85f);
            }
            Clouds(rng, 3, new Color(1f, 0.72f, 0.78f), 15.2f, 18.6f);
            Birds(rng, 1, new Color(0.14f, 0.08f, 0.2f));
            Add("far", Kind.Static, 0f, 0f, 5.2f, 1f, -980);
            Add("ground", Kind.Static, 0f, 0f, 0f, 1f, -970);
            Sparkles(rng, 8, 4.25f, 5.6f, new Color(1f, 0.85f, 0.6f), 0.28f);
            Add("lighthouse", Kind.Static, -0.38f, 0f, 0.8f, 0.8f, -966);
            var beam = Add("beam", Kind.Beam, -0.38f, 0f, 0.8f + 328f / PixelsPerUnit * 0.8f, 1.1f, -967);
            if (beam != null) beam.p.x = 38f;
            for (int i = 0; i < 9; i++)
            {
                float x = Mathf.Lerp(-7.2f, 7.2f, i / 8f);
                float xpx = x * PixelsPerUnit + 768f;
                float y = (330f - 50f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(xpx / 1536f))) / PixelsPerUnit;
                var l = Add("lantern", Kind.Lantern, 0f, x, y, 0.7f, -961);
                if (l == null) continue;
                l.tint = i % 3 == 1 ? new Color(1f, 0.6f, 0.6f) : i % 3 == 2 ? new Color(1f, 0.9f, 0.5f) : Color.white;
                l.p = new Vector4((float)rng.NextDouble() * 6.28f, 0f, 0f, 0f);
            }
            for (int i = 0; i < 12; i++)
            {
                var f = Add("glow", Kind.Firefly, 0f, 0f, 0f, 0.22f + 0.12f * (float)rng.NextDouble(), -955);
                if (f == null) continue;
                f.tint = new Color(1f, 0.92f, 0.55f);
                f.area0 = new Vector2(-0.48f, 0.4f);
                f.area1 = new Vector2(0.48f, 5.5f);
                f.pos = new Vector2(Mathf.Lerp(-5f, 5f, (float)rng.NextDouble()), Mathf.Lerp(0.4f, 5.5f, (float)rng.NextDouble()));
                f.p = new Vector4((float)rng.NextDouble() * 6.28f, 0.6f + (float)rng.NextDouble(), 0f, 0f);
            }
            Grass(0.06f);
            Canopies(0.14f);
        }

        // ─────────────────────────────────────────────────────────── animation

        float W => lastView.w > 0 ? lastView.w : 11.25f;
        float skyFade = -1f;

        static float Rand() => Random.value;

        void Animate(float dt)
        {
            float t = time;
            float w = W;
            foreach (var p in pieces)
            {
                switch (p.kind)
                {
                    case Kind.Rays:
                        p.angle -= 4f * dt;
                        p.alpha = 0.5f + 0.12f * Mathf.Sin(t * 0.9f);
                        break;
                    case Kind.Sun:
                        p.p.w = 1f + 0.02f * Mathf.Sin(t * 1.3f);
                        break;
                    case Kind.Cloud:
                        p.bob = Mathf.Sin(t * 0.35f + p.p.y) * 0.08f;
                        p.pos.x += p.p.x * dt;
                        if (p.pos.x - p.halfWidth > w * 0.5f + 0.5f) p.pos.x = -w * 0.5f - p.halfWidth - 0.3f;
                        break;
                    case Kind.Balloon:
                        p.pos.x += p.p.x * dt;
                        if (p.pos.x - p.halfWidth > w * 0.5f + 0.5f) p.pos.x = -w * 0.5f - p.halfWidth - 0.5f;
                        p.bob = Mathf.Sin(t * 0.6f) * 0.25f;
                        p.angle = Mathf.Sin(t * 0.8f) * 3f;
                        break;
                    case Kind.Bird: AnimateBird(p, dt, w); break;
                    case Kind.Butterfly: AnimateButterfly(p, dt, w); break;
                    case Kind.Petal:
                        p.pos.y -= p.p.y * dt;
                        p.pos.x += (Mathf.Sin(t * 1.1f + p.p.x) * 0.45f + 0.12f) * dt;
                        p.angle += p.p.z * dt;
                        if (p.pos.y < -0.6f || p.pos.x > w * 0.5f + 0.6f)
                        {
                            p.pos = new Vector2((Rand() - 0.5f) * w, DesignHeight + 0.5f);
                        }
                        break;
                    case Kind.Sparkle:
                    {
                        float s = Mathf.Sin(t * p.p.y + p.p.x);
                        p.alpha = Mathf.Pow(Mathf.Max(0f, s), 4f);
                        if (s < 0f && p.timer >= 0f) p.timer = -1f;
                        if (s >= 0f && p.timer < 0f)
                        {
                            p.timer = 1f;
                            p.ax = Mathf.Lerp(p.area0.x, p.area1.x, Rand());
                            p.pos = new Vector2(0f, Mathf.Lerp(p.area0.y, p.area1.y, Rand()));
                        }
                        break;
                    }
                    case Kind.Star:
                        p.alpha = 0.45f + 0.55f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * p.p.y + p.p.x), 3f);
                        break;
                    case Kind.Firefly:
                        p.pos.y += 0.18f * dt;
                        p.pos.x += Mathf.Sin(t * p.p.y + p.p.x) * 0.35f * dt;
                        p.alpha = 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2.2f * p.p.y + p.p.x * 3f), 2f);
                        if (p.pos.y > p.area1.y) p.pos = new Vector2((Rand() - 0.5f) * w * 0.95f, p.area0.y);
                        break;
                    case Kind.Boat:
                        p.ax = p.p.x + Mathf.Sin(t * 0.05f) * 0.16f;
                        p.flip = Mathf.Cos(t * 0.05f) < 0f;
                        p.bob = Mathf.Sin(t * 1.4f) * 0.05f;
                        p.angle = Mathf.Sin(t * 1.1f) * 3f;
                        break;
                    case Kind.Blades:
                        p.angle += p.p.x * dt;
                        break;
                    case Kind.Beam:
                    {
                        p.angle += p.p.x * dt;
                        float up = Mathf.Sin(p.angle * Mathf.Deg2Rad);
                        p.alpha = Mathf.Clamp01(up * 1.4f) * 0.8f;
                        break;
                    }
                    case Kind.Lantern:
                        p.angle = Mathf.Sin(t * 1.6f + p.p.x) * 6f;
                        p.alpha = 0.82f + 0.18f * Mathf.Sin(t * 6.5f + p.p.x * 5f) * Mathf.Sin(t * 2.3f + p.p.x);
                        break;
                    case Kind.Foam:
                        p.pos.y = p.p.x + Mathf.Sin(t * 0.8f) * 0.12f;
                        p.alpha = 0.75f + 0.25f * Mathf.Sin(t * 0.8f + 1.2f);
                        break;
                }
                var c = p.tint;
                c.a *= p.alpha * fade;
                p.sr.color = c;
            }
            if (sky != null && skyMat != null && !Mathf.Approximately(skyFade, fade))
            {
                skyFade = fade;
                bool opaque = fade >= 0.999f;
                skyMat.SetFloat(ID_Src, opaque ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                skyMat.SetFloat(ID_Dst, opaque ? (float)UnityEngine.Rendering.BlendMode.Zero : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                skyMat.SetColor(ID_Color, new Color(1f, 1f, 1f, fade));
            }
        }

        void AnimateBird(Piece p, float dt, float w)
        {
            if (p.alpha <= 0f)
            {
                p.timer -= dt;
                if (p.timer > 0f) return;
                bool right = Rand() < 0.5f;
                p.p.x = (right ? 1f : -1f) * (1.2f + Rand() * 0.6f);            // speed
                p.pos = new Vector2(right ? -w * 0.5f - 1f : w * 0.5f + 1f, 15.2f + Rand() * 3.8f);
                p.p.z = Rand() * 6f;
                p.flip = !right;
                p.alpha = 1f;
            }
            p.pos.x += p.p.x * dt;
            p.bob = Mathf.Sin(time * 2.2f + p.p.z) * 0.18f;
            p.timer += dt;
            p.sr.sprite = ((int)(p.timer / 0.14f) & 1) == 0 ? p.a : p.b;
            if (Mathf.Abs(p.pos.x) > w * 0.5f + 1.5f)
            {
                p.alpha = 0f;
                p.timer = 7f + Rand() * 8f;
            }
        }

        void AnimateButterfly(Piece p, float dt, float w)
        {
            p.p.z -= dt;
            if (p.p.z <= 0f)
            {
                p.p.z = 1.5f + Rand() * 2f;
                float tx = Mathf.Lerp(-0.46f, 0.46f, Rand()) * w;
                float ty = Mathf.Lerp(p.area0.y, p.area1.y, Rand());
                p.p.x = tx;
                p.p.y = ty;
            }
            var to = new Vector2(p.p.x, p.p.y) - p.pos;
            var v = Vector2.ClampMagnitude(to, 1f) * 0.9f;
            p.pos += v * dt;
            p.pos.y += Mathf.Sin(time * 5f + p.p.x) * 0.25f * dt;
            p.flip = v.x < 0f;
            p.timer += dt;
            p.sr.sprite = ((int)(p.timer / 0.09f) & 1) == 0 ? p.a : p.b;
        }

        // ─────────────────────────────────────────────────────────── layout

        void Layout()
        {
            float h = cam.orthographicSize * 2f;
            float wWorld = h * cam.aspect;
            float s = h / DesignHeight;
            var cp = cam.transform.position;
            var view = new Vector4(cp.x, cp.y, s, wWorld / s);
            lastView = view;
            float bottom = cp.y - h * 0.5f;
            root.position = new Vector3(cp.x, bottom, cp.z + Mathf.Min(90f, cam.farClipPlane * 0.9f));
            root.rotation = Quaternion.identity;
            root.localScale = new Vector3(s, s, 1f);
            if (sky != null)
            {
                sky.transform.localPosition = Vector3.zero;
                sky.transform.localScale = new Vector3(view.w + 0.2f, DesignHeight, 1f);
            }
            float w = view.w;
            foreach (var p in pieces)
            {
                float x = p.ax * w + p.pos.x;
                float y = p.pos.y + p.bob;
                p.t.localPosition = new Vector3(x, y, -0.001f * (p.sr.sortingOrder + 1000));
                float sc = p.scale * (p.kind == Kind.Sun ? (p.p.w == 0f ? 1f : p.p.w) : 1f);
                p.t.localScale = new Vector3(p.flip ? -sc : sc, sc, 1f);
                p.t.localRotation = Quaternion.Euler(0f, 0f, p.flip && p.kind != Kind.Beam ? -p.angle : p.angle);
            }
        }
    }
}
