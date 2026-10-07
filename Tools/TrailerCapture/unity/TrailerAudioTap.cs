// Sandbox-only. Records every voice the game starts (clip, start frame, per-frame volume and pitch) so
// the clip's audio can be rebuilt offline in game time, frame-exact with the captured video.
using System.Collections.Generic;

using UnityEngine;

public static class TrailerAudioTap
{
    public class Voice
    {
        public int id;
        public AudioSource src;
        public AudioClip clip;
        public string path;
        public int startFrame, endFrame = -1;
        public float startTime;
        public bool loop;
        public string reason;
        public readonly List<int> frames = new List<int>();
        public readonly List<float> vol = new List<float>();
        public readonly List<float> pitch = new List<float>();
        public float lastVol, lastPitch = 1f;
    }

    public static bool Enabled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Arm()
    {
#if UNITY_EDITOR
        Enabled = UnityEditor.SessionState.GetBool("TrailerRunner.Active", false);
#endif
        Active.Clear();
        Done.Clear();
    }
    public static readonly List<Voice> Active = new List<Voice>();
    public static readonly List<Voice> Done = new List<Voice>();
    public static int PlayCalls, StopCalls, RealPlaying;
    static int nextId;

    public static void Played(AudioSource s)
    {
        if (!Enabled || s == null) return;
        PlayCalls++;
        Detach(s, true);
        if (s.clip == null) return;
        var v = new Voice
        {
            id = nextId++, src = s, clip = s.clip, startFrame = Time.frameCount, startTime = s.time, loop = s.loop,
            lastVol = s.volume, lastPitch = s.pitch,
        };
#if UNITY_EDITOR
        v.path = UnityEditor.AssetDatabase.GetAssetPath(s.clip);
#endif
        Active.Add(v);
    }

    public static void Stopped(AudioSource s)
    {
        if (!Enabled || s == null) return;
        StopCalls++;
        Detach(s, false);
    }

    /// <summary>
    /// The source is being stopped or reused. A voice that is still audibly playing (in real time) is cut
    /// here; one that already finished in real time keeps going in game time until its clip ends.
    /// </summary>
    static void Detach(AudioSource s, bool replay)
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            var v = Active[i];
            if (v.src != s) continue;
            if (s.isPlaying || v.loop)
            {
                if (s.isPlaying) RealPlaying++;
                End(i, replay ? "restart" : "stop");
            }
            else v.src = null;   // detached: finishes on its own clock with its last volume
        }
    }

    static void End(int i, string why)
    {
        var v = Active[i];
        v.endFrame = Time.frameCount;
        v.reason = why;
        Done.Add(v);
        Active.RemoveAt(i);
    }

    /// <summary>Called once per frame, late, after the game has touched its sources.</summary>
    public static void Sample()
    {
        if (!Enabled) return;
        int f = Time.frameCount;
        float dt = Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.deltaTime;
        float listener = AudioListener.pause ? 0f : AudioListener.volume;
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            var v = Active[i];
            if (v.src != null && v.src.clip != v.clip) v.src = null;
            if (v.src != null)
            {
                v.lastVol = (v.src.mute || !v.src.isActiveAndEnabled) ? 0f : v.src.volume * listener;
                v.lastPitch = v.src.pitch;
            }
            v.frames.Add(f);
            v.vol.Add(v.lastVol);
            v.pitch.Add(v.lastPitch);
            float played = (f - v.startFrame + 1) * dt * Mathf.Abs(v.lastPitch);
            if (!v.loop && played >= v.clip.length - v.startTime + 0.05f) End(i, "end");
        }
    }
}
