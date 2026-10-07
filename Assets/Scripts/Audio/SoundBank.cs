using System;
using System.Collections.Generic;

using Core.Audio;

using UnityEngine;

namespace FruitBlast.Audio
{
    /// <summary>
    /// Maps cue ids (see <see cref="Cue"/>) to audio clips and playback settings. One asset lives at
    /// <c>Resources/Audio/FruitSoundBank</c>; <see cref="Sfx"/> reads it. An entry with no clips is simply
    /// silent, so the game runs fine while sounds are still being collected.
    /// </summary>
    [CreateAssetMenu(menuName = "Fruit Blast/Audio/Sound Bank", fileName = "FruitSoundBank")]
    public sealed class SoundBank : ScriptableObject
    {
        /// <summary>Resources path (no extension) the bank is loaded from at runtime.</summary>
        public const string ResourcesPath = "Audio/FruitSoundBank";

        /// <summary>Everything the player hears for one cue id.</summary>
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Cue id, e.g. board.swap. See the Cue class for the full list.")]
            public string id;
            [Tooltip("Variations. One is picked at random (never the same twice in a row); entries that climb with a " +
                     "step (cascade, stars) use the clip matching the step instead.")]
            public List<AudioClip> clips = new List<AudioClip>();
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("Random pitch range picked for every play.")]
            public Vector2 pitch = new Vector2(0.96f, 1.04f);
            [Tooltip("Minimum seconds between two plays of this cue.")]
            [Min(0f)] public float minInterval = 0.04f;
            [Tooltip("Which volume slider scales this cue.")]
            public AudioChannelType channel = AudioChannelType.SFX;
            [Tooltip("How many copies may overlap before new ones are dropped.")]
            [Min(1)] public int maxVoices = 4;
            [Tooltip("Pitch added per step (combo, star, fill count).")]
            public float pitchStep;
            [Tooltip("Loops until replaced (music).")]
            public bool loop;
            [TextArea(1, 3)] public string note;

            // ── Runtime state (never serialised) ────────────────────────────────
            [NonSerialized] float lastPlay = float.NegativeInfinity;
            [NonSerialized] int lastPick = -1;
            [NonSerialized] float[] voiceEnds;

            /// <summary>True when at least one clip is assigned.</summary>
            public bool HasClip
            {
                get
                {
                    if (clips == null) return false;
                    for (int i = 0; i < clips.Count; i++)
                        if (clips[i] != null) return true;
                    return false;
                }
            }

            /// <summary>Number of assigned (non-null) clips.</summary>
            public int ClipCount
            {
                get
                {
                    int n = 0;
                    if (clips == null) return 0;
                    for (int i = 0; i < clips.Count; i++)
                        if (clips[i] != null) n++;
                    return n;
                }
            }

            /// <summary>
            /// Chooses a clip: the one matching <paramref name="step"/> when there are several and step &gt; 0
            /// (step 1 is the first clip, past the last it stays on the last), otherwise a random one that
            /// differs from the previous pick.
            /// </summary>
            public AudioClip Pick(int step)
            {
                int count = ClipCount;
                if (count == 0) return null;

                int target;
                if (count == 1)
                {
                    target = 0;
                }
                else if (step > 0)
                {
                    target = Mathf.Min(step - 1, count - 1);
                }
                else
                {
                    if (lastPick >= count) lastPick = -1;
                    target = UnityEngine.Random.Range(0, count - 1);
                    if (lastPick >= 0 && target >= lastPick) target++;
                }
                lastPick = target;

                for (int i = 0; i < clips.Count; i++)
                {
                    var c = clips[i];
                    if (c == null) continue;
                    if (target-- == 0) return c;
                }
                return null;
            }

            /// <summary>Whether <see cref="minInterval"/> and <see cref="maxVoices"/> allow another play at <paramref name="now"/>.</summary>
            public bool CanPlay(float now)
            {
                if (lastPlay > now) lastPlay = float.NegativeInfinity;    // the clock restarted
                if (now - lastPlay < minInterval) return false;
                if (voiceEnds == null) return true;

                int limit = Mathf.Max(1, maxVoices);
                int running = 0;
                for (int i = 0; i < voiceEnds.Length; i++)
                    if (voiceEnds[i] > now && voiceEnds[i] < now + 120f) running++;
                return running < limit;
            }

