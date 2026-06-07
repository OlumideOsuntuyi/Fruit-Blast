using System;
using System.Collections.Generic;

using UnityEngine;

namespace Core.Audio
{
    // ─────────────────────────────────────────────
    //  Enums & Data Structs
    // ─────────────────────────────────────────────

    public enum AudioChannelType : byte
    {
        Music,
        UI,
        SFX,
        Voice
    }

    public enum SourceMode : byte
    {
        /// <summary>Manually managed — never auto-returned to pool.</summary>
        None,
        /// <summary>Auto-returned to pool once AudioSource stops playing.</summary>
        Playing,
        /// <summary>Auto-returned to pool when AudioSource has no clip assigned.</summary>
        Clip
    }

    [System.Serializable]
    public struct AudioChannelData
    {
        public AudioChannelType type;
        [Min(1)] public int capacity;
        [Range(0f, 1f)] public float defaultVolume;
    }

    // ─────────────────────────────────────────────
    //  PooledSource
    // ─────────────────────────────────────────────

    [System.Serializable]
    public class PooledSource
    {
        public AudioSource source;
        public SourceMode retrievalMode;

        public void Generate(string label = "Pooled")
        {
            var obj = new GameObject($"[Audio] {label}");
            obj.hideFlags = HideFlags.HideInHierarchy;
            source = obj.AddComponent<AudioSource>();
            source.playOnAwake = false;
        }

        /// <summary>Resets the source to a clean state before returning to the pool.</summary>
        public void Reset()
        {
            if (source == null) return;
            source.Stop();
            source.clip = null;
            source.volume = 1f;
            source.pitch = 1f;
            source.loop = false;
            source.spatialBlend = 0f;
            source.transform.SetParent(null);
            source.transform.position = Vector3.zero;
            retrievalMode = SourceMode.None;
        }
    }

    // ─────────────────────────────────────────────
    //  AudioChannel
    // ─────────────────────────────────────────────

    public class AudioChannel
    {
        // ── Config ──────────────────────────────
        private readonly int capacity;
        private readonly AudioChannelType type;

        // ── Pool ────────────────────────────────
        private readonly Queue<PooledSource> pool;
        private readonly List<PooledSource> running;

        // ── State ───────────────────────────────
        private float volume = 1f;
        private bool muted;

        // ── Events ──────────────────────────────

        /// <summary>
        /// Fired when the raw (unmuted) volume changes via <see cref="SetVolume"/>.
        /// Subscribers receive the new raw value in [0, 1].
        /// This is intentionally separate from mute so UI sliders always reflect
        /// the "remembered" volume level, not the silenced state.
        /// </summary>
        public event Action<float> OnVolumeChanged;

        /// <summary>
        /// Fired when the mute state changes via <see cref="SetMute"/>.
        /// Subscribers receive the new muted boolean.
        /// </summary>
        public event Action<bool> OnMuteChanged;
        private string KEY => $"Audio_Volume_{type}";

        // ── Public accessors ────────────────────
        public AudioChannelType Type => type;
        public float Volume => muted ? 0f : volume;
        public float RawVolume => volume;
        public bool IsMuted => muted;
        public int PoolAvailable => pool.Count;
        public int PoolRunning => running.Count;
        public int Capacity => capacity;

        // ────────────────────────────────────────
        public AudioChannel(int capacity, AudioChannelType type)
        {
            this.capacity = Mathf.Max(1, capacity);
            this.type = type;
            pool = new Queue<PooledSource>(this.capacity);
            running = new List<PooledSource>(this.capacity);
        }

        // ── Pool initialisation ─────────────────
        public void Fill()
        {
            volume = PlayerPrefs.GetFloat(KEY, volume);
            while (pool.Count < capacity)
            {
                var s = new PooledSource();
                s.Generate(type.ToString());
                pool.Enqueue(s);
            }
        }

        // ── Refresh: sweep finished sources back to pool ──
        public void Refresh()
        {
            for (int i = running.Count - 1; i >= 0; i--)
            {
                var s = running[i];
                if (s.source == null) { running.RemoveAt(i); continue; }

                bool done = s.retrievalMode switch
                {
                    SourceMode.Playing => !s.source.isPlaying,
                    SourceMode.Clip => !s.source.clip,
                    _ => false
                };

                if (!done) continue;

                running.RemoveAt(i);
                s.Reset();
                pool.Enqueue(s);
            }
        }

        // ── Get a source from the pool ──────────
        public AudioSource Get(SourceMode mode)
        {
            Refresh();

            PooledSource s;
            if (pool.Count == 0)
            {
                // Pool exhausted → overflow source (not tracked for auto-return)
                Debug.LogWarning($"[AudioChannel:{type}] Pool exhausted (cap={capacity}). Spawning overflow source.");
                s = new PooledSource();
                s.Generate($"{type}_Overflow");
            }
            else
            {
                s = pool.Dequeue();
            }

            s.retrievalMode = mode;
            s.source.volume = Volume;
            running.Add(s);
            return s.source;
        }

        // ── Manually return a source to the pool ──
        public void Return(AudioSource source)
        {
            for (int i = running.Count - 1; i >= 0; i--)
            {
                if (running[i].source != source) continue;

                var s = running[i];
                running.RemoveAt(i);
                s.Reset();
                pool.Enqueue(s);
                return;
            }

            // Source wasn't tracked (e.g. overflow) — just stop it
            source.Stop();
            source.clip = null;
            Refresh();
        }

        // ── Volume / mute ───────────────────────

        /// <summary>
        /// Sets the raw volume for this channel and immediately applies it to all
        /// currently running sources.  Fires <see cref="OnVolumeChanged"/>.
        /// </summary>
        public void SetVolume(float value)
        {
            float clamped = Mathf.Clamp01(value);

            // Skip redundant updates — avoids unnecessary event spam
            if (Mathf.Approximately(clamped, volume)) return;

            volume = clamped;
            ApplyVolumeToRunning();
            OnVolumeChanged?.Invoke(volume);

            PlayerPrefs.SetFloat(KEY, volume);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Mutes or unmutes the channel without touching the stored volume level.
        /// Fires <see cref="OnMuteChanged"/>.
        /// </summary>
        public void SetMute(bool mute)
        {
            if (muted == mute) return;

            muted = mute;
            ApplyVolumeToRunning();
            OnMuteChanged?.Invoke(muted);
        }

        // ── Playback control ────────────────────
        public void StopAll()
        {
            foreach (var s in running)
                if (s.source) s.source.Stop();

            Refresh(); // immediately reclaim all stopped sources
        }

        public void PauseAll()
        {
            foreach (var s in running)
                if (s.source) s.source.Pause();
        }

        public void ResumeAll()
        {
            foreach (var s in running)
                if (s.source) s.source.UnPause();
        }

        // ────────────────────────────────────────
        private void ApplyVolumeToRunning()
        {
            float v = Volume;
            foreach (var s in running)
                if (s.source) s.source.volume = v;
        }
    }
}