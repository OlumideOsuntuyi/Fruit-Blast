using Unity.Profiling;

using UnityEngine;
using UnityEngine.SceneManagement;

namespace FruitBlast.Quality
{
    /// <summary>
    /// Moves the Auto tier with the frame time. Keeps the last ~2 s of frame times, and every half
    /// second compares their 90th percentile with the target frame time: over
    /// <see cref="QualityProfiles.slowFactor"/> for <see cref="QualityProfiles.dropAfter"/> seconds
    /// drops a tier; under <see cref="QualityProfiles.headroomFactor"/> for
    /// <see cref="QualityProfiles.raiseAfter"/> seconds raises one (up to the device ceiling).
    /// <para>
    /// Never changes tier within 1.5 s of a pop (mid-cascade), in the first seconds after a scene
    /// load, or while the app is in the background. A low, discharging battery caps Auto at Balanced.
    /// </para>
    /// Set <see cref="ShowOverlay"/> (or press F9 in the editor) for a small readout of tier, frame
    /// time and draw calls.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class QualityGovernor : MonoBehaviour
    {
        public static QualityGovernor Instance { get; private set; }

        /// <summary>Draws the tier / frame time / draw-call readout in the top-left corner.</summary>
        public static bool ShowOverlay;

        const int Window = 128;
        readonly float[] samples = new float[Window];
        readonly float[] sorted = new float[Window];
        int count, head;
        float slowFor, headroomFor, evalTimer, holdUntil;
        float lastP90;
        ProfilerRecorder drawCalls, batches;

        internal static void Ensure()
        {
            if (Instance != null) return;
            var go = new GameObject("[Quality]") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<QualityGovernor>();
        }

        void Awake()
        {
            Instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
            CellSlotItem.AnyPopped += OnPop;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            CellSlotItem.AnyPopped -= OnPop;
            drawCalls.Dispose();
            batches.Dispose();
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            holdUntil = Time.realtimeSinceStartup + 5f;
            FarmQuality.Refresh();   // volumes exist now: bloom and friends can be applied
        }

        void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            holdUntil = Time.realtimeSinceStartup + 5f;
            Reset();
            FarmQuality.Refresh();
        }

        void OnPop(PopContext _) => holdUntil = Mathf.Max(holdUntil, Time.realtimeSinceStartup + 1.5f);

        void OnApplicationPause(bool paused)
        {
            if (!paused) { holdUntil = Time.realtimeSinceStartup + 3f; Reset(); }
        }

        void Reset()
        {
            count = head = 0;
            slowFor = headroomFor = 0f;
        }

        void Update()
        {
#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.F9)) ShowOverlay = !ShowOverlay;
#endif
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.25f) return;   // hitches from loading or focus changes are not the tier's fault
            samples[head] = dt;
            head = (head + 1) % Window;
            if (count < Window) count++;

            evalTimer += dt;
            if (evalTimer < 0.5f) return;
            float step = evalTimer;
            evalTimer = 0f;
            if (count < Window / 2) return;

            lastP90 = Percentile90();
            if (!FarmQuality.Auto) { slowFor = headroomFor = 0f; return; }

            var cfg = FarmQuality.Profiles;
            float target = 1f / Mathf.Max(15, FarmQuality.Current.frameRate);
            if (lastP90 > target * cfg.slowFactor) { slowFor += step; headroomFor = 0f; }
            else if (lastP90 < target * cfg.headroomFactor) { headroomFor += step; slowFor = 0f; }
            else { slowFor = Mathf.Max(0f, slowFor - step); headroomFor = 0f; }

            if (Time.realtimeSinceStartup < holdUntil) return;

            if (LowBattery() && FarmQuality.Tier > QualityTier.Balanced)
            {
                FarmQuality.Step(-1);
                Reset();
                return;
            }
            if (slowFor >= cfg.dropAfter)
            {
                if (FarmQuality.Step(-1)) Debug.Log("[Quality] Auto dropped to " + FarmQuality.Tier + " (p90 " + (lastP90 * 1000f).ToString("0.0") + " ms)");
                Reset();
            }
            else if (headroomFor >= cfg.raiseAfter && !(LowBattery() && FarmQuality.Tier >= QualityTier.Balanced))
            {
                if (FarmQuality.Step(+1)) Debug.Log("[Quality] Auto raised to " + FarmQuality.Tier);
                Reset();
            }
        }

        static bool LowBattery() =>
            SystemInfo.batteryStatus == BatteryStatus.Discharging && SystemInfo.batteryLevel >= 0f && SystemInfo.batteryLevel < 0.15f;

        float Percentile90()
        {
            System.Array.Copy(samples, sorted, count);
            System.Array.Sort(sorted, 0, count);
            return sorted[Mathf.Clamp(Mathf.CeilToInt(count * 0.9f) - 1, 0, count - 1)];
        }

        void OnGUI()
        {
            if (!ShowOverlay) return;
            if (!drawCalls.Valid) drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            if (!batches.Valid) batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            string dc = drawCalls.Valid ? drawCalls.LastValue.ToString() : "n/a";
            string bt = batches.Valid ? batches.LastValue.ToString() : "n/a";
            var text = string.Format("{0}{1}  p90 {2:0.0} ms  target {3} fps\ndraw calls {4}  batches {5}",
                FarmQuality.Tier, FarmQuality.Auto ? " (auto)" : "", lastP90 * 1000f, FarmQuality.Current.frameRate, dc, bt);
            var r = new Rect(8, 8, 360, 44);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(14, 10, 356, 44), text);
        }
    }
}
