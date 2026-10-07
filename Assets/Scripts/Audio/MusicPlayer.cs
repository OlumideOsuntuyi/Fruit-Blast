using Core.Audio;

using UnityEngine;

namespace FruitBlast.Audio
{
    /// <summary>
    /// Plays background music with crossfades: two AudioSources, one fading in while the other fades out.
    /// Volumes follow the Music channel (slider and mute) live, so moving the slider changes what is
    /// playing right now. Created on demand by <see cref="Sfx.PlayMusic"/>; nothing runs while it is idle.
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class MusicPlayer : MonoBehaviour
    {
        static MusicPlayer instance;

        /// <summary>Id of the music that is playing (or fading in), or null.</summary>
        internal static string CurrentId => instance != null ? instance.currentId : null;

        sealed class Voice
        {
            public AudioSource src;
            public SoundBank.Entry entry;
            public float level;     // fade factor 0..1
            public float target;    // where the fade is heading
            public float speed;     // fade factor per second
            public float entryVolume = 1f;
        }

        Voice a, b, cur;
        string currentId;

        // ── Entry points ────────────────────────────────────────────────────────

        /// <summary>Crossfades to <paramref name="entry"/> (nothing happens when it is already the current music).</summary>
        internal static void Play(SoundBank.Entry entry, float fade)
        {
            var player = Ensure();
            if (player != null) player.Begin(entry, fade);
        }

        /// <summary>Fades the current music out.</summary>
        internal static void Stop(float fade)
        {
            if (instance != null) instance.End(fade);
        }

        static MusicPlayer Ensure()
        {
            if (instance != null) return instance;
            if (!Application.isPlaying) return null;

            var go = new GameObject("Music Player") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MusicPlayer>();
            return instance;
        }

        // ── Lifecycle ───────────────────────────────────────────────────────────

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            a = NewVoice();
            b = NewVoice();
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void OnApplicationQuit()
        {
            // DontSave objects would otherwise outlive play mode in the editor.
            if (Application.isEditor) DestroyImmediate(gameObject);
        }

        Voice NewVoice()
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            return new Voice { src = src };
        }

        // ── Fading ──────────────────────────────────────────────────────────────

        void Begin(SoundBank.Entry entry, float fade)
        {
            if (entry == null || a == null) return;
            if (cur != null && cur.entry == entry && cur.target > 0f)
            {
                cur.entryVolume = entry.volume;
                return;
            }

            var clip = entry.Pick(0);
            if (clip == null) return;

            var next = cur == a ? b : a;
            float speed = fade > 0.01f ? 1f / fade : 1000f;

            if (cur != null)
            {
                cur.target = 0f;
                cur.speed = speed;
            }

            next.src.Stop();
            next.src.clip = clip;
            next.src.loop = entry.loop;
            next.src.pitch = 1f;
            next.entry = entry;
            next.entryVolume = entry.volume;
            next.level = fade > 0.01f ? 0f : 1f;
            next.target = 1f;
            next.speed = speed;
            next.src.volume = next.level * next.entryVolume * Sfx.ChannelVolume(AudioChannelType.Music);
            next.src.Play();

            cur = next;
            currentId = entry.id;
        }

        void End(float fade)
        {
            if (cur == null) return;
            cur.target = 0f;
            cur.speed = fade > 0.01f ? 1f / fade : 1000f;
            cur = null;
            currentId = null;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float channel = Sfx.ChannelVolume(AudioChannelType.Music);
            Step(a, dt, channel);
            Step(b, dt, channel);
        }

        static void Step(Voice v, float dt, float channel)
        {
            if (v == null || v.src == null || v.src.clip == null) return;

            if (!Mathf.Approximately(v.level, v.target))
                v.level = Mathf.MoveTowards(v.level, v.target, v.speed * dt);

            v.src.volume = v.level * v.entryVolume * channel;

            if (v.target <= 0f && v.level <= 0f)
            {
                v.src.Stop();
                v.src.clip = null;
                v.entry = null;
            }
        }
    }
}
