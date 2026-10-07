using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using Core.Audio;

using FruitBlast.Audio;

using UnityEditor;

using UnityEngine;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Keeps the <see cref="SoundBank"/> asset in step with the <see cref="Cue"/> list: creates it when it is
    /// missing, adds entries for new cue ids, assigns clips from <c>Assets/Content/Audio</c> by file name, and
    /// writes <c>Docs/AUDIO_CUES.md</c>. Never removes an entry and never replaces a clip the user assigned.
    /// </summary>
    [InitializeOnLoad]
    public static class SoundBankTools
    {
        public const string BankFolder = "Assets/Resources/Audio";
        public const string BankPath = BankFolder + "/FruitSoundBank.asset";
        public const string AudioRoot = "Assets/Content/Audio";

        const string MenuRoot = "Tools/Fruit Blast/Audio/";
        const string TableStart = "<!-- cue-table:start -->";
        const string TableEnd = "<!-- cue-table:end -->";

        static SoundBankTools()
        {
            EditorApplication.delayCall += RunOnLoad;
        }

        // ── Automatic run ───────────────────────────────────────────────────────

        static void RunOnLoad()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RunOnLoad;
                return;
            }

            var bank = EnsureBank(out bool changed);
            int assigned = AutoAssign(bank);
            if (changed || assigned > 0) SaveBank(bank);
            if (assigned > 0) Debug.Log($"[Audio] Assigned {assigned} clip(s) to the sound bank from {AudioRoot}.");
        }

        // ── Menu ────────────────────────────────────────────────────────────────

        [MenuItem(MenuRoot + "Create or Refresh Sound Bank", false, 0)]
        static void MenuRefresh()
        {
            var bank = EnsureBank(out bool changed);
            if (changed) SaveBank(bank);
            Selection.activeObject = bank;
            EditorGUIUtility.PingObject(bank);
            Debug.Log(changed
                ? $"[Audio] Sound bank updated ({bank.Entries.Count} cues)."
                : $"[Audio] Sound bank is up to date ({bank.Entries.Count} cues).");
        }

        [MenuItem(MenuRoot + "Auto-assign Clips", false, 1)]
        static void MenuAutoAssign()
        {
            var bank = EnsureBank(out bool changed);
            int assigned = AutoAssign(bank);
            if (changed || assigned > 0) SaveBank(bank);
            Debug.Log($"[Audio] Auto-assign added {assigned} clip(s). Only cues with no clips are filled.");
        }

        [MenuItem(MenuRoot + "Write Audio Cue List", false, 2)]
        static void MenuWriteList()
        {
            var bank = EnsureBank(out bool changed);
            if (changed) SaveBank(bank);
            string path = WriteCueList(bank);
            Debug.Log($"[Audio] Wrote {path}");
        }

        // ── Bank creation ───────────────────────────────────────────────────────

        /// <summary>Loads the bank (creating it if needed) and adds an entry for every cue id it lacks.</summary>
        public static SoundBank EnsureBank(out bool changed)
        {
            changed = false;
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            if (bank == null)
            {
                EnsureFolder(BankFolder);
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
                changed = true;
            }
            if (AddMissing(bank) > 0) changed = true;
            return bank;
        }

        static void SaveBank(SoundBank bank)
        {
            if (bank == null) return;
            bank.Invalidate();
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            SoundBank.Reload();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Adds an entry (with category defaults) for each cue id the bank does not have. Returns how many.</summary>
        public static int AddMissing(SoundBank bank)
        {
            var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in bank.Entries)
                if (e != null && !string.IsNullOrEmpty(e.id)) have.Add(e.id.Trim());

            int added = 0;
            foreach (string id in Cue.All)
            {
                if (have.Contains(id)) continue;
                bank.Entries.Add(NewEntry(id));
                added++;
            }

            // Fill in the description of older entries that have none (clips are never touched).
            foreach (var e in bank.Entries)
                if (e != null && string.IsNullOrEmpty(e.note) && !string.IsNullOrEmpty(e.id))
                {
                    string note = Cue.Describe(e.id.Trim());
                    if (!string.IsNullOrEmpty(note)) { e.note = note; added++; }
                }

            if (added > 0) bank.Invalidate();
            return added;
        }

        /// <summary>A fresh entry with settings that suit the cue's category.</summary>
        public static SoundBank.Entry NewEntry(string id)
        {
            var entry = new SoundBank.Entry { id = id, note = Cue.Describe(id) };
            string category = Cue.CategoryOf(id);

            switch (category)
            {
                case "ui":
                    entry.channel = AudioChannelType.UI;
                    entry.minInterval = 0.05f;
                    entry.maxVoices = 2;
                    break;
                case "meta":
                    entry.channel = AudioChannelType.UI;
                    entry.pitch = new Vector2(1f, 1f);
                    entry.minInterval = 0.05f;
                    entry.maxVoices = 3;
                    break;
                case "music":
                    entry.channel = AudioChannelType.Music;
                    entry.loop = true;
                    entry.volume = 0.6f;
                    entry.pitch = new Vector2(1f, 1f);
                    entry.minInterval = 0f;
                    entry.maxVoices = 1;
                    break;
                case "level":
                case "char":
                    entry.pitch = new Vector2(1f, 1f);
                    entry.minInterval = 0.2f;
                    entry.maxVoices = 2;
                    break;
            }

            switch (id)
            {
                case Cue.BoardCascade:
                    entry.pitchStep = 0.06f;
                    break;
                case Cue.LiquidPour:
                    entry.pitchStep = 0.06f;
                    entry.minInterval = 0.1f;
                    break;
                case Cue.MetaStar:
                    entry.pitchStep = 0.12f;
                    break;
                case Cue.BoardLand:
                    entry.minInterval = 0.08f;
                    entry.maxVoices = 2;
                    break;
            }
            return entry;
        }

        // ── Auto-assign ─────────────────────────────────────────────────────────

        sealed class Found
        {
            public AudioClip clip;
            public string name;
            public int number;
        }

        /// <summary>
        /// Gives every entry without clips the audio files under <see cref="AudioRoot"/> whose lower-case name is the
        /// id with dots as underscores, or that followed by <c>_n</c>. Returns the number of clips added.
        /// </summary>
        public static int AutoAssign(SoundBank bank)
        {
            if (bank == null || !AssetDatabase.IsValidFolder(AudioRoot)) return 0;

            var wanted = new Dictionary<string, SoundBank.Entry>(StringComparer.Ordinal);
            foreach (var e in bank.Entries)
            {
                if (e == null || string.IsNullOrEmpty(e.id) || e.HasClip) continue;
                wanted[e.id.Trim().ToLowerInvariant().Replace('.', '_')] = e;
            }
            if (wanted.Count == 0) return 0;

            var found = new Dictionary<SoundBank.Entry, List<Found>>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;

                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (!TryMatch(name, wanted, out var entry, out int number)) continue;

                if (!found.TryGetValue(entry, out var list)) found[entry] = list = new List<Found>();
                list.Add(new Found { clip = clip, name = name, number = number });
            }

            int added = 0;
            foreach (var pair in found)
            {
                var list = pair.Value;
                list.Sort((a, b) =>
                {
                    int c = a.number.CompareTo(b.number);
                    return c != 0 ? c : string.CompareOrdinal(a.name, b.name);
                });

                var entry = pair.Key;
                entry.clips.Clear();
                foreach (var f in list)
                {
                    entry.clips.Add(f.clip);
                    added++;
                }
            }
            return added;
        }

        static bool TryMatch(string name, Dictionary<string, SoundBank.Entry> wanted,
                             out SoundBank.Entry entry, out int number)
        {
            number = 0;
            if (wanted.TryGetValue(name, out entry)) return true;

            int underscore = name.LastIndexOf('_');
            if (underscore > 0 && underscore < name.Length - 1 &&
                int.TryParse(name.Substring(underscore + 1), out number) && number >= 0 &&
                wanted.TryGetValue(name.Substring(0, underscore), out entry))
                return true;

            number = 0;
            entry = null;
            return false;
        }

        // ── Audio cue list ──────────────────────────────────────────────────────

        /// <summary>Path of the generated list (<c>Docs/AUDIO_CUES.md</c> next to the Assets folder).</summary>
        public static string CueListPath =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath), "Docs", "AUDIO_CUES.md");

        /// <summary>
        /// Rewrites the cue table in <c>Docs/AUDIO_CUES.md</c> (between the cue-table markers; the rest of the file is
        /// kept, and a whole file is written when it does not exist yet). Returns the path.
        /// </summary>
        public static string WriteCueList(SoundBank bank)
        {
            string path = CueListPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            string table = BuildTable(bank);
            string text;
            if (File.Exists(path))
            {
                text = File.ReadAllText(path);
                int start = text.IndexOf(TableStart, StringComparison.Ordinal);
                int end = text.IndexOf(TableEnd, StringComparison.Ordinal);
                if (start >= 0 && end > start)
                {
                    text = text.Substring(0, start) + TableStart + "\n" + table + text.Substring(end);
                    File.WriteAllText(path, text, new UTF8Encoding(false));
                    return path;
                }
            }

            text = "# Audio cues\n\n" + TableStart + "\n" + table + TableEnd + "\n";
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return path;
        }

        /// <summary>The markdown table: id, category, description, assigned clips and status.</summary>
        public static string BuildTable(SoundBank bank)
        {
            var sb = new StringBuilder(8192);
            sb.Append("| Cue id | Category | When it plays | Clips assigned | Status |\n");
            sb.Append("| --- | --- | --- | --- | --- |\n");

            foreach (string id in Cue.All)
            {
                var entry = bank != null ? bank.Find(id) : null;
                var names = new List<string>();
                if (entry != null)
                    foreach (var clip in entry.clips)
                        if (clip != null) names.Add(clip.name);

                string status = entry == null ? "no entry" : names.Count == 0 ? "needs clip" : "ready";
                string clips = names.Count == 0 ? "-" : string.Join(", ", names);

                sb.Append("| `").Append(id).Append("` | ")
                  .Append(Cue.CategoryOf(id)).Append(" | ")
                  .Append(Escape(Cue.Describe(id))).Append(" | ")
                  .Append(Escape(clips)).Append(" | ")
                  .Append(status).Append(" |\n");
            }
            return sb.ToString();
        }

        static string Escape(string s) => s.Replace("|", "\\|");
    }

    /// <summary>Assigns new audio files to empty cues as soon as they are imported.</summary>
    sealed class SoundBankImportWatcher : AssetPostprocessor
    {
        static bool pending;

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (pending) return;

            bool audio = false;
            foreach (string path in imported)
            {
                if (path.StartsWith(SoundBankTools.AudioRoot + "/", StringComparison.OrdinalIgnoreCase))
                {
                    audio = true;
                    break;
                }
            }
            if (!audio) return;

            pending = true;
            EditorApplication.delayCall += () =>
            {
                pending = false;
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;

                var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBankTools.BankPath);
                if (bank == null) return;
                if (SoundBankTools.AutoAssign(bank) > 0)
                {
                    bank.Invalidate();
                    EditorUtility.SetDirty(bank);
                    AssetDatabase.SaveAssets();
                    SoundBank.Reload();
                }
            };
        }
    }
}
