using System.Collections.Generic;

using LostOasis;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.Backdrops
{
    /// <summary>
    /// Cloud skin for <see cref="LoadingScreen"/>: when it opens, fluffy clouds rush in from every edge
    /// and fill the screen; while it is open they drift around the title, a row of hopping fruit, the
    /// current tip and a progress bar; when it closes they part from the middle and drift off-screen as
    /// the board pops in. The loading screen's own logic, timing, tips and progress are reused; only its
    /// panel is made invisible (a runtime CanvasGroup, so it still blocks input while loading).
    /// <para>
    /// Mobile: one overlay canvas that is disabled whenever the sky is clear, one atlas for every cloud,
    /// and a 1x64 gradient behind them - nothing runs outside a transition.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-5)]
    [AddComponentMenu("")]
    public sealed class CloudLoadingScreen : MonoBehaviour
    {
        /// <summary>Set false (before a transition) to show the loading screen's original panel instead.</summary>
        public static bool Enabled = true;

        public static CloudLoadingScreen Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Cloud Loading Screen") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<CloudLoadingScreen>();
        }

        sealed class Cloud
        {
            public RectTransform rt;
            public Image img;
            public Vector2 home, away;
            public float centre, size, phase;   // centre: 1 for the middle cloud, 0 at the edges
        }

        Canvas canvas;
        RectTransform root;
        Image fill;
        readonly List<Cloud> clouds = new List<Cloud>(16);
        CanvasGroup content;
        RectTransform contentRt;
        TextMeshProUGUI title, titleShadow, tip;
        readonly List<TextMeshProUGUI> titleRim = new List<TextMeshProUGUI>(4);
        bool loadingClosing;        // LoadingScreen announced Closing and hasn't finished yet
        RectTransform barFill;
        readonly List<Image> fruits = new List<Image>(5);
        Sprite[] cloudSprites;
        Vector2 builtFor;

        enum Phase { Clear, Opening, Covered, Closing }
        Phase phase = Phase.Clear;
        float phaseTime, phaseLength = 0.5f;
        float progress, shownProgress, clock;
        LoadingScreen hooked;
        CanvasGroup hiddenPanel;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
        }

        void OnEnable()
        {
            LoadingScreen.Opening += OnOpening;
            LoadingScreen.Closing += OnClosing;
        }

        void OnDisable()
        {
            LoadingScreen.Opening -= OnOpening;
            LoadingScreen.Closing -= OnClosing;
        }

        void OnDestroy()
        {
            if (hooked != null) hooked.onProgress.RemoveListener(OnProgress);
            if (Instance == this) Instance = null;
        }

        // ─────────────────────────────────────────────────────────── loading screen hooks

        void OnOpening(float seconds)
        {
            loadingClosing = false;
            if (!Enabled) return;
            Hook();
            Begin(Phase.Opening, Mathf.Max(0.35f, seconds));
        }

        void OnClosing(float seconds)
        {
            loadingClosing = true;
            if (!Enabled || phase == Phase.Clear) return;
            Begin(Phase.Closing, Mathf.Max(0.75f, seconds * 1.5f));
        }

        void OnProgress(float value) => progress = value;

        void Hook()
        {
            var ls = LoadingScreen.Current;
            if (ls == null) return;
            if (hooked != ls)
            {
                if (hooked != null) hooked.onProgress.RemoveListener(OnProgress);
                hooked = ls;
                ls.onProgress.AddListener(OnProgress);
                if (ls.label != null && ls.label.font != null)
                {
                    // shared font material only: an outline would clone it, and the clone keeps the
                    // old atlas texture when the dynamic font atlas grows (glyphs turn to fragments)
                    title.font = ls.label.font;
                    titleShadow.font = ls.label.font;
                    tip.font = ls.label.font;
                    foreach (var r in titleRim) r.font = ls.label.font;
                }
            }
            if (ls.panel != null)
            {
                hiddenPanel = ls.panel.GetComponent<CanvasGroup>();
                if (hiddenPanel == null) hiddenPanel = ls.panel.AddComponent<CanvasGroup>();
                hiddenPanel.alpha = 0f;
            }
        }

        void Begin(Phase next, float seconds)
        {
            // continue from wherever the clouds are now
            float c = Coverage();
            phase = next;
            phaseLength = seconds;
            phaseTime = next == Phase.Opening ? c * seconds : (1f - c) * seconds;
            canvas.enabled = true;
            if (next == Phase.Opening)
            {
                progress = shownProgress = 0f;
                for (int i = 0; i < fruits.Count; i++)
                {
                    fruits[i].sprite = FruitSprite(i);
                    fruits[i].enabled = fruits[i].sprite != null;
                }
            }
        }

        /// <summary>0 = clear sky, 1 = covered.</summary>
        float Coverage() => phase switch
        {
            Phase.Opening => Mathf.Clamp01(phaseTime / phaseLength),
            Phase.Covered => 1f,
            Phase.Closing => 1f - Mathf.Clamp01(phaseTime / phaseLength),
            _ => 0f
        };

        // ─────────────────────────────────────────────────────────── frame

        void Update()
        {
            var ls = LoadingScreen.Current;
            if (loadingClosing && (ls == null || !ls.IsOpen)) loadingClosing = false;
            // a loading screen that was already open when we booted: cover straight away
            if (Enabled && phase == Phase.Clear && ls != null && ls.IsOpen && !loadingClosing)
            {
                Hook();
                Begin(Phase.Opening, 0.35f);
            }
            if (phase == Phase.Clear) return;

            // loading happens while the game may be paused: unscaled time (fixed when frames are captured)
            float dt = Mathf.Min(Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime, 0.1f);
            clock += dt;
            phaseTime += dt;
            if (phase == Phase.Opening && phaseTime >= phaseLength) { phase = Phase.Covered; phaseTime = 0f; }
            if (phase == Phase.Closing && phaseTime >= phaseLength)
            {
                phase = Phase.Clear;
                canvas.enabled = false;
                return;
            }
            if (hiddenPanel != null) hiddenPanel.alpha = 0f;
            var size = root.rect.size;
            if ((size - builtFor).sqrMagnitude > 1f) Arrange(size);
            Animate(dt);
        }

        void Animate(float dt)
        {
            float t = clock;
            foreach (var c in clouds)
            {
                float k;
                if (phase == Phase.Opening)
                {
                    // edges arrive first, the middle last: the sky closes in
                    float u = Mathf.Clamp01((phaseTime - c.centre * 0.25f * phaseLength) / (phaseLength * 0.75f));
                    k = OutBack(u);
                }
                else if (phase == Phase.Closing)
                {
                    // the middle parts first
                    float u = Mathf.Clamp01((phaseTime - (1f - c.centre) * 0.2f * phaseLength) / (phaseLength * 0.8f));
                    k = 1f - u * u * u;
                }
                else k = 1f;
                var drift = new Vector2(Mathf.Sin(t * 0.5f + c.phase) * 14f, Mathf.Cos(t * 0.43f + c.phase * 1.7f) * 10f);
                c.rt.anchoredPosition = Vector2.LerpUnclamped(c.away, c.home, k) + drift * Mathf.Clamp01(k);
                float s = c.size * (0.92f + 0.08f * Mathf.Clamp01(k));
                c.rt.localScale = new Vector3(s, s, 1f);
            }
            float cover = Coverage();
            float fillA = phase == Phase.Closing ? Mathf.SmoothStep(0f, 1f, (cover - 0.55f) / 0.45f) : Mathf.SmoothStep(0f, 1f, (cover - 0.45f) / 0.55f);
            fill.color = new Color(1f, 1f, 1f, fillA);
            content.alpha = phase == Phase.Covered ? Mathf.MoveTowards(content.alpha, 1f, dt / 0.25f)
                          : phase == Phase.Closing ? Mathf.MoveTowards(content.alpha, 0f, dt / 0.15f)
                          : Mathf.SmoothStep(0f, 1f, (cover - 0.8f) / 0.2f);

            // hopping fruit: a travelling wave, squashed on landing
            for (int i = 0; i < fruits.Count; i++)
            {
                float ph = t * 5.2f - i * 0.75f;
                float hop = Mathf.Abs(Mathf.Sin(ph));
                var rt = fruits[i].rectTransform;
                rt.anchoredPosition = new Vector2((i - (fruits.Count - 1) * 0.5f) * 118f, 60f + hop * 46f);
                float squash = 1f - (1f - hop) * (1f - hop) * 0.18f;
                rt.localScale = new Vector3(2f - squash, squash, 1f);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Cos(ph) * 8f);
            }

            var ls = LoadingScreen.Current;
            string text = ls != null ? ls.CurrentTip : string.Empty;
            if (tip.text != text) tip.text = text;
            shownProgress = Mathf.MoveTowards(shownProgress, progress, dt * 2.5f);
            barFill.anchorMax = new Vector2(Mathf.Lerp(0.06f, 1f, shownProgress), 1f);
            title.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(t * 2.1f) * 0.025f);
            titleShadow.rectTransform.localScale = title.rectTransform.localScale;
            foreach (var r in titleRim) r.rectTransform.localScale = title.rectTransform.localScale;
        }

        static float OutBack(float x)
        {
            const float c1 = 1.25f, c3 = c1 + 1f;
            float a = x - 1f;
            return 1f + c3 * a * a * a + c1 * a * a;
        }

        Sprite FruitSprite(int i)
        {
            int id = i % 6 + 1;
            if (Gameplay.items != null && Gameplay.items.TryGetValue(id, out var item) && item != null && item.phases.Count > 0)
                return item.phases[0].icon;
            return null;
        }

        // ─────────────────────────────────────────────────────────── build

        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            canvas.enabled = false;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            root = (RectTransform)transform;

            fill = NewImage("Sky", root, GradientSprite());
            Stretch(fill.rectTransform);
            fill.raycastTarget = false;

            cloudSprites = Resources.LoadAll<Sprite>(FruitBackdrop.Folder + "Clouds");
            System.Array.Sort(cloudSprites, (a, b) => string.CompareOrdinal(a.name, b.name));
            var rng = new System.Random(20260927);
            for (int i = 0; i < 24 && cloudSprites.Length > 0; i++)
            {
                var img = NewImage("Cloud", root, cloudSprites[i % cloudSprites.Length]);
                img.SetNativeSize();
                img.raycastTarget = false;
                var c = new Cloud { rt = img.rectTransform, img = img, phase = (float)rng.NextDouble() * 6.28f };
                if (rng.NextDouble() < 0.5) c.rt.localRotation = Quaternion.Euler(0f, 180f, 0f);
                // lavender-tinged lower clouds, bright upper ones
                clouds.Add(c);
            }

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
            contentRt = (RectTransform)contentGo.transform;
            contentRt.SetParent(root, false);
            Stretch(contentRt);
            content = contentGo.GetComponent<CanvasGroup>();
            content.alpha = 0f;
            content.blocksRaycasts = false;

            titleShadow = NewText("Title Shadow", contentRt, "Fruit Blast", 132, new Color(0.35f, 0.12f, 0.2f, 0.35f));
            titleShadow.rectTransform.anchoredPosition = new Vector2(6f, 212f);
            foreach (var o in new[] { new Vector2(-4f, 0f), new Vector2(4f, 0f), new Vector2(0f, -4f), new Vector2(0f, 4f) })
            {
                var rim = NewText("Title Rim", contentRt, "Fruit Blast", 132, new Color32(122, 46, 24, 255));
                rim.rectTransform.anchoredPosition = new Vector2(0f, 222f) + o;
                rim.fontStyle = FontStyles.Bold;
                titleRim.Add(rim);
            }
            title = NewText("Title", contentRt, "Fruit Blast", 132, Color.white);
            title.rectTransform.anchoredPosition = new Vector2(0f, 222f);
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(new Color(1f, 0.96f, 0.45f), new Color(1f, 0.93f, 0.4f),
                                                     new Color(1f, 0.55f, 0.12f), new Color(1f, 0.5f, 0.1f));
            title.fontStyle = FontStyles.Bold;
            titleShadow.fontStyle = FontStyles.Bold;

            for (int i = 0; i < 5; i++)
            {
                var f = NewImage("Fruit", contentRt, null);
                f.rectTransform.sizeDelta = new Vector2(104f, 104f);
                f.preserveAspect = true;
                f.raycastTarget = false;
                fruits.Add(f);
            }

            tip = NewText("Tip", contentRt, "", 42, new Color(0.27f, 0.2f, 0.52f));
            tip.rectTransform.anchoredPosition = new Vector2(0f, -150f);
            tip.rectTransform.sizeDelta = new Vector2(880f, 220f);
            tip.textWrappingMode = TextWrappingModes.Normal;
            tip.fontStyle = FontStyles.Bold;

            var capsule = CapsuleSprite();
            var back = NewImage("Bar", contentRt, capsule);
            back.type = Image.Type.Sliced;
            back.color = new Color(0.45f, 0.4f, 0.75f, 0.45f);
            back.rectTransform.sizeDelta = new Vector2(620f, 40f);
            back.rectTransform.anchoredPosition = new Vector2(0f, -330f);
            var fillImg = NewImage("Fill", back.rectTransform, capsule);
            fillImg.type = Image.Type.Sliced;
            fillImg.color = new Color(1f, 0.72f, 0.2f);
            barFill = fillImg.rectTransform;
            barFill.anchorMin = new Vector2(0f, 0f);
            barFill.anchorMax = new Vector2(0.06f, 1f);
            barFill.offsetMin = new Vector2(4f, 4f);
            barFill.offsetMax = new Vector2(-4f, -4f);
        }

        /// <summary>Places the clouds so they overlap across the whole (current) screen.</summary>
        void Arrange(Vector2 size)
        {
            builtFor = size;
            var rng = new System.Random(7);
            int cols = 3;
            // rows sit on both edges too, so the corners are covered on any aspect
            int rows = Mathf.Min(clouds.Count / cols, Mathf.Max(5, Mathf.CeilToInt(size.y / 400f) + 1));
            float cellW = size.x / cols, cellH = size.y / (rows - 1);
            float diag = size.magnitude;
            int i = 0;
            for (int r = 0; r < rows && i < clouds.Count; r++)
                for (int col = 0; col < cols && i < clouds.Count; col++, i++)
                {
                    var c = clouds[i];
                    c.rt.gameObject.SetActive(true);
                    float x = -size.x * 0.5f + (col + 0.5f) * cellW + (r % 2 == 0 ? -0.18f : 0.18f) * cellW;
                    float y = -size.y * 0.5f + r * cellH;
                    c.home = new Vector2(x + ((float)rng.NextDouble() - 0.5f) * 60f, y + ((float)rng.NextDouble() - 0.5f) * 50f);
                    var dir = c.home.sqrMagnitude < 1f ? Vector2.up : c.home.normalized;
                    dir = (dir + new Vector2(0f, (float)rng.NextDouble() * 0.3f - 0.15f)).normalized;
                    c.away = c.home + dir * diag * 0.75f;
                    // cover a cell and a half, whatever the aspect
                    var nat = c.rt.sizeDelta;
                    c.size = Mathf.Max(cellW * 1.55f / nat.x, cellH * 1.9f / nat.y);
                    c.centre = Mathf.Clamp01(1f - c.home.magnitude / (diag * 0.5f) + ((float)rng.NextDouble() - 0.5f) * 0.1f);
                    c.img.color = Color.Lerp(new Color(0.9f, 0.9f, 1f), Color.white, (float)r / Mathf.Max(1, rows - 1));
                    // upper rows behind, so every cloud's puffy top hides the flat base above it
                    c.rt.SetSiblingIndex(1 + (rows - 1 - r) * cols + col);
                    c.rt.localRotation = Quaternion.Euler(0f, c.rt.localEulerAngles.y, ((float)rng.NextDouble() - 0.5f) * 8f);
                }
            for (; i < clouds.Count; i++) clouds[i].rt.gameObject.SetActive(false);
        }

        // ─────────────────────────────────────────────────────────── helpers

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static Image NewImage(string name, Transform parent, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            return img;
        }

        TextMeshProUGUI NewText(string name, Transform parent, string text, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.rectTransform.sizeDelta = new Vector2(1000f, 180f);
            return t;
        }

        static Sprite GradientSprite()
        {
            var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var top = new Color(0.72f, 0.88f, 1f);
            var mid = new Color(0.98f, 0.98f, 1f);
            var bottom = new Color(0.86f, 0.84f, 0.98f);
            for (int y = 0; y < 64; y++)
            {
                float v = y / 63f;
                tex.SetPixel(0, y, v > 0.5f ? Color.Lerp(mid, top, (v - 0.5f) * 2f) : Color.Lerp(bottom, mid, v * 2f));
            }
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        static Sprite CapsuleSprite()
        {
            const int w = 64, h = 32, r = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, w - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, r)) - (r - 0.5f);
                    float a = Mathf.Clamp01(0.5f - d);
                    float shade = 1f - 0.18f * (1f - y / (float)h);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }
    }
}
