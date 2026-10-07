// Sandbox-only trailer recorder: fixed-step 60 fps capture to NVENC, a finger cursor, scripted input
// through the game's own swap path, and a per-clip audio voice log for the offline mix.
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

using FruitBlast;
using FruitBlast.UI.Farm;
using LostOasis;

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

using Debug = UnityEngine.Debug;

[DefaultExecutionOrder(-32000)]
public partial class TrailerRig : MonoBehaviour
{
    public static TrailerRig Instance;
    public static string OutDir = "TrailerOut";
    public static string Mode = "explore";
    public static string Only = "";
    public static int W = 1290, H = 2796, Fps = 60;
    // iPhone 15 Pro Max safe-area insets at 3x: 59 pt top, 34 pt bottom
    public static readonly Rect SafeArea = new Rect(0, 102, 1290, 2796 - 177 - 102);

    Camera cam;
    RenderTexture rt;      // scene target: 16-bit float, linear
    RenderTexture outRt;   // dithered sRGB 8-bit, what gets encoded
    Material dither;
    readonly List<string> log = new List<string>();
    float Dt => 1f / Fps;

    void Log(string s)
    {
        string line = $"[{Time.frameCount} t={Time.time:0.00}] {s}";
        log.Add(line);
        Debug.Log("TRAILER " + line);
        try { File.AppendAllText(Path.Combine(OutDir, "director.log"), line + "\n"); } catch { }
    }

    void Awake()
    {
        Instance = this;
        Directory.CreateDirectory(OutDir);
        Time.captureDeltaTime = 1f / Fps;
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        RenderPipelineManager.endContextRendering += OnEndContext;
        TrailerAudioTap.Enabled = true;
    }

    void OnDestroy()
    {
        RenderPipelineManager.endContextRendering -= OnEndContext;
    }

    IEnumerator Start()
    {
        FruitBlast.Quality.FarmQuality.Auto = false;
        FruitBlast.Quality.FarmQuality.ManualTier = FruitBlast.Quality.QualityTier.Max;
        FruitBlast.Quality.FarmQuality.CalmMotion = false;
        FruitBlast.Quality.FarmQuality.Refresh();
        Log($"start mode={Mode} only={Only} out={OutDir} audio sr={AudioSettings.outputSampleRate} driver={AudioSettings.driverCapabilities}");
        yield return null;
        IEnumerator script = null;
        try { script = Run(); }
        catch (Exception e) { Log("script failed to start " + e); }
        if (script != null) yield return StartCoroutine(Guard(script));
        Log($"done: {pacedFrames} frames in {clock.Elapsed.TotalSeconds:0.0}s wall ({pacedFrames / clock.Elapsed.TotalSeconds:0.0} fps), unscaledDt={Time.unscaledDeltaTime:0.0000}");
        Finish();
    }

