using System;

using Core.Audio;

using UnityEngine;

namespace FruitBlast.Audio
{
    /// <summary>
    /// The one call gameplay and UI use to make a sound: <c>Sfx.Play(Cue.BoardSwap)</c>. The cue id is looked
    /// up in the <see cref="SoundBank"/>; playback goes through <see cref="AudioSystem"/> so the player's
    /// volume sliders and mute apply. Unknown ids, empty entries and missing banks are silent, never errors.
    /// </summary>
    public static class Sfx
    {
        const float MinPitch = 0.5f;
        const float MaxPitch = 2f;

        static readonly string[] PrefKeys =
        {
            "Audio_Volume_Music", "Audio_Volume_UI", "Audio_Volume_SFX", "Audio_Volume_Voice"
        };

        /// <summary>Silences every cue and the music (for example while a video plays).</summary>
        public static bool Muted { get; set; }

        /// <summary>
        /// Raised for every <see cref="Play"/> and <see cref="PlayMusic"/> call, before anything else, even when the
        /// cue has no clip or is throttled. Haptics and tests listen to this. Arguments: cue id, step.
        /// </summary>
        public static event Action<string, int> CueRaised;

        // ── Sound effects ───────────────────────────────────────────────────────

        /// <summary>
        /// Plays a cue. <paramref name="step"/> raises the pitch by the entry's pitch step per step and, for
        /// entries with several clips, picks the clip for that step (1 is the first). Returns true when a sound started.
        /// </summary>
        public static bool Play(string id, int step = 0, float volumeScale = 1f)
        {
            CueRaised?.Invoke(id, step);
            if (Muted || string.IsNullOrEmpty(id) || !Application.isPlaying) return false;

            var bank = SoundBank.Active;
            if (bank == null) return false;
            var entry = bank.Find(id);
            if (entry == null || !entry.HasClip) return false;

            // Music cues are routed to the crossfading player.
            if (entry.loop || entry.channel == AudioChannelType.Music)
                return StartMusic(entry, DefaultFade);

            float now = Time.unscaledTime;
            if (!entry.CanPlay(now)) return false;

            float level = ChannelVolume(entry.channel);
            if (level <= 0.0001f) return false;

            var clip = entry.Pick(step);
            if (clip == null) return false;

            float pitch = UnityEngine.Random.Range(entry.pitch.x, entry.pitch.y) + entry.pitchStep * Mathf.Max(0, step);
            pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            float volume = Mathf.Clamp01(entry.volume * volumeScale);

            bool started = false;
            var channel = AudioSystem.GetChannel(entry.channel);
            if (channel != null)
            {
                channel.Refresh();
                if (channel.PoolAvailable > 0)
                    started = AudioSystem.PlayAudio(clip, entry.channel, SourceMode.Playing, volume, pitch) != null;
            }
            if (!started) started = FallbackVoices.Play(clip, volume * level, pitch);

            if (started) entry.Claim(now, clip.length / pitch);
            return started;
        }

        /// <summary>
        /// Plays a raw clip on the shared SFX voices (no cue, no cooldown). For per-item clips that
        /// used to need an AudioSource on every board piece. Returns true when a sound started.
        /// </summary>
        public static bool PlayClip(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (Muted || clip == null || !Application.isPlaying) return false;
            float level = ChannelVolume(AudioChannelType.SFX);
            if (level <= 0.0001f) return false;
            var channel = AudioSystem.GetChannel(AudioChannelType.SFX);
            if (channel != null)
            {
                channel.Refresh();
                if (channel.PoolAvailable > 0 && AudioSystem.PlayAudio(clip, AudioChannelType.SFX, SourceMode.Playing, Mathf.Clamp01(volume), pitch) != null)
                    return true;
            }
            return FallbackVoices.Play(clip, Mathf.Clamp01(volume) * level, pitch);
        }

        /// <summary>True when the cue exists in the bank and has at least one clip.</summary>
        public static bool Has(string id)
        {
            var bank = SoundBank.Active;
            if (bank == null) return false;
            var entry = bank.Find(id);
            return entry != null && entry.HasClip;
        }

        // ── Music ───────────────────────────────────────────────────────────────

        const float DefaultFade = 0.8f;

        /// <summary>Id of the music currently playing (or fading in), or null.</summary>
        public static string CurrentMusic => MusicPlayer.CurrentId;

        /// <summary>
        /// Crossfades to the music cue. Keeps the current music when the cue has no clip, and does nothing
        /// when that music is already playing.
        /// </summary>
        public static void PlayMusic(string id, float fade = DefaultFade)
        {
            CueRaised?.Invoke(id, 0);
            if (Muted || string.IsNullOrEmpty(id) || !Application.isPlaying) return;

            var bank = SoundBank.Active;
            var entry = bank != null ? bank.Find(id) : null;
            if (entry == null || !entry.HasClip) return;
            StartMusic(entry, fade);
        }

        /// <summary>Fades the music out over <paramref name="fade"/> seconds.</summary>
        public static void StopMusic(float fade = DefaultFade) => MusicPlayer.Stop(fade);

        static bool StartMusic(SoundBank.Entry entry, float fade)
        {
            MusicPlayer.Play(entry, fade);
            return true;
        }

        // ── Shared with the music player ────────────────────────────────────────

        /// <summary>
        /// Current volume for a channel: the AudioSystem channel when it exists (slider and mute), otherwise the
        /// saved slider value. Zero while <see cref="Muted"/>.
        /// </summary>
        internal static float ChannelVolume(AudioChannelType type)
        {
            if (Muted) return 0f;
            var channel = AudioSystem.GetChannel(type);
            if (channel != null) return channel.Volume;

            int index = (int)type;
            if ((uint)index >= (uint)PrefKeys.Length) return 1f;
            return Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeys[index], 1f));
        }
    }

    /// <summary>
    /// A few plain AudioSources used when the AudioSystem (or the cue's channel, or a free pooled source) is
    /// not available, so cues still play. Volumes are scaled by the saved slider by the caller.
    /// </summary>
    internal static class FallbackVoices
    {
        const int Size = 6;

        static GameObject host;
        static AudioSource[] sources;
        static int next;
        static bool hooked;

        internal static bool Play(AudioClip clip, float volume, float pitch)
        {
            if (clip == null || !Application.isPlaying) return false;
            if (host == null || sources == null) Create();

            int pick = -1;
            for (int i = 0; i < Size; i++)
            {
                int index = (next + i) % Size;
                if (sources[index] != null && !sources[index].isPlaying) { pick = index; break; }
            }
            if (pick < 0) pick = next;      // all busy: take over the oldest
            next = (pick + 1) % Size;

            var src = sources[pick];
            if (src == null) return false;
            src.Stop();
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume);
            src.pitch = pitch;
            src.loop = false;
            src.Play();
            return true;
        }

        static void Create()
        {
            host = new GameObject("Audio Cue Voices") { hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(host);

            sources = new AudioSource[Size];
            for (int i = 0; i < Size; i++)
            {
                var src = host.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                sources[i] = src;
            }
            next = 0;

            if (!hooked)
            {
                hooked = true;
                Application.quitting += Cleanup;
            }
        }

        static void Cleanup()
        {
            // DontSave objects would otherwise outlive play mode in the editor.
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
            host = null;
            sources = null;
        }
    }
}
