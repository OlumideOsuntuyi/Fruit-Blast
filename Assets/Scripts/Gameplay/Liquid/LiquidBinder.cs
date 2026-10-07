using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// Shows the liquid of Liquid-mode levels without any scene wiring. Booted at runtime; it finds the
    /// <see cref="LevelModeRunner"/> (which may itself be a runtime-created object that Find* calls
    /// skip), creates one <see cref="LiquidRenderer"/> the first time a liquid level starts, hands it
    /// <c>Resources/Liquid/FluidSettings</c> and binds it to the level's <see cref="LiquidSystem"/>.
    /// <para>
    /// The renderer stays up after the level ends (under the result panel) and is hidden as soon as the
    /// board leaves the screen: a new level starts, the board is cleared or its screen is closed. It
    /// never lingers over a menu.
    /// </para>
    /// </summary>
    [AddComponentMenu("")]
    public sealed class LiquidBinder : MonoBehaviour
    {
        /// <summary>Resources path of the shared <see cref="FluidSettings"/> asset.</summary>
        public const string SettingsPath = "Liquid/FluidSettings";

        public static LiquidBinder Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Liquid Binder") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<LiquidBinder>();
        }

        LiquidRenderer fluid;
        FluidSettings settings;
        LevelModeRunner runner;

        // The level the renderer is bound to. MatchBoard.Instance creates a board when none exists, so it
        // is only read when a level is running and remembered here; the rest of the time these are used.
        MatchBoard match;
        BoardGraphic boardBG;
        GameData boundLevel;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            Unhook();
            if (fluid != null) Destroy(fluid.gameObject);
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var current = LevelModeRunner.Instance;
            if (current != runner)
            {
                Unhook();
                Hook(current);
            }

            if (fluid != null && fluid.IsBound && !LevelOnScreen())
                fluid.Unbind();
        }

        // ── Runner hooks ─────────────────────────────────────────────────────────
        void Hook(LevelModeRunner target)
        {
            runner = target;
            if (runner == null) return;

            runner.LiquidReady += OnLiquidReady;
            runner.LiquidEnded += OnLiquidEnded;
            runner.GravityShifted += OnGravityShifted;

            // a liquid level is already running (the runner was found late): bind to it now
            if (runner.ActiveLiquid != null && MatchBoard.Instance != null)
            {
                var info = MatchBoard.Instance._info;
                if (info != null) OnLiquidReady(runner.ActiveLiquid, info.size, info.data.gravity);
            }
        }

        void Unhook()
        {
            if (runner != null)
            {
                runner.LiquidReady -= OnLiquidReady;
                runner.LiquidEnded -= OnLiquidEnded;
                runner.GravityShifted -= OnGravityShifted;
            }
            runner = null;
        }

        void OnLiquidReady(LiquidSystem system, Vector2Int size, LevelInfo.Gravity gravity)
        {
            var mb = MatchBoard.Instance;   // a level is starting, so the board exists
            if (mb == null || system == null) return;

            match = mb;
            boundLevel = mb._info;
            boardBG = mb.UI != null ? mb.UI.boardBG : null;

            var view = EnsureRenderer();
            view.gameObject.layer = boardBG != null ? boardBG.gameObject.layer : 0;
            view.board = boardBG;
            view.ApplySettings(LoadSettings());
            view.Bind(system, size, gravity, ResolveFlavour(boundLevel.data));
        }

        void OnLiquidEnded()
        {
            // keep the juice on screen under the result panel; it goes when the board does
            if (fluid != null && fluid.IsBound && !LevelOnScreen())
                fluid.Unbind();
        }

        void OnGravityShifted(LevelInfo.Gravity gravity)
        {
            if (fluid != null) fluid.SetGravity(gravity);
        }

        // ── Renderer ─────────────────────────────────────────────────────────────
        LiquidRenderer EnsureRenderer()
        {
            if (fluid != null) return fluid;
            var go = new GameObject("Liquid Renderer") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            fluid = go.AddComponent<LiquidRenderer>();   // builds its quad, then hides until bound
            return fluid;
        }

        FluidSettings LoadSettings()
        {
            if (settings != null) return settings;
            settings = Resources.Load<FluidSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<FluidSettings>();
                settings.name = "Fluid Settings (built-in)";
                settings.hideFlags = HideFlags.DontSave;
                settings.shader = Shader.Find(FluidSettings.ShaderName);
                Debug.LogWarning("[Liquid] Resources/" + SettingsPath + " is missing, using the built-in juice look. " +
                                 "Run Tools > Fruit Blast > Liquid > Create Fluid Settings.");
            }
            return settings;
        }

        /// <summary>The level's flavour, or a stable pick by level index when it names none.</summary>
        static int ResolveFlavour(LevelInfo level)
        {
            if (level.liquidFlavour > 0) return Mathf.Min(level.liquidFlavour, FluidSettings.FlavourCount);
            return 1 + (Mathf.Abs(level.level) * 7 + 3) % FluidSettings.FlavourCount;
        }

        // True while the level the renderer is bound to is still what the player sees.
        bool LevelOnScreen()
        {
            if (match == null || boardBG == null) return false;          // destroyed with its scene
            if (!boardBG.isActiveAndEnabled) return false;               // the game screen was closed
            if (boardBG.BoardWidthPx <= 0) return false;                 // the board was cleared (back to the menu)
            var info = match._info;
            if (info == null || info != boundLevel) return false;        // a different level took over
            return info.state != GameData.GameState.begin && info.state != GameData.GameState.beginning;
        }
    }
}
