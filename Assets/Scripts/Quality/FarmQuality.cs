using System;

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FruitBlast.Quality
{
    /// <summary>
    /// Game-wide picture quality. One of four presets (<see cref="QualityTier"/>) chosen by the player
    /// or by Auto, plus per-feature switches the player can flip on top of the preset. Systems read
    /// <see cref="Current"/> (the resolved profile) and listen to <see cref="Changed"/>.
    /// <para>
    /// Auto picks a starting tier from the device, then <see cref="QualityGovernor"/> moves it: a slow
    /// 90th-percentile frame time for a few seconds drops a tier, a long stretch of headroom raises it.
    /// Tier changes never land in the middle of a cascade.
    /// </para>
    /// <para>
    /// Accessibility (calm motion, reduced flashing) is separate and always wins: see
    /// <see cref="CalmMotion"/> and <see cref="ReduceFlashing"/>.
    /// </para>
    /// Shaders read globals whose zero value means "full", so materials look right in the editor
    /// before this class has run: <c>_FB_BackdropStill</c>, <c>_FB_IdleReduce</c>,
    /// <c>_FB_EdgeStill</c> and <c>_FB_LiquidReduce</c>.
    /// </summary>
    public static class FarmQuality
    {
        const string K_Auto = "Quality_Auto";
        const string K_Tier = "Quality_Tier";
        const string K_Juice = "Quality_Juice";
        const string K_Backgrounds = "Quality_Backgrounds";
        const string K_Shake = "Quality_Shake";
        const string K_Tilt = "Quality_Tilt";
        const string K_Fps = "Quality_Fps";
        const string K_Flashing = "Quality_ReduceFlashing";
        const string K_Calm = "Farm_ReduceMotion";   // shared with FarmPrefs.ReduceMotion

        static readonly int ID_BackdropStill = Shader.PropertyToID("_FB_BackdropStill");
        static readonly int ID_IdleReduce = Shader.PropertyToID("_FB_IdleReduce");
        static readonly int ID_EdgeStill = Shader.PropertyToID("_FB_EdgeStill");
        static readonly int ID_LiquidReduce = Shader.PropertyToID("_FB_LiquidReduce");

        static QualityProfiles s_Profiles;
        static QualityProfile s_Current;
        static QualityTier s_Tier;
        static QualityTier s_Ceiling;
        static bool s_Booted;
        static bool s_Applying;

        /// <summary>Raised after <see cref="Current"/> changed (tier, auto step or a player switch).</summary>
        public static event Action Changed;

        /// <summary>The tier in use (for Auto, the governor's current pick).</summary>
        public static QualityTier Tier { get { Boot(); return s_Tier; } }

        /// <summary>The highest tier Auto will climb to on this device.</summary>
        public static QualityTier DeviceCeiling { get { Boot(); return s_Ceiling; } }

        /// <summary>The profile after player switches and accessibility have been applied.</summary>
        public static QualityProfile Current { get { Boot(); return s_Current; } }

        public static QualityProfiles Profiles
        {
            get
            {
                if (s_Profiles == null)
                {
                    s_Profiles = Resources.Load<QualityProfiles>(QualityProfiles.ResourcePath);
                    if (s_Profiles == null)
                    {
                        s_Profiles = ScriptableObject.CreateInstance<QualityProfiles>();
                        s_Profiles.name = "QualityProfiles (default)";
                        s_Profiles.hideFlags = HideFlags.DontSave;
                    }
                }
                return s_Profiles;
            }
        }

        // ── Player settings ───────────────────────────────────────────────────

        /// <summary>Let the game pick and adjust the tier (default on).</summary>
        public static bool Auto
        {
            get => PlayerPrefs.GetInt(K_Auto, 1) == 1;
            set { PlayerPrefs.SetInt(K_Auto, value ? 1 : 0); if (value) s_Tier = Start(); Refresh(); }
        }

        /// <summary>The tier picked by hand (used when <see cref="Auto"/> is off).</summary>
        public static QualityTier ManualTier
        {
            get => (QualityTier)Mathf.Clamp(PlayerPrefs.GetInt(K_Tier, (int)QualityTier.Balanced), 0, 3);
            set { PlayerPrefs.SetInt(K_Tier, (int)value); PlayerPrefs.SetInt(K_Auto, 0); s_Tier = value; Refresh(); }
        }

        /// <summary>Juice, splashes, stains and poured transitions. Off keeps flat fills and fades.</summary>
        public static bool JuiceEffects { get => Get(K_Juice, true); set => Set(K_Juice, value); }

        /// <summary>Swaying plants, critters and parallax behind the board.</summary>
        public static bool MovingBackgrounds { get => Get(K_Backgrounds, true); set => Set(K_Backgrounds, value); }

        /// <summary>Camera shake on big specials.</summary>
        public static bool ScreenShake { get => Get(K_Shake, true); set => Set(K_Shake, value); }

        /// <summary>Tilting the phone sloshes liquids and drifts the backdrop (default off).</summary>
        public static bool TiltEffects { get => Get(K_Tilt, false); set => Set(K_Tilt, value); }

        /// <summary>Player frame-rate cap: 0 follows the tier, else 30, 60 or 120.</summary>
        public static int FrameRateChoice
        {
            get => PlayerPrefs.GetInt(K_Fps, 0);
            set { PlayerPrefs.SetInt(K_Fps, value); Refresh(); }
        }

        /// <summary>Accessibility: no boil, no swinging, no shake, gentle fades. Always wins.</summary>
        public static bool CalmMotion { get => Get(K_Calm, false); set => Set(K_Calm, value); }

        /// <summary>Accessibility: softer, fewer full-screen flashes.</summary>
        public static bool ReduceFlashing { get => Get(K_Flashing, false); set => Set(K_Flashing, value); }

        static bool Get(string k, bool def) => PlayerPrefs.GetInt(k, def ? 1 : 0) == 1;

        static void Set(string k, bool v)
        {
            PlayerPrefs.SetInt(k, v ? 1 : 0);
            Refresh();
        }

        // ── Convenience reads for consumers ───────────────────────────────────

        /// <summary>Should springs, swings and slosh run?</summary>
        public static bool Physics => Current.physics > 0;
        /// <summary>Should the device accelerometer drive liquids and parallax?</summary>
        public static bool Tilt => Current.physics >= 2 && TiltEffects;
        /// <summary>Liquid detail level, 0..3.</summary>
        public static int Liquid => Current.liquid;
        /// <summary>FruitFX particle multiplier.</summary>
        public static float Particles => Current.particles;

        // ── Boot and apply ────────────────────────────────────────────────────

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void BootOnLoad()
        {
            s_Booted = false;
            Boot();
            QualityGovernor.Ensure();
        }

        static void Boot()
        {
            if (s_Booted) return;
            s_Booted = true;
            s_Ceiling = DetectCeiling();
            s_Tier = Auto ? Start() : ManualTier;
            Resolve();
            Push();
        }

        /// <summary>Where Auto starts: the device ceiling, but never below Balanced on an unknown device.</summary>
        static QualityTier Start()
        {
            var t = s_Ceiling;
            return t > QualityTier.Juicy ? QualityTier.Juicy : t;
        }

        /// <summary>
        /// A conservative guess from memory, cores, GPU and screen. The same thresholds as the old
        /// FruitFX Auto (under 3 GB or 4 cores is light, under 5.5 GB is medium), one step richer
        /// on high-end GPUs. Unknown devices get Balanced at least.
        /// </summary>
        static QualityTier DetectCeiling()
        {
            if (Application.isEditor) return QualityTier.Max;
            int mem = SystemInfo.systemMemorySize;
            int cores = SystemInfo.processorCount;
            int gpuMem = SystemInfo.graphicsMemorySize;
            string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
            bool weakGpu = gpu.Contains("mali-4") || gpu.Contains("mali-t") || gpu.Contains("adreno (tm) 3") ||
                           gpu.Contains("adreno (tm) 4") || gpu.Contains("powervr sgx") || gpu.Contains("powervr ge");
            bool strongGpu = gpu.Contains("apple") || gpu.Contains("adreno (tm) 7") || gpu.Contains("mali-g7") ||
                             gpu.Contains("mali-g6") || gpu.Contains("immortalis") || gpu.Contains("xclipse") ||
                             SystemInfo.deviceType == DeviceType.Desktop;
            if (mem <= 0) return QualityTier.Balanced;
            if (weakGpu || mem < 3000 || cores <= 4) return QualityTier.Balanced;   // Balanced floor; the governor can still drop to Saver
            if (mem < 5500) return strongGpu ? QualityTier.Juicy : QualityTier.Balanced;
            return strongGpu || gpuMem >= 2048 ? QualityTier.Max : QualityTier.Juicy;
        }

        /// <summary>Called by the governor. Returns false when already at the edge.</summary>
        internal static bool Step(int dir)
        {
            if (!Auto) return false;
            int t = Mathf.Clamp((int)s_Tier + dir, 0, (int)s_Ceiling);
            if (t == (int)s_Tier) return false;
            s_Tier = (QualityTier)t;
            Refresh();
            return true;
        }

        /// <summary>Re-resolves the profile and tells every listener. Safe to call often.</summary>
        public static void Refresh()
        {
            if (!s_Booted) { Boot(); return; }
            if (s_Applying) return;
            s_Applying = true;
            try
            {
                if (!Auto) s_Tier = ManualTier;
                Resolve();
                Push();
                Changed?.Invoke();
            }
            finally { s_Applying = false; }
        }

        static void Resolve()
        {
            var p = Profiles.For(s_Tier).Clone();
            if (!JuiceEffects) { p.liquid = 0; p.juicePour = 0; p.particles = Mathf.Min(p.particles, 0.6f); }
            if (!MovingBackgrounds) p.backdrop = 0;
            if (p.physics >= 2 && !TiltEffects) p.physics = 1;
            if (p.backdrop >= 2 && !TiltEffects) p.backdrop = 1;
            int fps = FrameRateChoice;
            if (fps > 0) p.frameRate = fps;
            if (p.frameRate > 60 && !Supports120()) p.frameRate = 60;
            if (CalmMotion)
            {
                p.paperEdges = Mathf.Min(p.paperEdges, 1);
                p.physics = 0;
                p.backdrop = 0;
                p.pieceIdle = Mathf.Min(p.pieceIdle, 1);
                if (p.juicePour > 1) p.juicePour = 1;
            }
            s_Current = p;
        }

        static bool Supports120()
        {
            var r = Screen.currentResolution.refreshRateRatio;
            return r.denominator > 0 && r.value >= 119.0;
        }

        /// <summary>True when the camera should shake (player switch and calm motion both allow it).</summary>
        public static bool ShakeAllowed => ScreenShake && !CalmMotion;

        static void Push()
        {
            var p = s_Current;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = p.frameRate;
            Shader.SetGlobalFloat(ID_BackdropStill, p.backdrop == 0 ? 1f : 0f);
            Shader.SetGlobalFloat(ID_IdleReduce, 3 - p.pieceIdle);
            Shader.SetGlobalFloat(ID_EdgeStill, p.paperEdges >= 2 ? 0f : 1f);
            Shader.SetGlobalFloat(ID_LiquidReduce, 3 - p.liquid);
#if !UNITY_EDITOR
            // Only in players: in the editor this would write into the pipeline asset on disk.
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                urp.renderScale = p.renderScale;
#endif
            ApplyBloom(p.bloom && !ReduceFlashing);
        }

        static void ApplyBloom(bool on)
        {
            // Play mode only, and on the volume's own runtime copy, so the profile asset is never edited.
            if (!Application.isPlaying) return;
            foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (v.sharedProfile == null || !v.sharedProfile.Has<Bloom>()) continue;
                var profile = v.profile;
                if (profile != null && profile.TryGet<Bloom>(out var bloom))
                    bloom.active = on;
            }
        }
    }
}