    /// <summary>Runs a script, flattening nested IEnumerators so any exception is caught and logged.</summary>
    IEnumerator Guard(IEnumerator root)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var e = stack.Peek();
            object cur;
            try
            {
                if (!e.MoveNext()) { stack.Pop(); continue; }
                cur = e.Current;
            }
            catch (Exception ex)
            {
                Log("EXCEPTION " + ex);
                stack.Pop();   // abandon this step, carry on with its caller
                continue;
            }
            if (cur is IEnumerator nested) { stack.Push(nested); continue; }
            yield return cur;
        }
    }

    void Finish()
    {
        WriteVoicesAll();
#if UNITY_EDITOR
        UnityEditor.SessionState.SetBool("TrailerRunner.Active", false);
        UnityEditor.EditorApplication.ExitPlaymode();
        UnityEditor.EditorApplication.delayCall += () => UnityEditor.EditorApplication.Exit(0);
#endif
    }

    // ── Real-time pacing ───────────────────────────────────────────────────────
    // The game runs on a fixed 1/60 step; UI tweens that wait on real time stay in step as long as
    // a frame takes no longer than 1/60 s. Slow frames are counted so a take can be judged.

    readonly Stopwatch clock = new Stopwatch();
    long pacedFrames;
    public int SlowFrames;

    void Update()
    {
        if (!clock.IsRunning) clock.Start();
        pacedFrames++;
        double want = pacedFrames * 1000.0 / Fps, have = clock.Elapsed.TotalMilliseconds;
        if (want > have) Thread.Sleep((int)(want - have));
        else if (have - want > 100) { SlowFrames++; pacedFrames = (long)(have * Fps / 1000.0); }
        PrepareCanvases();
        UpdateCursor();
    }

    void LateUpdate()
    {
        TrailerAudioTap.Sample();
        if (recording != null && MB != null && Info != null) FindGiants();
    }

    int giantLogs;
    readonly HashSet<string> giantSeen = new HashSet<string>();

    void Giant(string key, string msg)
    {
        if (!giantSeen.Add(key)) return;
        Log(msg + $" clipFrame={Time.frameCount - (recording != null ? recording.startFrame : 0)}");
    }

    void FindGiants()
    {
        float limit = Mathf.Max(Info.size.x, Info.size.y) * MB.UI.itemDistance * 1.6f;
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var ps = r.GetComponent<ParticleSystem>();
            if (!r.enabled || (ps != null && ps.particleCount == 0)) continue;
            var b = r.bounds;
            if (Mathf.Max(b.size.x, b.size.y) < limit || r.name.Length <= 2 || r.transform.root.name == "Game") continue;
            string extra = r is SpriteRenderer sr && sr.sprite ? " sprite=" + sr.sprite.name : "";
            if (ps != null) extra += $" particles={ps.particleCount}";
            string path = r.name; var t = r.transform.parent; for (int i = 0; t != null && i < 4; i++, t = t.parent) path = t.name + "/" + path;
            Giant(path, $"GIANT {path} {r.GetType().Name} size={b.size} scale={r.transform.lossyScale}{extra} mat={(r.sharedMaterial ? r.sharedMaterial.name : "-")}");
            giantLogs++;
        }
        // UI: anything drawn much larger than the screen
        foreach (var g in FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!g.enabled || g.canvas == null || !g.canvas.isActiveAndEnabled || g.color.a < 0.05f) continue;
            var c = g.rectTransform; var corners = new Vector3[4]; c.GetWorldCorners(corners);
            var s0 = cam.WorldToScreenPoint(corners[0]); var s2 = cam.WorldToScreenPoint(corners[2]);
            float w = Mathf.Abs(s2.x - s0.x), h = Mathf.Abs(s2.y - s0.y);
            if (w < W * 1.3f && h < H * 1.3f) continue;
            if (g.name.Contains("Blocker") || g.name.Contains("Background") || g.name.Contains("Sky")) continue;
            string path = g.name; var t = g.transform.parent; for (int i = 0; t != null && i < 5; i++, t = t.parent) path = t.name + "/" + path;
            var img = g as UnityEngine.UI.Image;
            Giant(path, $"GIANT-UI {path} {g.GetType().Name} px={w:0}x{h:0} sprite={(img && img.sprite ? img.sprite.name : "-")} canvas={g.canvas.name} root={g.canvas.rootCanvas.name} rootEnabled={g.canvas.rootCanvas.enabled}");
            giantLogs++;
        }
    }

    // ── Rendering target ───────────────────────────────────────────────────────

    readonly HashSet<string> hiddenNested = new HashSet<string>();

    void PrepareCanvases()
    {
        cam = Camera.main;
        if (cam == null) return;
        if (rt == null)
        {
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "TrailerRT" };
            rt.Create();
            outRt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "TrailerOut" };
            outRt.Create();
            dither = new Material(Shader.Find("Hidden/TrailerDither"));
            dither.SetVector("_Size", new Vector4(W, H, 0, 0));
        }
        if (cam.targetTexture != rt) cam.targetTexture = rt;
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = cam.nearClipPlane + 0.5f + c.sortingOrder * -0.0005f;
        }
        // canvases nested under a hidden root (the legacy game canvas Farm UI switches off) stay hidden too
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (c.isRootCanvas || !c.enabled) continue;
            var rootCanvas = c.rootCanvas;
            if (rootCanvas != null && !rootCanvas.enabled)
            {
                c.enabled = false;
                if (hiddenNested.Add(c.name)) Log("hid nested canvas " + c.name + " under " + rootCanvas.name);
            }
        }
        var root = FarmUiRoot.Instance;
        if (root != null && root.Canvas != null && root.Canvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            root.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            root.Canvas.worldCamera = cam;
            root.Canvas.planeDistance = cam.nearClipPlane + 0.3f;
        }
        EnsureCursor();
    }

    // ── Clip recording ─────────────────────────────────────────────────────────

    class Clip
    {
        public string name;
        public int startFrame, frames;
        public Process proc;
        public Stream stdin;
        public Thread writer;
        public BlockingCollection<byte[]> queue = new BlockingCollection<byte[]>(12);
        public ConcurrentBag<byte[]> pool = new ConcurrentBag<byte[]>();
        public int pending;
        public string err = "";
        public List<string> marks = new List<string>();
    }

    Clip recording;
    readonly List<Clip> finished = new List<Clip>();

    public static string Ffmpeg = "ffmpeg";

    void BeginClip(string name)
    {
        if (recording != null) EndClip();
        var c = new Clip { name = name, startFrame = Time.frameCount + 1 };
        string outFile = Path.Combine(OutDir, name + ".video.mp4");
        var psi = new ProcessStartInfo(Ffmpeg,
            $"-y -hide_banner -loglevel error -f rawvideo -pix_fmt rgba -s {W}x{H} -r {Fps} -i - " +
            $"-vf vflip,format=yuv420p10le -c:v hevc_nvenc -profile:v main10 -preset p7 -tune hq -rc vbr -cq 12 -b:v 80M -maxrate 160M -tag:v hvc1 \"{outFile}\"")
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, CreateNoWindow = true,
        };
        c.proc = Process.Start(psi);
        c.proc.ErrorDataReceived += (s, e) => { if (e.Data != null) c.err += e.Data + "\n"; };
        c.proc.BeginErrorReadLine();
        c.stdin = c.proc.StandardInput.BaseStream;
        c.writer = new Thread(() =>
        {
            try
            {
                foreach (var buf in c.queue.GetConsumingEnumerable())
                {
                    c.stdin.Write(buf, 0, buf.Length);
                    c.pool.Add(buf);
                }
            }
            catch (Exception e) { c.err += "writer: " + e.Message; }
        }) { IsBackground = true };
        c.writer.Start();
        recording = c;
        Log($"BEGIN clip {name} at frame {c.startFrame}");
    }

    void Mark(string what)
    {
        if (recording == null) return;
        int f = Time.frameCount - recording.startFrame;
        recording.marks.Add($"{f}\t{f / (float)Fps:0.000}\t{what}");
    }

    void Resolve()
    {
        dither.SetFloat("_Frame", Time.frameCount % 977);
        Graphics.Blit(rt, outRt, dither);
    }

    void OnEndContext(ScriptableRenderContext ctx, List<Camera> cams)
    {
        var c = recording;
        if (c == null || rt == null || cam == null || stillRendering || !cams.Contains(cam)) return;
        if (Time.frameCount < c.startFrame) return;
        Resolve();
        Interlocked.Increment(ref c.pending);
        c.frames++;
        AsyncGPUReadback.Request(outRt, 0, TextureFormat.RGBA32, req =>
        {
            if (req.hasError) { c.err += "readback error\n"; Interlocked.Decrement(ref c.pending); return; }
            var data = req.GetData<byte>();
            if (!c.pool.TryTake(out var buf) || buf.Length != data.Length) buf = new byte[data.Length];
            data.CopyTo(buf);
            c.queue.Add(buf);
            Interlocked.Decrement(ref c.pending);
        });
    }

    void EndClip()
    {
        var c = recording;
        if (c == null) return;
        recording = null;
        int endFrame = Time.frameCount;
        AsyncGPUReadback.WaitAllRequests();
        var sw = Stopwatch.StartNew();
        while (c.pending > 0 && sw.ElapsedMilliseconds < 5000) { AsyncGPUReadback.WaitAllRequests(); Thread.Sleep(1); }
        c.queue.CompleteAdding();
        c.writer.Join(20000);
        try { c.stdin.Close(); } catch { }
        c.proc.WaitForExit(60000);
        Log($"END clip {c.name}: {c.frames} frames ({c.frames / (float)Fps:0.00}s) wall={clock.Elapsed.TotalSeconds:0.0} ffmpeg={c.proc.ExitCode} {c.err}");
        WriteClipMeta(c, endFrame);
        finished.Add(c);
    }

    // Voice log: every voice overlapping the clip, with its envelope relative to the clip's first frame.
    void WriteClipMeta(Clip c, int endFrame)
    {
        var sb = new StringBuilder();
        sb.Append("{\"name\":\"").Append(c.name).Append("\",\"fps\":").Append(Fps)
          .Append(",\"frames\":").Append(c.frames).Append(",\"startFrame\":").Append(c.startFrame)
          .Append(",\"marks\":[");
        sb.Append(string.Join(",", c.marks.Select(m => "\"" + m.Replace("\"", "'").Replace("\t", " | ") + "\"")));
        sb.Append("],\"voices\":[");
        bool first = true;
        foreach (var v in TrailerAudioTap.Done.Concat(TrailerAudioTap.Active))
        {
            int vEnd = v.endFrame < 0 ? int.MaxValue : v.endFrame;
            if (vEnd < c.startFrame || v.startFrame > endFrame) continue;
            if (!first) sb.Append(',');
            first = false;
            sb.Append("{\"id\":").Append(v.id)
              .Append(",\"path\":\"").Append((v.path ?? "").Replace("\\", "/")).Append('"')
              .Append(",\"clipName\":\"").Append(v.clip != null ? v.clip.name.Replace("\"", "'") : "").Append('"')
              .Append(",\"clipLength\":").Append(v.clip != null ? v.clip.length.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture) : "0")
              .Append(",\"start\":").Append(v.startFrame - c.startFrame)
              .Append(",\"end\":").Append(v.endFrame < 0 ? "null" : (v.endFrame - c.startFrame).ToString())
              .Append(",\"offset\":").Append(v.startTime.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture))
              .Append(",\"loop\":").Append(v.loop ? "true" : "false")
              .Append(",\"reason\":\"").Append(v.reason ?? "").Append('"')
              .Append(",\"env\":[");
            for (int i = 0; i < v.frames.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('[').Append(v.frames[i] - c.startFrame).Append(',')
                  .Append(v.vol[i].ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(v.pitch[i].ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)).Append(']');
            }
            sb.Append("]}");
        }
        sb.Append("]}");
        File.WriteAllText(Path.Combine(OutDir, c.name + ".audio.json"), sb.ToString());
    }

    void WriteVoicesAll()
    {
        try
        {
            var lines = TrailerAudioTap.Done.Concat(TrailerAudioTap.Active)
                .Select(v => $"{v.id}\t{v.startFrame}\t{v.endFrame}\t{v.reason}\t{v.loop}\t{v.path}");
            File.WriteAllLines(Path.Combine(OutDir, "voices.tsv"), lines);
            Log($"audio taps: play={TrailerAudioTap.PlayCalls} stop={TrailerAudioTap.StopCalls} realPlaying={TrailerAudioTap.RealPlaying} voices={TrailerAudioTap.Done.Count + TrailerAudioTap.Active.Count}");
        }
        catch (Exception e) { Log("voices write failed " + e.Message); }
    }

    // ── Stills (exploration) ───────────────────────────────────────────────────

    void Still(string name)
    {
        if (rt == null) return;
        Resolve();
        var prev = RenderTexture.active;
        RenderTexture.active = outRt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
    }

    IEnumerator StillEndOfFrame(string name)
    {
        yield return null;
        Still(name);
    }

    // ── Waiting ────────────────────────────────────────────────────────────────

    IEnumerator Wait(float seconds)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
        for (int i = 0; i < n; i++) yield return null;
    }

    IEnumerator WaitUntil(Func<bool> cond, float timeout, string what)
    {
        float t = 0;
        while (!cond() && t < timeout) { t += Dt; yield return null; }
        if (t >= timeout) Log("timeout waiting for " + what);
    }

    static MatchBoard MB => MatchBoard.Instance;
    static GameData Info => MB != null ? MB._info : null;
    static GameBoard Board => MB != null ? MB.board : null;

    bool BoardIdle =>
        MB != null && Info != null && Info.state == GameData.GameState.running && !MB.popping && !MB.IsResettingBoard;

    IEnumerator WaitSettled(float hold = 0.25f, float timeout = 12f)
    {
        float t = 0, ok = 0;
        while (t < timeout)
        {
            bool idle = BoardIdle || (Info != null && Info.state != GameData.GameState.running && Info.state != GameData.GameState.paused && !MB.popping);
            ok = idle ? ok + Dt : 0;
            if (ok >= hold) yield break;
            t += Dt;
            yield return null;
        }
        Log("settle timeout");
    }

    // ── Cursor ─────────────────────────────────────────────────────────────────

    Canvas cursorCanvas;
    RectTransform cursorRoot, hand, handShadow;
    readonly List<(RectTransform rt, Image img, float t0, float life, float s0, float s1)> ripples = new List<(RectTransform, Image, float, float, float, float)>();
    readonly List<(RectTransform rt, Image img, float t0)> trail = new List<(RectTransform, Image, float)>();
    Sprite handSprite, ringSprite, dotSprite;
    public static string HandPng, RingPng, DotPng;
    Vector2 cursorPos = new Vector2(-200, -200);   // RT pixels, origin bottom-left
    float press;        // 0..1 press depth
    float pressTarget;
    float cursorAlpha, cursorAlphaTarget;
    float tilt;

    static Sprite LoadSprite(string path, Vector2 pivot)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        t.LoadImage(File.ReadAllBytes(path));
        t.filterMode = FilterMode.Trilinear;
        t.anisoLevel = 4;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, 100f);
    }

    void EnsureCursor()
    {
        if (cursorCanvas != null) { if (cursorCanvas.worldCamera != cam) cursorCanvas.worldCamera = cam; return; }
        var go = new GameObject("Trailer Cursor Canvas");
        DontDestroyOnLoad(go);
        go.layer = 5;
        cursorCanvas = go.AddComponent<Canvas>();
        cursorCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        cursorCanvas.worldCamera = cam;
        cursorCanvas.planeDistance = cam.nearClipPlane + 0.05f;
        cursorCanvas.sortingOrder = 32767;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        handSprite = LoadSprite(HandPng, new Vector2(0.307f, 0.952f));   // hotspot: the fingertip
        ringSprite = LoadSprite(RingPng, new Vector2(0.5f, 0.5f));
        dotSprite = LoadSprite(DotPng, new Vector2(0.5f, 0.5f));
        cursorRoot = new GameObject("Cursor", typeof(RectTransform)).GetComponent<RectTransform>();
        cursorRoot.SetParent(go.transform, false);
        cursorRoot.anchorMin = cursorRoot.anchorMax = Vector2.zero;
        cursorRoot.pivot = Vector2.zero;
        handShadow = MakeImage(cursorRoot, "Shadow", handSprite, new Color(0.15f, 0.08f, 0.02f, 0.35f), 210);
        hand = MakeImage(cursorRoot, "Hand", handSprite, Color.white, 210);
    }

    RectTransform MakeImage(Transform parent, string name, Sprite s, Color c, float size)
    {
        var r = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        var img = r.GetComponent<Image>();
        img.sprite = s;
        img.color = c;
        img.raycastTarget = false;
        float aspect = s != null ? s.rect.width / s.rect.height : 1f;
        r.sizeDelta = new Vector2(size * aspect, size);
        if (s != null) r.pivot = new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height);
        r.anchorMin = r.anchorMax = Vector2.zero;
        return r;
    }

    void Ripple(Vector2 at, float life = 0.45f, float s0 = 40f, float s1 = 190f, Color? col = null)
    {
        if (ringSprite == null || cursorRoot == null) return;
        var r = MakeImage(cursorRoot.parent, "Ripple", ringSprite, col ?? new Color(1f, 1f, 1f, 0.9f), s0);
        r.SetSiblingIndex(0);
        r.anchoredPosition = at;
        ripples.Add((r, r.GetComponent<Image>(), Time.time, life, s0, s1));
    }

    void UpdateCursor()
    {
        if (cursorRoot == null) return;
        float k = 1f - Mathf.Exp(-Time.deltaTime * 28f);
        press = Mathf.Lerp(press, pressTarget, k);
        cursorAlpha = Mathf.MoveTowards(cursorAlpha, cursorAlphaTarget, Time.deltaTime * 5f);
        float s = Mathf.Lerp(1f, 0.86f, press);
        hand.anchoredPosition = cursorPos;
        hand.localScale = Vector3.one * s;
        hand.localRotation = Quaternion.Euler(0, 0, tilt + press * 6f);
        handShadow.anchoredPosition = cursorPos + new Vector2(14f, -18f) * Mathf.Lerp(1f, 0.35f, press);
        handShadow.localScale = hand.localScale;
        handShadow.localRotation = hand.localRotation;
        hand.GetComponent<Image>().color = new Color(1, 1, 1, cursorAlpha);
        handShadow.GetComponent<Image>().color = new Color(0.15f, 0.08f, 0.02f, 0.35f * cursorAlpha);
        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            var r = ripples[i];
            float u = (Time.time - r.t0) / r.life;
            if (u >= 1f) { Destroy(r.rt.gameObject); ripples.RemoveAt(i); continue; }
            float e = 1f - (1f - u) * (1f - u);
            float size = Mathf.Lerp(r.s0, r.s1, e);
            r.rt.sizeDelta = new Vector2(size, size);
            var c = r.img.color; c.a = (1f - u) * 0.9f; r.img.color = c;
        }
        for (int i = trail.Count - 1; i >= 0; i--)
        {
            var d = trail[i];
            float u = (Time.time - d.t0) / 0.35f;
            if (u >= 1f) { Destroy(d.rt.gameObject); trail.RemoveAt(i); continue; }
            d.rt.localScale = Vector3.one * (1f - u);
            var c = d.img.color; c.a = (1f - u) * 0.75f; d.img.color = c;
        }
    }

    void TrailDot(Vector2 at)
    {
        if (dotSprite == null) return;
        var r = MakeImage(cursorRoot.parent, "Trail", dotSprite, new Color(1f, 1f, 1f, 0.75f), 46);
        r.SetSiblingIndex(0);
        r.anchoredPosition = at;
        trail.Add((r, r.GetComponent<Image>(), Time.time));
    }

    IEnumerator ShowCursor(bool on, Vector2? at = null)
    {
        if (at.HasValue) cursorPos = at.Value;
        cursorAlphaTarget = on ? 1f : 0f;
        yield return Wait(0.2f);
    }

    static float Smooth(float u) => u * u * (3f - 2f * u);
    static float EaseInOut(float u) => u < 0.5f ? 4f * u * u * u : 1f - Mathf.Pow(-2f * u + 2f, 3f) / 2f;

    /// <summary>Glides the finger along a gentle arc, like a hand reaching for the screen.</summary>
    IEnumerator MoveTo(Vector2 target, float seconds = -1f, float arc = 0.12f)
    {
        Vector2 from = cursorPos;
        float dist = Vector2.Distance(from, target);
        if (seconds < 0) seconds = Mathf.Clamp(0.22f + dist / 2600f, 0.25f, 0.65f);
        Vector2 dir = (target - from);
        Vector2 n = new Vector2(-dir.y, dir.x).normalized * dist * arc;
        int frames = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
        for (int i = 1; i <= frames; i++)
        {
            float u = EaseInOut(i / (float)frames);
            cursorPos = Vector2.Lerp(from, target, u) + n * Mathf.Sin(u * Mathf.PI);
            tilt = Mathf.Lerp(tilt, Mathf.Clamp(-dir.x / 200f, -8f, 8f) * Mathf.Sin(u * Mathf.PI), 0.3f);
            yield return null;
        }
        tilt = 0;
    }

    // ── Board geometry and input ───────────────────────────────────────────────

    Vector2 CellScreen(Vector2Int c)
    {
        var world = MB.UI.content.TransformPoint(MB.GetPosition(c));
        Vector3 sp = cam.WorldToScreenPoint(world);
        return new Vector2(sp.x, sp.y);
    }

    float CellPixels() => Vector2.Distance(CellScreen(Vector2Int.zero), CellScreen(Vector2Int.right));

    static readonly BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static object Invoke(object target, string method, params object[] args)
    {
        var t = target is Type tt ? tt : target.GetType();
        var mi = t.GetMethods(Any).FirstOrDefault(m => m.Name == method && m.GetParameters().Length == args.Length);
        if (mi == null) throw new MissingMethodException(t.Name, method);
        return mi.Invoke(target is Type ? null : target, args);
    }

    /// <summary>Swipes cell a toward b with the finger, driving the board exactly as the touch handler does.</summary>
    IEnumerator Swipe(Vector2Int a, Vector2Int b, float hover = 0.12f, float dragTime = 0.16f)
    {
        Vector2 pa = CellScreen(a), pb = CellScreen(b);
        // the fingertip lands a touch below the fruit centre so the fruit stays readable
        yield return MoveTo(pa);
        yield return Wait(hover);
        pressTarget = 1f;
        Ripple(pa, 0.4f, 30f, 130f);
        BoardInput.RaisePressed(a);
        Mark($"press {a}");
        yield return Wait(0.06f);
        int frames = Mathf.Max(2, Mathf.RoundToInt(dragTime * Fps));
        float threshold = CellPixels() * 0.3f;
        bool fired = false;
        for (int i = 1; i <= frames; i++)
        {
            float u = Smooth(i / (float)frames);
            Vector2 p = Vector2.Lerp(pa, pa + (pb - pa) * 0.85f, u);
            cursorPos = p;
            if (i % 2 == 0) TrailDot(p);
            Vector2 delta = p - pa;
            if (!fired)
            {
                try { Invoke(MB, "DragFollow", a, delta, false); } catch { }
                if (delta.magnitude >= threshold)
                {
                    fired = true;
                    BoardInput.RaiseReleased(a);
                    Mark($"swap {a}->{b}");
                    Invoke(MB, "TrySwap", a, b);
                }
            }
            yield return null;
        }
        pressTarget = 0f;
        yield return Wait(0.05f);
    }

    /// <summary>Taps a screen point (board cell or UI) with a ripple.</summary>
    IEnumerator TapAt(Vector2 p, Action onTap, float hover = 0.15f)
    {
        yield return MoveTo(p);
        yield return Wait(hover);
        pressTarget = 1f;
        yield return Wait(0.07f);
        Ripple(p);
        onTap?.Invoke();
        yield return Wait(0.06f);
        pressTarget = 0f;
        yield return Wait(0.1f);
    }

    Vector2 UiScreen(RectTransform r)
    {
        var world = r.TransformPoint(r.rect.center);
        return RectTransformUtility.WorldToScreenPoint(cam, world);
    }

    /// <summary>Taps a uGUI element: pointer down, up and click through the event system.</summary>
    IEnumerator TapUi(RectTransform r, float hover = 0.15f)
    {
        if (r == null) { Log("TapUi: null target"); yield break; }
        Vector2 p = UiScreen(r);
        yield return MoveTo(p);
        yield return Wait(hover);
        var es = EventSystem.current;
        var ped = new PointerEventData(es) { position = p, pressPosition = p, button = PointerEventData.InputButton.Left, clickCount = 1 };
        ped.pointerPressRaycast = ped.pointerCurrentRaycast = new RaycastResult { gameObject = r.gameObject, screenPosition = p };
        pressTarget = 1f;
        var downTarget = ExecuteEvents.ExecuteHierarchy(r.gameObject, ped, ExecuteEvents.pointerDownHandler);
        ped.pointerPress = downTarget ?? r.gameObject;
        yield return Wait(0.09f);
        Ripple(p);
        ExecuteEvents.Execute(ped.pointerPress, ped, ExecuteEvents.pointerUpHandler);
        var clickTarget = ExecuteEvents.GetEventHandler<IPointerClickHandler>(r.gameObject);
        if (clickTarget != null) ExecuteEvents.Execute(clickTarget, ped, ExecuteEvents.pointerClickHandler);
        Mark($"tap {r.name}");
        pressTarget = 0f;
        yield return Wait(0.12f);
    }

    /// <summary>Drag with the finger through uGUI drag handlers (map scroll, swings).</summary>
    IEnumerator DragUi(GameObject target, Vector2 from, Vector2 to, float seconds)
    {
        yield return MoveTo(from);
        var es = EventSystem.current;
        var ped = new PointerEventData(es) { position = from, pressPosition = from, button = PointerEventData.InputButton.Left };
        pressTarget = 1f;
        Ripple(from, 0.35f, 30f, 120f);
        var dragHandler = ExecuteEvents.GetEventHandler<IDragHandler>(target);
        ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(dragHandler, ped, ExecuteEvents.initializePotentialDrag);
        ExecuteEvents.Execute(dragHandler, ped, ExecuteEvents.beginDragHandler);
        ped.dragging = true;
        int frames = Mathf.Max(2, Mathf.RoundToInt(seconds * Fps));
        Vector2 last = from;
        for (int i = 1; i <= frames; i++)
        {
            float u = EaseInOut(i / (float)frames);
            Vector2 p = Vector2.Lerp(from, to, u);
            ped.position = p;
            ped.delta = p - last;
            last = p;
            cursorPos = p;
            if (i % 2 == 0) TrailDot(p);
            ExecuteEvents.Execute(dragHandler, ped, ExecuteEvents.dragHandler);
            yield return null;
        }
        ExecuteEvents.Execute(dragHandler, ped, ExecuteEvents.endDragHandler);
        ExecuteEvents.Execute(target, ped, ExecuteEvents.pointerUpHandler);
        pressTarget = 0f;
        yield return Wait(0.1f);
    }

    static T Find<T>(string name, Transform under = null) where T : Component
    {
        IEnumerable<T> all = under != null ? under.GetComponentsInChildren<T>(true) : FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        return all.FirstOrDefault(c => c.name == name && c.gameObject.activeInHierarchy)
            ?? all.FirstOrDefault(c => c.name.Contains(name) && c.gameObject.activeInHierarchy);
    }

    RectTransform FindButton(Transform under, Func<string, bool> labelMatch)
    {
        foreach (var b in under.GetComponentsInChildren<Button>(false))
        {
            if (!b.gameObject.activeInHierarchy || !b.interactable) continue;
            var label = string.Join(" ", b.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(t => t.text));
            if (labelMatch(b.name + " " + label)) return (RectTransform)b.transform;
        }
        return null;
    }

    // ── Hierarchy dump (exploration) ───────────────────────────────────────────

    void DumpUi(string file)
    {
        var sb = new StringBuilder();
        var root = FarmUiRoot.Instance;
        if (root == null) { Log("no FarmUiRoot"); return; }
        void Walk(Transform t, int depth)
        {
            if (!t.gameObject.activeInHierarchy) return;
            var r = t as RectTransform;
            string extra = "";
            var comps = t.GetComponents<Component>().Where(c => c != null && !(c is RectTransform) && !(c is CanvasRenderer)).Select(c => c.GetType().Name);
            var txt = t.GetComponent<TMPro.TMP_Text>();
            if (txt != null) extra += " text='" + txt.text.Replace("\n", "\\n") + "'";
            if (r != null && cam != null)
            {
                var p = UiScreen(r);
                extra += $" @({p.x:0},{p.y:0}) size({r.rect.width:0}x{r.rect.height:0})";
            }
            sb.Append(new string(' ', depth * 2)).Append(t.name).Append(" [").Append(string.Join(",", comps)).Append(']').Append(extra).Append('\n');
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), depth + 1);
        }
        Walk(root.transform, 0);
        File.WriteAllText(Path.Combine(OutDir, file), sb.ToString());
    }

    // ── Board staging helpers ──────────────────────────────────────────────────

    int W_ => Info.size.x;
    int H_ => Info.size.y;

    bool Plain(Vector2Int p)
    {
        if (Board == null || Info == null || !Board.IsInBoard(p) || !Board.IsSlot(p)) return false;
        var s = Board.Get(p);
        return s != null && s.id > 0 && s.phase == MatchItem.Phase.normal && !s.HasOverlay;
    }

    void SetCell(Vector2Int p, int id, MatchItem.Phase phase = MatchItem.Phase.normal)
    {
        var s = Board.Get(p);
        s.id = id;
        s.phase = phase;
        var item = Board.boardItems[p.x, p.y];
        if (item != null) item.Set(s);
    }

    List<int> Colours => Info.data.acceptableTypes;

    /// <summary>What a swap would do, judged on a copy of the board.</summary>
    class MoveEval
    {
        public Vector2Int a, b;
        public int matched, line, jar, bee, basket, firesSpecial, targets, overlays;
        public bool specialSwap;
        public float score;
    }

    static FieldInfo specialsField = typeof(GameBoard).GetField("specials", BindingFlags.Instance | BindingFlags.NonPublic);

    MoveEval Evaluate(Vector2Int a, Vector2Int b)
    {
        var sa = Board.Get(a);
        var sb = Board.Get(b);
        var e = new MoveEval { a = a, b = b };
        if (sa.phase == MatchItem.Phase.colorbomb || sb.phase == MatchItem.Phase.colorbomb
            || (MatchBoard.swapPopPhases.Contains(sa.phase) && MatchBoard.swapPopPhases.Contains(sb.phase)))
        {
            e.specialSwap = true;
            e.firesSpecial = 2;
            return e;
        }
        if (sa.id == sb.id) return null;
        var clone = Board.Clone();
        clone.SwapVirtual(a, b);
        var res = clone.Check();
        if (res.Count == 0) return null;
        e.matched = res.Count;
        var near = new HashSet<Vector2Int>();
        foreach (var p in res)
            foreach (var d in GameBoard.adjacent)
                if (clone.IsSlot(p + d) && !res.Contains(p + d) && clone.Get(p + d).phase == MatchItem.Phase.target) near.Add(p + d);
        e.targets += near.Count;
        foreach (var p in res)
        {
            var s = clone.Get(p);
            if (s.phase is MatchItem.Phase.horizontalStriped or MatchItem.Phase.verticalStriped or MatchItem.Phase.bomb or MatchItem.Phase.colorbomb or MatchItem.Phase.search) e.firesSpecial++;
            if (s.phase == MatchItem.Phase.target) e.targets++;
        }
        if (specialsField?.GetValue(clone) is Dictionary<MatchItem.Phase, List<GameBoard.SpecialInfo>> made)
        {
            foreach (var kv in made)
            {
                int n = kv.Value.Count;
                if (n == 0) continue;
                switch (kv.Key)
                {
                    case MatchItem.Phase.horizontalStriped:
                    case MatchItem.Phase.verticalStriped: e.line += n; break;
                    case MatchItem.Phase.bomb: e.jar += n; break;
                    case MatchItem.Phase.search: e.bee += n; break;
                    case MatchItem.Phase.colorbomb: e.basket += n; break;
                }
            }
        }
        return e;
    }

    List<MoveEval> AllMoves()
    {
        var list = new List<MoveEval>();
        for (int x = 0; x < W_; x++)
            for (int y = 0; y < H_; y++)
            {
                var a = new Vector2Int(x, y);
                if (!Board.CanSwapCell(a)) continue;
                foreach (var d in new[] { Vector2Int.right, Vector2Int.up })
                {
                    var b = a + d;
                    if (!Board.CanSwapCell(b)) continue;
                    var e = Evaluate(a, b);
                    if (e != null) list.Add(e);
                }
            }
        return list;
    }

    /// <summary>Picks a good-looking move: weights favour specials and goals, with a little randomness.</summary>
    MoveEval PickMove(float wSpecial = 6f, float wFire = 8f, float wTarget = 3f, float wCombo = 12f, bool preferLow = true)
    {
        var moves = AllMoves();
        if (moves.Count == 0) return null;
        foreach (var m in moves)
        {
            m.score = m.matched + wSpecial * (m.line + m.jar * 1.3f + m.bee * 1.2f + m.basket * 2f) + wFire * m.firesSpecial + wTarget * m.targets
                      + (m.specialSwap ? wCombo : 0) + UnityEngine.Random.Range(0f, 1.5f);
            // moves low on the board make bigger cascades and keep the action in frame
            if (preferLow) m.score += (H_ - Mathf.Min(m.a.y, m.b.y)) * 0.15f;
        }
        return moves.OrderByDescending(m => m.score).First();
    }

    // ── Staging (done off camera, before a clip starts) ────────────────────────

    static readonly Vector2Int[][] Patterns =
    {
        // [0] = the cell the swap moves in from, [1] = the gap it fills; the rest must be colour K.
        new[] { new Vector2Int(2, 1), new Vector2Int(2, 0), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(3, 0) },                              // line of four
        new[] { new Vector2Int(2, 1), new Vector2Int(2, 0), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(3, 0), new Vector2Int(4, 0) },        // line of five
        new[] { new Vector2Int(3, 0), new Vector2Int(2, 0), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 1), new Vector2Int(2, 2) },        // L
        new[] { new Vector2Int(2, 1), new Vector2Int(1, 1), new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) },                              // 2x2
    };

    public enum Want { Line = 0, Basket = 1, Jar = 2, Bee = 3 }

    static Vector2Int Orient(Vector2Int p, int o) => o switch
    {
        0 => p,
        1 => new Vector2Int(-p.x, p.y),
        2 => new Vector2Int(p.y, p.x),
        3 => new Vector2Int(p.y, -p.x),
        4 => new Vector2Int(p.x, -p.y),
        5 => new Vector2Int(-p.x, -p.y),
        6 => new Vector2Int(-p.y, p.x),
        _ => new Vector2Int(-p.y, -p.x),
    };

    /// <summary>
    /// Re-colours a handful of plain fruit so one swap makes the wanted special, with no match already
    /// on the board. Returns the swap, or null when no spot works. Prefers spots near <paramref name="near"/>.
    /// </summary>
    (Vector2Int from, Vector2Int to)? Stage(Want want, Vector2Int? near = null, int tries = 3000)
    {
        var pat = Patterns[(int)want];
        var colours = Colours;
        var backup = new Dictionary<Vector2Int, (int, MatchItem.Phase)>();
        var rnd = new System.Random(1234 + (int)want);
        var candidates = new List<(Vector2Int, int, int)>();
        for (int x = 0; x < W_; x++)
            for (int y = 0; y < H_; y++)
                for (int o = 0; o < 8; o++)
                    candidates.Add((new Vector2Int(x, y), o, rnd.Next()));
        Vector2Int c0 = near ?? new Vector2Int(W_ / 2, H_ / 2);
        candidates = candidates.OrderBy(c => (c.Item1 - c0).sqrMagnitude * 4 + (c.Item3 % 7)).ToList();
        int tried = 0, plainOk = 0, repairFail = 0, evalNull = 0, notGood = 0;
        string sample = "";
        foreach (var (origin, o, _) in candidates)
        {
            if (tried++ > tries) break;
            var cells = pat.Select(p => origin + Orient(p, o)).ToArray();
            if (cells.Any(c => !Plain(c))) continue;
            plainOk++;
            foreach (int k in colours.OrderBy(_ => rnd.Next()))
            {
                backup.Clear();
                foreach (var c in cells) backup[c] = (Board.Get(c).id, Board.Get(c).phase);
                int other = colours.Where(c => c != k).OrderBy(_ => rnd.Next()).First();
                for (int i = 2; i < cells.Length; i++) Board.Get(cells[i]).id = k;
                Board.Get(cells[0]).id = k;
                Board.Get(cells[1]).id = other;
                // repair accidental matches around the pattern by re-rolling neighbours (not the pattern)
                bool ok = Repair(cells, k);
                if (ok)
                {
                    var e = Evaluate(cells[0], cells[1]);
                    bool good = e != null && want switch
                    {
                        Want.Line => e.line > 0 && e.basket == 0,
                        Want.Basket => e.basket > 0,
                        Want.Jar => e.jar > 0,
                        _ => e.bee > 0,
                    };
                    if (good)
                    {
                        RefreshAll();
                        return (cells[0], cells[1]);
                    }
                    if (e == null) evalNull++; else { notGood++; if (sample.Length < 200) sample += $" [m{e.matched} l{e.line} j{e.jar} b{e.bee} k{e.basket}]"; }
                }
                else repairFail++;
                foreach (var kv in backup) Board.Get(kv.Key).id = kv.Value.Item1;
                RestoreAll();
            }
        }
        Log($"Stage {want} failed: candidates={candidates.Count} plainOk={plainOk} repairFail={repairFail} evalNull={evalNull} notGood={notGood}{sample} specialsField={(specialsField != null)}");
        return null;
    }

    Dictionary<Vector2Int, int> repairBackup = new Dictionary<Vector2Int, int>();

    bool Repair(Vector2Int[] keep, int k)
    {
        repairBackup.Clear();
        var keepSet = new HashSet<Vector2Int>(keep);
        for (int pass = 0; pass < 6; pass++)
        {
            bool any = false;
            for (int x = 0; x < W_; x++)
                for (int y = 0; y < H_; y++)
                {
                    var p = new Vector2Int(x, y);
                    if (!Board.HasMatchAt(p)) continue;
                    any = true;
                    // re-roll a non-pattern plain neighbour (or the cell itself)
                    var fix = new[] { p, p + Vector2Int.left, p + Vector2Int.right, p + Vector2Int.up, p + Vector2Int.down }
                        .FirstOrDefault(q => !keepSet.Contains(q) && Plain(q));
                    if (fix == default && (keepSet.Contains(p) || !Plain(p))) return false;
                    if (!repairBackup.ContainsKey(fix)) repairBackup[fix] = Board.Get(fix).id;
                    var opts = Colours.Where(c => c != k && c != Board.Get(fix).id).ToList();
                    Board.Get(fix).id = opts[UnityEngine.Random.Range(0, opts.Count)];
                }
            if (!any) return true;
        }
        return !Board.HasAnyMatch();
    }

    void RestoreAll()
    {
        foreach (var kv in repairBackup) Board.Get(kv.Key).id = kv.Value;
        repairBackup.Clear();
    }

    void RefreshAll()
    {
        for (int x = 0; x < W_; x++)
            for (int y = 0; y < H_; y++)
            {
                var item = Board.boardItems[x, y];
                if (item != null && Board.IsSlot(new Vector2Int(x, y))) item.Set(Board.Get(x, y));
            }
    }

    /// <summary>Places a special directly (as if made earlier in the level).</summary>
    void PlaceSpecial(Vector2Int p, MatchItem.Phase phase, int id = -1)
    {
        if (id < 0) id = Board.Get(p).id;
        SetCell(p, id, phase);
    }

    /// <summary>Re-colours the board so no swap makes a match (for the no-moves shuffle).</summary>
    bool StageNoMoves()
    {
        var cols = Colours.ToList();
        if (cols.Count < 3) return false;
        for (int attempt = 0; attempt < 400; attempt++)
        {
            int shift = attempt % 5, mod = cols.Count;
            for (int x = 0; x < W_; x++)
                for (int y = 0; y < H_; y++)
                {
                    var p = new Vector2Int(x, y);
                    if (!Plain(p)) continue;
                    int idx = attempt < 40 ? ((x + 2 * y + shift) % mod + mod) % mod : UnityEngine.Random.Range(0, mod);
                    Board.Get(p).id = cols[idx];
                }
            if (!Board.HasAnyMatch() && !Board.FindMove(out _, out _)) { RefreshAll(); return true; }
        }
        return false;
    }

    // ── Game control ───────────────────────────────────────────────────────────

    static FarmUiRoot Root => FarmUiRoot.Instance;

    void GiveLives()
    {
        try
        {
            var p = FruitBlast.Player.Player.Instance;
            var data = p.GetType().GetField("data", Any)?.GetValue(p);
            if (data != null)
            {
                var f = data.GetType().GetField("hearts", Any);
                var max = data.GetType().GetField("MAX_HEARTS", Any);
                f?.SetValue(data, max != null ? max.GetValue(null) : 5);
            }
        }
        catch (Exception e) { Log("GiveLives failed " + e.Message); }
    }

    void UnlockTo(int maxLevel, int starredUpTo)
    {
        try
        {
            var t = typeof(PlayerHistory);
            t.GetMethod("TryLoadPlayerHistoryData", Any)?.Invoke(null, null);
            var fi = t.GetField("_playerHistoryData", Any);
            var meta = fi.GetValue(null) ?? Activator.CreateInstance(fi.FieldType);
            meta.GetType().GetField("maxLevel", Any)?.SetValue(meta, maxLevel);
            meta.GetType().GetField("currentLevel", Any)?.SetValue(meta, maxLevel);
            fi.SetValue(null, meta);
            var rnd = new System.Random(7);
            for (int i = 0; i < starredUpTo; i++) FarmProgress.Record(i, true, i % 5 == 3 ? 2 : (rnd.Next(10) < 7 ? 3 : 2));
        }
        catch (Exception e) { Log("UnlockTo failed " + e); }
    }

    /// <summary>Starts a level straight from wherever we are; returns once the board is playable.</summary>
    IEnumerator StartLevel(int level, bool viaPour = true)
    {
        GiveLives();
        Log($"start level {level + 1}");
        if (Root.Current == FarmUiRoot.Mode.Game && MB != null && Info != null && Info.state != GameData.GameState.none)
        {
            Root.QuitToMap();
            yield return Wait(0.6f);
        }
        Root.PlayLevel(level);
        yield return WaitUntil(() => Info != null && Info.state == GameData.GameState.running && Root.Current == FarmUiRoot.Mode.Game, 20f, "level running");
        yield return WaitUntil(() => LoadingScreen.Current == null || !LoadingScreen.Current.IsOpen, 10f, "loading closed");
        yield return WaitSettled(0.3f);
    }

    IEnumerator WaitIntroDone(float extra = 0.2f)
    {
        // the goal reveal (targets dropping in) runs for up to ~3 s after the board appears
        yield return Wait(3.2f + extra);
        yield return WaitSettled(0.3f);
    }

    // Cascade bookkeeping for judging takes
    public int maxCombo, specialsFired, cascades;

    void OnEnable()
    {
        GameEvents.Cascade += OnCascade;
        GameEvents.SpecialsCombined += OnCombined;
        GameEvents.BonusRound += OnBonus;
    }

    void OnBonus() => Mark("bonus round");

    void OnDisable()
    {
        GameEvents.Cascade -= OnCascade;
        GameEvents.SpecialsCombined -= OnCombined;
        GameEvents.BonusRound -= OnBonus;
    }

    void OnCascade(CascadeInfo c)
    {
        cascades++;
        maxCombo = Mathf.Max(maxCombo, c.combo);
        Mark($"cascade combo={c.combo} popped={c.popped}");
    }

    void OnCombined(Vector2Int a, Vector2Int b) => Mark($"combined {a} {b}");

    void ResetStats() { maxCombo = 0; specialsFired = 0; cascades = 0; }

    IEnumerator PlayMoves(int count, Func<MoveEval> picker = null, float gap = 0.25f)
    {
        for (int i = 0; i < count; i++)
        {
            yield return WaitSettled(0.2f);
            if (Info == null || Info.state != GameData.GameState.running) yield break;
            var m = (picker ?? (() => PickMove()))();
            if (m == null) { Log("no move found"); yield break; }
            var (a, b) = UnityEngine.Random.value < 0.5f ? (m.a, m.b) : (m.b, m.a);
            // swipe from the fruit that makes the match when moved, if only one does
            yield return Swipe(a, b);
            yield return Wait(gap);
        }
    }
}
