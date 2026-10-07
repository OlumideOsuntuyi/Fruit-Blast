// Sandbox-only entry: Unity.exe -batchmode -projectPath <sandbox> -executeMethod TrailerRunner.Run -trailerOut <dir> -trailerMode <mode> [-trailerOnly a,b]
using System;
using System.IO;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;

[InitializeOnLoad]
public static class TrailerRunner
{
    static TrailerRunner()
    {
        if (!SessionState.GetBool("TrailerRunner.Active", false)) return;
        ShaderUtil.allowAsyncCompilation = false;
        EditorApplication.playModeStateChanged += OnPlayMode;
        if (EditorApplication.isPlaying) EditorApplication.delayCall += () => OnPlayMode(PlayModeStateChange.EnteredPlayMode);
    }

    public static void Run()
    {
        if (PlayerSettings.productName == "Fruit Blast") { Debug.LogError("TrailerRunner: refusing to run in the real project"); EditorApplication.Exit(2); return; }
        var a = Environment.GetCommandLineArgs();
        SessionState.SetString("TrailerRunner.Out", Arg(a, "-trailerOut") ?? Path.GetFullPath("TrailerOut"));
        SessionState.SetString("TrailerRunner.Mode", Arg(a, "-trailerMode") ?? "explore");
        var only = Arg(a, "-trailerOnly") ?? ""; SessionState.SetString("TrailerRunner.Only", only == "none" ? "" : only);
        SessionState.SetString("TrailerRunner.Assets", Arg(a, "-trailerAssets") ?? "");
        SessionState.SetString("TrailerRunner.Ffmpeg", Arg(a, "-trailerFfmpeg") ?? "ffmpeg");
        PlayerPrefs.DeleteAll();
        ShaderUtil.allowAsyncCompilation = false;
        SessionState.SetBool("TrailerRunner.Active", true);
        EditorSceneManager.OpenScene("Assets/Main.unity");
        EditorApplication.EnterPlaymode();
    }

    static string Arg(string[] a, string key)
    {
        int i = Array.IndexOf(a, key);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    static bool started;

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredPlayMode || started) return;
        started = true;
        TrailerRig.OutDir = SessionState.GetString("TrailerRunner.Out", "TrailerOut");
        TrailerRig.Mode = SessionState.GetString("TrailerRunner.Mode", "explore");
        TrailerRig.Only = SessionState.GetString("TrailerRunner.Only", "");
        TrailerRig.Ffmpeg = SessionState.GetString("TrailerRunner.Ffmpeg", "ffmpeg");
        string assets = SessionState.GetString("TrailerRunner.Assets", "");
        TrailerRig.HandPng = Path.Combine(assets, "hand.png");
        TrailerRig.RingPng = Path.Combine(assets, "ring.png");
        TrailerRig.DotPng = Path.Combine(assets, "dot.png");
        var go = new GameObject("Trailer Rig");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<TrailerRig>();
    }
}
