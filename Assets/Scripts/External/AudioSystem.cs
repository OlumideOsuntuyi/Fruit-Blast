using System.Collections.Generic;

using LostOasis;

using UnityEngine;

namespace Core.Audio
{
    [DefaultExecutionOrder(-30)]
    public class AudioSystem : Singleton<AudioSystem>
    {
        // ── Static state ─────────────────────────────────────────────────────
        private static Dictionary<AudioChannelType, AudioChannel> channels;
        private static Dictionary<string, AudioClipData> clipBank;

        // ── Serialised fields ─────────────────────────────────────────────────
        [SerializeField] private List<AudioChannelData> channelsData = new();
        [SerializeField] private List<AudioClipData> clipsData = new();

        // ── Editor-accessible references ─────────────────────────────────────
        // (Used by AudioSystemEditor; read-only at runtime)
        internal List<AudioChannelData> ChannelsData => channelsData;
        internal List<AudioClipData> ClipsData => clipsData;

        // ─────────────────────────────────────────────────────────────────────
        //  Lifecycle
        // ─────────────────────────────────────────────────────────────────────

        private void Awake()
        {
            // Case-insensitive lookup so "Button" and "button" match
            clipBank = new Dictionary<string, AudioClipData>(System.StringComparer.OrdinalIgnoreCase);
            channels = new Dictionary<AudioChannelType, AudioChannel>();

            // ── Register clips ──
            foreach (var data in clipsData)
            {
                if (data.clip == null)
                {
                    Debug.LogWarning($"[AudioSystem] Clip entry '{data.uniqueName}' has no AudioClip assigned — skipped.");
                    continue;
                }

                string key = data.uniqueName.MegaTrim();
                if (string.IsNullOrEmpty(key))
                {
                    Debug.LogWarning("[AudioSystem] Clip entry has an empty name — skipped.");
                    continue;
                }

                if (!clipBank.TryAdd(key, data))
                    Debug.LogWarning($"[AudioSystem] Duplicate clip key '{key}' — second entry ignored.");
            }

            // ── Build channels ──
            foreach (var cd in channelsData)
            {
                if (channels.ContainsKey(cd.type))
                {
                    Debug.LogWarning($"[AudioSystem] Duplicate channel type '{cd.type}' — second entry ignored.");
                    continue;
                }

                var channel = new AudioChannel(cd.capacity, cd.type);
                channel.SetVolume(cd.defaultVolume > 0f ? cd.defaultVolume : 1f);
                channel.Fill();
                channels.Add(cd.type, channel);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Convenience (instance) API  — usable from UnityEvents & inspector
        // ─────────────────────────────────────────────────────────────────────

        public void PlayButton() => PlayUI("button");
        public void PlayUI(string name) => PlayAudio(name, AudioChannelType.UI, SourceMode.Playing);
        public void PlaySFX(string name) => PlayAudio(name, AudioChannelType.SFX, SourceMode.Playing);
        public void PlayMusic(string name) => PlayAudio(name, AudioChannelType.Music, SourceMode.Playing);

        /// <summary>
        /// Instance wrapper for <see cref="SetChannelVolume"/> so it can be
        /// called from UnityEvents or inspector callbacks without static syntax.
        /// </summary>
        public void SetVolume(AudioChannelType type, float volume) =>
            SetChannelVolume(type, volume);

        // ─────────────────────────────────────────────────────────────────────
        //  Core static playback API
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Plays a registered clip by name on the given channel.
        /// Returns the AudioSource used, or null if the channel doesn't exist.
        /// </summary>
        public static AudioSource PlayAudio(
            string clipName,
            AudioChannelType type,
            SourceMode mode,
            float volume = 1f,
            float pitch = 1f)
        {
            if (!TryGetChannel(type, out var channel)) return null;

            var src = channel.Get(mode);
            if (src == null) return null;

            if (clipBank.TryGetValue(clipName.MegaTrim(), out var data))
                src.clip = data.clip;
            else
                Debug.LogWarning($"[AudioSystem] Clip '{clipName}' not found in bank.");

            src.volume = volume * channel.Volume;
            src.pitch = pitch;
            src.Play();
            return src;
        }

        /// <summary>
        /// Plays a direct AudioClip reference without the bank lookup.
        /// </summary>
        public static AudioSource PlayAudio(
            AudioClip clip,
            AudioChannelType type,
            SourceMode mode,
            float volume = 1f,
            float pitch = 1f)
        {
            if (!TryGetChannel(type, out var channel)) return null;

            var src = channel.Get(mode);
            if (src == null) return null;

            src.clip = clip;
            src.volume = volume * channel.Volume;
            src.pitch = pitch;
            src.Play();
            return src;
        }

        /// <summary>Returns a raw, unconfigured AudioSource from the pool.</summary>
        public static AudioSource GetPlainSource(AudioChannelType type, SourceMode mode)
        {
            return TryGetChannel(type, out var ch) ? ch.Get(mode) : null;
        }

        /// <summary>Manually return a source you obtained via GetPlainSource or PlayAudio.</summary>
        public static void ReleaseSource(AudioSource source, AudioChannelType type)
        {
            if (TryGetChannel(type, out var ch)) ch.Return(source);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Channel volume control
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Sets the volume for the given channel and immediately applies it to all
        /// currently running AudioSources.  Also fires <c>AudioChannel.OnVolumeChanged</c>
        /// so any linked UI (e.g. <see cref="ChannelVolumeSliderLinkage"/>) updates
        /// without polling.
        /// </summary>
        public static void SetChannelVolume(AudioChannelType type, float volume)
        {
            if (TryGetChannel(type, out var ch)) ch.SetVolume(volume);
        }

        public static void SetChannelMute(AudioChannelType type, bool muted)
        {
            if (TryGetChannel(type, out var ch)) ch.SetMute(muted);
        }

        public static void PauseChannel(AudioChannelType type)
        {
            if (TryGetChannel(type, out var ch)) ch.PauseAll();
        }

        public static void ResumeChannel(AudioChannelType type)
        {
            if (TryGetChannel(type, out var ch)) ch.ResumeAll();
        }

        public static void StopChannel(AudioChannelType type)
        {
            if (TryGetChannel(type, out var ch)) ch.StopAll();
        }

        public static void StopAll()
        {
            if (channels == null) return;
            foreach (var ch in channels.Values) ch.StopAll();
        }

        public static void PauseAll()
        {
            if (channels == null) return;
            foreach (var ch in channels.Values) ch.PauseAll();
        }

        public static void ResumeAll()
        {
            if (channels == null) return;
            foreach (var ch in channels.Values) ch.ResumeAll();
        }

        // ─────────────────────────────────────────────────────────────────────
        //  Queries
        // ─────────────────────────────────────────────────────────────────────

        public static bool HasClip(string name) =>
            clipBank != null && clipBank.ContainsKey(name?.Trim() ?? "");

        public static AudioChannel GetChannel(AudioChannelType type) =>
            channels != null && channels.TryGetValue(type, out var ch) ? ch : null;

        // ─────────────────────────────────────────────────────────────────────
        //  Helpers
        // ─────────────────────────────────────────────────────────────────────

        private static bool TryGetChannel(AudioChannelType type, out AudioChannel channel)
        {
            channel = null;
            if (channels == null || !channels.TryGetValue(type, out channel))
            {
                Debug.LogError($"[AudioSystem] Channel '{type}' not found. Is AudioSystem initialised?");
                return false;
            }
            return true;
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Data structs (public so the custom editor can reference them)
    // ─────────────────────────────────────────────────────────────────────────

    [System.Serializable]
    public struct AudioClipData
    {
        public string uniqueName;
        public AudioClip clip;
    }
}