using System.Collections;
using System.Collections.Generic;

using FruitBlast.Audio;
using FruitBlast.Characters;

using LostOasis;
using LostOasis.SDF;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// The farm UI: one overlay canvas holding the map, the in-level HUD, the popups, the board-reset
    /// banner and toasts. It boots itself in the main scene, hides the legacy menu canvas and drives
    /// the existing game flow (<see cref="Gameplay.OnClickPlay"/>, <see cref="MatchBoard.OnPause"/>,
    /// <see cref="MatchBoard.OnGoToMainMenu"/>) - the board engine, saves and economy are unchanged.
    /// Set <see cref="Enabled"/> false before the scene loads to get the old UI back.
    /// </summary>
    [DefaultExecutionOrder(20)]
    [AddComponentMenu("")]
    public sealed class FarmUiRoot : MonoBehaviour
    {
        public static bool Enabled = true;
        public static FarmUiRoot Instance { get; private set; }

        /// <summary>Reference resolution (portrait). Width is matched, so layouts never overflow sideways.</summary>
        public static readonly Vector2 Reference = new Vector2(1080f, 1920f);

        public enum Mode { Map, Game }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Enabled || Instance != null) return;
            // only the game scene: it has the board (the level creator scene doesn't)
            if (Object.FindAnyObjectByType<MatchBoard>() == null) return;
            var go = new GameObject("Farm UI") { hideFlags = HideFlags.DontSave };
            go.AddComponent<FarmUiRoot>();
        }

        public Canvas Canvas { get; private set; }
        public RectTransform Safe { get; private set; }
        public Mode Current { get; private set; } = Mode.Map;

        /// <summary>
        /// True while the level's board is on screen, including the results after it ends (the game
        /// state is already <c>none</c> by then). Board-side visuals stay up until the map returns.
        /// </summary>
        public static bool BoardOnScreen => Instance != null && Instance.Current == Mode.Game;

        public MapScreen Map { get; private set; }
        public HudScreen Hud { get; private set; }
        public LevelStartPopup LevelStart { get; private set; }
        public PausePopup Pause { get; private set; }
        public ResultsPopup Results { get; private set; }
        public SettingsPopup Settings { get; private set; }
        public FriendsPopup Friends { get; private set; }
        public ShopPopup Shop { get; private set; }
        public AreaCompletePopup AreaComplete { get; private set; }
        public BoardResetBanner Banner { get; private set; }
        public JuicePour Pour { get; private set; }
        public FarmToasts Toasts { get; private set; }

        RectTransform screens, popups, overlay;
        readonly List<FarmPopup> allPopups = new List<FarmPopup>();
        Canvas legacyCanvas;
        GraphicRaycaster legacyRaycaster;
        Rect lastSafe;
        Vector2Int lastScreen;
        int coinsAtStart;
        int playingLevel = -1;
        UiHitArea blocker;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildCanvas();
            BuildAll(this, screens, popups, overlay);
        }

        void OnEnable()
        {
            GameEvents.LevelStarted += OnLevelStarted;
            GameEvents.GameOver += OnGameOver;
        }

        void OnDisable()
        {
            GameEvents.LevelStarted -= OnLevelStarted;
            GameEvents.GameOver -= OnGameOver;
        }

        void OnDestroy()
        {
            SetLegacyVisible(true);
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            HideLegacy();
            ShowMap(false);
        }

        // ── Building ──────────────────────────────────────────────────────────

        void BuildCanvas()
        {
            gameObject.layer = 5;
            Canvas = gameObject.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 100;   // above the old menu canvas, under the cloud loading screen
            Canvas.additionalShaderChannels |= SDFGraphic.RequiredChannels;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            gameObject.AddComponent<GraphicRaycaster>();

            var root = (RectTransform)transform;
            Safe = FarmUi.Rect(root, "Safe Area");
            FarmUi.Stretch(Safe);
            screens = FarmUi.Stretch(FarmUi.Rect(Safe, "Screens"));
            popups = FarmUi.Stretch(FarmUi.Rect(Safe, "Popups"));
            overlay = FarmUi.Stretch(FarmUi.Rect(Safe, "Overlay"));

            var block = FarmUi.Rect(root, "Input Blocker");
            FarmUi.Stretch(block);
            blocker = block.gameObject.AddComponent<UiHitArea>();
            blocker.enabled = false;
            ApplySafeArea();
        }

        /// <summary>
        /// Builds every screen and popup under the given parents. Also used by the editor to bake the
        /// SDF looks into the material library (so the shader variants survive a player build).
        /// </summary>
        public static void BuildAll(FarmUiRoot root, RectTransform screens, RectTransform popups, RectTransform overlay)
        {
            var map = Make<MapScreen>(screens, "Map");
            map.Build(root);
            var hud = Make<HudScreen>(screens, "HUD");
            hud.Build(root);
            var banner = Make<BoardResetBanner>(overlay, "Board Reset Banner");
            banner.Build(root);
            var toasts = Make<FarmToasts>(overlay, "Toasts");
            toasts.Build(root);
            var pour = Make<JuicePour>(overlay, "Juice Pour");
            pour.Build(root);

            var levelStart = MakePopup<LevelStartPopup>(root, popups, "Level Start");
            var pause = MakePopup<PausePopup>(root, popups, "Pause");
            var results = MakePopup<ResultsPopup>(root, popups, "Results");
            var settings = MakePopup<SettingsPopup>(root, popups, "Settings");
            var friends = MakePopup<FriendsPopup>(root, popups, "Friends");
            var shop = MakePopup<ShopPopup>(root, popups, "Shop");
            var area = MakePopup<AreaCompletePopup>(root, popups, "Area Complete");

            if (root == null) return;
            root.Map = map;
            root.Hud = hud;
            root.Banner = banner;
            root.Toasts = toasts;
            root.Pour = pour;
            root.LevelStart = levelStart;
            root.Pause = pause;
            root.Results = results;
            root.Settings = settings;
            root.Friends = friends;
            root.Shop = shop;
            root.AreaComplete = area;
            root.allPopups.AddRange(new FarmPopup[] { levelStart, pause, results, settings, friends, shop, area });
        }

        static TC Make<TC>(RectTransform parent, string name) where TC : Component
        {
            var rt = FarmUi.Rect(parent, name);
            FarmUi.Stretch(rt);
            return rt.gameObject.AddComponent<TC>();
        }

        static TC MakePopup<TC>(FarmUiRoot root, RectTransform parent, string name) where TC : FarmPopup
        {
            var p = Make<TC>(parent, name);
            p.Build(root);
            return p;
        }

        void ApplySafeArea()
        {
            var sa = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (sa == lastSafe && size == lastScreen) return;
            lastSafe = sa;
            lastScreen = size;
            if (size.x <= 0 || size.y <= 0) return;
            Safe.anchorMin = new Vector2(sa.xMin / size.x, sa.yMin / size.y);
            Safe.anchorMax = new Vector2(sa.xMax / size.x, sa.yMax / size.y);
            Safe.offsetMin = Safe.offsetMax = Vector2.zero;
        }

        // ── Legacy UI ─────────────────────────────────────────────────────────

        void HideLegacy()
        {
            foreach (var control in Object.FindObjectsByType<ScreenControl>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (control.label != "Main") continue;
                legacyCanvas = control.GetComponentInParent<Canvas>(true);
                if (legacyCanvas != null) legacyCanvas = legacyCanvas.rootCanvas;
                break;
            }
            if (legacyCanvas != null) legacyRaycaster = legacyCanvas.GetComponent<GraphicRaycaster>();
            SetLegacyVisible(false);
            // the old list builds a button per level; the map replaces it
            if (LevelSelector.Instance != null) LevelSelector.Instance.OnClose();
        }

        void SetLegacyVisible(bool visible)
        {
            if (legacyCanvas != null) legacyCanvas.enabled = visible;
            if (legacyRaycaster != null) legacyRaycaster.enabled = visible;
        }

        // ── Flow ──────────────────────────────────────────────────────────────

        void Update()
        {
            ApplySafeArea();
            var ls = LoadingScreen.Current;
            blocker.enabled = ls != null && ls.IsOpen;
            if (Input.GetKeyDown(KeyCode.Escape)) OnBack();
        }

        /// <summary>Android back / Escape: close the top popup, else pause the level.</summary>
        void OnBack()
        {
            for (int i = popups.childCount - 1; i >= 0; i--)
            {
                var p = popups.GetChild(i).GetComponent<FarmPopup>();
                if (p != null && p.IsOpen)
                {
                    p.Back();
                    return;
                }
            }
            if (Current == Mode.Game) OpenPause();
        }

        public bool AnyPopupOpen
        {
            get
            {
                foreach (var p in allPopups)
                    if (p.IsOpen) return true;
                return false;
            }
        }

        void CloseAllPopups()
        {
            foreach (var p in allPopups)
                if (p.IsOpen) p.Close();
        }

        public void ShowMap(bool celebrate = true)
        {
            Current = Mode.Map;
            Hud.Hide();
            Map.Show();
            if (Sfx.CurrentMusic != Cue.MusicMenu) Sfx.PlayMusic(Cue.MusicMenu);
            if (celebrate) StartCoroutine(CheckAreaUnlock());
        }

        IEnumerator CheckAreaUnlock()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            int area = FarmProgress.CurrentArea;
            if (area > FarmPrefs.SeenAreas && !AnyPopupOpen)
            {
                FarmPrefs.SeenAreas = area;
                FarmPrefs.Save();
                AreaComplete.Show(area - 1);
            }
        }

        /// <summary>Opens the level start popup (map node or Play button).</summary>
        public void OpenLevel(int level)
        {
            if (!FarmProgress.IsUnlocked(level))
            {
                Sfx.Play(Cue.UiLocked);
                Toasts.Show("Beat the level before it to open this one!", FarmIcon.Lock);
                return;
            }
            LevelStart.Show(level);
        }

        /// <summary>Starts a level (costs a life; refunded on a win by the existing economy).</summary>
        public void PlayLevel(int level)
        {
            var player = FruitBlast.Player.Player.Instance;
            if (player == null || Gameplay.Instance == null || LevelSelector.Instance == null) return;
            if (player.Hearts() <= 0)
            {
                Sfx.Play(Cue.UiLocked);
                Shop.Open();
                return;
            }
            if (Gameplay.Instance.isPlaying) return;
            if (FarmTheme.Active.IsStand && Pour != null && !Pour.Busy)
            {
                // the juice pour covers the switch from the map (or the results) to the board
                var brand = FarmBrands.For(FarmProgress.AreaOf(level));
                Pour.Pour(brand, $"Level {level + 1}", () => StartLevel(level, player));
                return;
            }
            StartLevel(level, player);
        }

        void StartLevel(int level, FruitBlast.Player.Player player)
        {
            if (player == null || Gameplay.Instance == null || LevelSelector.Instance == null || Gameplay.Instance.isPlaying) return;
            CloseAllPopups();
            playingLevel = level;
            coinsAtStart = player.Coins();
            FarmPrefs.LastArea = FarmProgress.AreaOf(level);
            LevelSelector.Instance.currentLevel = level;
            // a finished board is still on screen after a result: clear it before the next one
            if (Current == Mode.Game && MatchBoard.Instance != null) MatchBoard.Instance.OnGoToMainMenu();
            Gameplay.Instance.OnClickPlay();
        }

        void OnLevelStarted(GameData data)
        {
            Current = Mode.Game;
            CloseAllPopups();
            Map.Hide();
            Hud.Show(data);
        }

        void OnGameOver(GameOverInfo info)
        {
            if (info.fromExpiredResume) return;
            FarmProgress.Record(info.level, info.won, info.stars);
            var player = FruitBlast.Player.Player.Instance;
            int coins = player != null ? Mathf.Max(0, player.Coins() - coinsAtStart) : 0;
            StartCoroutine(ShowResultsAfter(info, coins, info.won ? 1.1f : 0.6f));
        }

        IEnumerator ShowResultsAfter(GameOverInfo info, int coins, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (Pause.IsOpen) Pause.Close();
            Results.Show(info, coins);
        }

        public void OpenPause()
        {
            var board = MatchBoard.Instance;
            if (board == null || board._info == null || Pause.IsOpen) return;
            if (board._info.state == GameData.GameState.running && !board.IsResettingBoard) board.OnPause();
            if (board._info.state == GameData.GameState.paused) Pause.Open();
        }

        public void ResumeLevel()
        {
            var board = MatchBoard.Instance;
            if (board != null && board._info != null && board._info.state == GameData.GameState.paused) board.OnPause();
        }

        /// <summary>Leaves the level (from pause or results) and returns to the map.</summary>
        public void QuitToMap()
        {
            CloseAllPopups();
            var board = MatchBoard.Instance;
            if (board != null) board.OnGoToMainMenu();
            playingLevel = -1;
            ShowMap();
        }

        /// <summary>The next level after a win, or the same one to retry.</summary>
        public void Replay(bool next)
        {
            int level = playingLevel >= 0 ? playingLevel : LevelSelector.Instance.currentLevel;
            if (next) level = Mathf.Min(level + 1, FarmProgress.LevelCount - 1);
            if (next && FarmProgress.AreaOf(level) != FarmProgress.AreaOf(level - 1))
            {
                // crossing into a new area: go back to the map for the celebration
                QuitToMap();
                return;
            }
            PlayLevel(level);
        }

        /// <summary>The friend travelling with the player right now.</summary>
        public FarmCharacter Companion => CharacterRoster.Companion(FarmPrefs.Companion, FarmProgress.CurrentArea);
    }
}