            /// <summary>Records a play that lasts <paramref name="duration"/> seconds.</summary>
            public void Claim(float now, float duration)
            {
                lastPlay = now;
                int limit = Mathf.Max(1, maxVoices);
                if (voiceEnds == null || voiceEnds.Length != limit) voiceEnds = new float[limit];

                int slot = 0;
                float earliest = float.MaxValue;
                for (int i = 0; i < voiceEnds.Length; i++)
                {
                    float end = voiceEnds[i];
                    if (end <= now || end >= now + 120f) { slot = i; break; }
                    if (end < earliest) { earliest = end; slot = i; }
                }
                voiceEnds[slot] = now + Mathf.Max(0.05f, duration);
            }

            /// <summary>Forgets throttling state (new play session).</summary>
            public void ResetRuntime()
            {
                lastPlay = float.NegativeInfinity;
                lastPick = -1;
                voiceEnds = null;
            }
        }

        [SerializeField] List<Entry> entries = new List<Entry>();

        [NonSerialized] Dictionary<string, Entry> lookup;

        // ── Access ──────────────────────────────────────────────────────────────

        /// <summary>The entries, in asset order. Editing the list at runtime needs <see cref="Invalidate"/>.</summary>
        public List<Entry> Entries => entries;

        /// <summary>Finds an entry by id (case-insensitive); null when missing.</summary>
        public Entry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (lookup == null) BuildLookup();
            return lookup.TryGetValue(id, out var e) ? e : null;
        }

        /// <summary>Every id in the bank, in asset order.</summary>
        public List<string> Ids()
        {
            var list = new List<string>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && !string.IsNullOrEmpty(entries[i].id)) list.Add(entries[i].id);
            return list;
        }

        /// <summary>Drops the id cache. Call after adding, removing or renaming entries in code.</summary>
        public void Invalidate() => lookup = null;

        void BuildLookup()
        {
            lookup = new Dictionary<string, Entry>(entries.Count, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null || string.IsNullOrEmpty(e.id)) continue;
                lookup.TryAdd(e.id.Trim(), e);
            }
        }

        void OnEnable() => lookup = null;

        void OnValidate() => lookup = null;

        // ── Validation ──────────────────────────────────────────────────────────

        /// <summary>
        /// Checks the bank for mistakes and returns how many it found. When <paramref name="report"/> is given,
        /// one message per problem is appended. Entries without clips are reported (they play nothing).
        /// </summary>
        public int Validate(List<string> report = null)
        {
            int problems = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null) { Add(ref problems, report, $"Entry {i} is empty."); continue; }
                if (string.IsNullOrWhiteSpace(e.id)) { Add(ref problems, report, $"Entry {i} has no id."); continue; }

                string id = e.id.Trim();
                if (!seen.Add(id)) Add(ref problems, report, $"'{id}' appears more than once; only the first is used.");
                if (Array.IndexOf(Cue.All, id) < 0) Add(ref problems, report, $"'{id}' is not a known cue id.");

                if (!e.HasClip) Add(ref problems, report, $"'{id}' has no clips.");
                else if (e.ClipCount != e.clips.Count) Add(ref problems, report, $"'{id}' has an empty clip slot.");

                if (e.volume <= 0f) Add(ref problems, report, $"'{id}' has volume 0.");
                if (e.pitch.x > e.pitch.y) Add(ref problems, report, $"'{id}' pitch range is reversed.");
                if (e.pitch.x <= 0.1f) Add(ref problems, report, $"'{id}' pitch is too low.");
                if (id.StartsWith("music.", StringComparison.OrdinalIgnoreCase) &&
                    (e.channel != AudioChannelType.Music || !e.loop))
                    Add(ref problems, report, $"'{id}' is music but is not on the Music channel with Loop on.");
            }

            for (int i = 0; i < Cue.All.Length; i++)
                if (!seen.Contains(Cue.All[i])) Add(ref problems, report, $"'{Cue.All[i]}' is missing from the bank.");

            return problems;
        }

        static void Add(ref int count, List<string> report, string message)
        {
            count++;
            report?.Add(message);
        }

        // ── Active bank ─────────────────────────────────────────────────────────
        static SoundBank active;
        static bool loaded;

        /// <summary>The bank loaded from Resources (once). Null when the asset does not exist.</summary>
        public static SoundBank Active
        {
            get
            {
                if (!loaded) Reload();
                return active;
            }
        }

        /// <summary>Loads the bank from Resources again (after the asset was created or replaced).</summary>
        public static void Reload()
        {
            loaded = true;
            active = Resources.Load<SoundBank>(ResourcesPath);
            if (active == null) return;

            active.lookup = null;
            for (int i = 0; i < active.entries.Count; i++)
                active.entries[i]?.ResetRuntime();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            active = null;
            loaded = false;
        }
    }
}
