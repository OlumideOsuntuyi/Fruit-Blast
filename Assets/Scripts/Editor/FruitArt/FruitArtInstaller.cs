using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;

using Object = UnityEngine.Object;

namespace FruitBlast.EditorTools
{
    /// <summary>
    /// Points the six fruit <see cref="MatchItem"/> assets and the open scene's colour bomb at
    /// the FruitPieces atlas. Everything goes through Unity (Undo, SerializedObject,
    /// MarkSceneDirty) — no scene or asset file is written by hand.
    /// The previous sprite references are saved first so they can be restored.
    /// </summary>
    [InitializeOnLoad]
    static class FruitArtInstaller
    {
        const string PiecesPath = "Assets/Content/FruitArt/FruitPieces.png";
        // Outside Assets so it is not imported, inside the repo so it is versioned.
        const string BackupPath = "ProjectSettings/FruitArtBackup.json";
        const string ColorBombSprite = "colorbomb";

        /// <summary>MatchItem.itemID → sprite prefix in the atlas.</summary>
        static readonly Dictionary<int, string> FruitById = new Dictionary<int, string>
        {
            { 1, "blueberry" }, { 2, "cucumber" }, { 3, "orange" },
            { 4, "grapes" }, { 5, "apple" }, { 6, "pineapple" }
        };

        static readonly (MatchItem.Phase phase, string variant)[] Variants =
        {
            (MatchItem.Phase.normal, "normal"),
            (MatchItem.Phase.horizontalStriped, "stripeH"),
            (MatchItem.Phase.verticalStriped, "stripeV"),
            (MatchItem.Phase.bomb, "bomb"),
            (MatchItem.Phase.search, "fish"),
            (MatchItem.Phase.target, "target"),
            (MatchItem.Phase.locked, "locked"),
        };

        static string PromptKey => "FruitBlast.FruitArtPrompt." + Application.dataPath.GetHashCode();

        static FruitArtInstaller()
        {
            EditorApplication.delayCall += FirstRunPrompt;
        }

        static void FirstRunPrompt()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(PromptKey, false)) return;
            var sprites = LoadPieceSprites();
            if (sprites.Count == 0) return;                 // atlas not imported yet
            if (IsApplied(sprites))
            {
                EditorPrefs.SetBool(PromptKey, true);
                return;
            }
            int choice = EditorUtility.DisplayDialogComplex(
                "Fruit Blast art pack",
                "New fruit art is in the project (normal, striped, wrapped bomb, fish, target, locked and colour bomb).\n\n" +
                "Apply it to the six fruit MatchItems and to the colour bomb of the open scene?\n\n" +
                "The current sprite references are saved first; Tools ▸ Fruit Blast ▸ Art ▸ Restore Previous Art puts them back.",
                "Apply", "Later", "Don't ask again");
            if (choice == 0)
            {
                Apply();
                EditorPrefs.SetBool(PromptKey, true);
            }
            else if (choice == 2)
            {
                EditorPrefs.SetBool(PromptKey, true);
            }
        }

        // ─────────────────────────────────────────────────────────── apply

        [MenuItem("Tools/Fruit Blast/Art/Apply Fruit Art", priority = 0)]
        public static void Apply()
        {
            var sprites = LoadPieceSprites();
            if (sprites.Count == 0)
            {
                EditorUtility.DisplayDialog("Fruit Blast art", $"No sprites found in {PiecesPath}.", "OK");
                return;
            }

            var backup = Backup.Load();
            int pieces = 0, items = 0;

            foreach (var item in ResolveGameItems())
            {
                string path = AssetDatabase.GetAssetPath(item);
                if (!FruitById.TryGetValue(item.itemID, out var fruit)) continue;

                Undo.RecordObject(item, "Apply Fruit Art");
                var normal = item.phases.Find(p => p.phase == MatchItem.Phase.normal);
                foreach (var (phase, variant) in Variants)
                {
                    if (!sprites.TryGetValue($"{fruit}_{variant}", out var sprite)) continue;
                    var details = item.phases.Find(p => p.phase == phase);
                    if (details == null)
                    {
                        details = new MatchItem.PhaseDetails
                        {
                            phase = phase,
                            reward = normal != null ? normal.reward : 30,
                            sizeMultiplier = 0.8f,
                            trailGradient = normal != null ? normal.trailGradient : new Gradient(),
                        };
                        item.phases.Add(details);
                    }
                    backup.RememberItem(path, phase, details.icon);
                    details.icon = sprite;
                    pieces++;
                }
                EditorUtility.SetDirty(item);
                items++;
            }

            int boards = 0;
            if (sprites.TryGetValue(ColorBombSprite, out var bombSprite))
            {
                foreach (var board in Object.FindObjectsByType<MatchBoard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var so = new SerializedObject(board);
                    var prop = so.FindProperty("colorBombPhase.icon");
                    if (prop == null) continue;
                    backup.RememberScene(board.gameObject.scene.path, prop.objectReferenceValue as Sprite);
                    prop.objectReferenceValue = bombSprite;
                    so.ApplyModifiedProperties();
                    EditorSceneManager.MarkSceneDirty(board.gameObject.scene);
                    boards++;
                }
            }

            backup.Save();
            AssetDatabase.SaveAssets();

            string msg = $"Fruit art applied: {pieces} phase sprites on {items} MatchItems";
            msg += boards > 0 ? $", colour bomb set on {boards} MatchBoard(s). Save the scene to keep it." : ".";
            Debug.Log("[FruitArt] " + msg);
            if (boards == 0)
                EditorUtility.DisplayDialog("Fruit Blast art",
                    msg + "\n\nNo MatchBoard is in the open scenes, so the colour bomb was not set. " +
                    "Open Main.unity and run Tools ▸ Fruit Blast ▸ Art ▸ Apply Fruit Art again.", "OK");
        }

        // ─────────────────────────────────────────────────────────── restore

        [MenuItem("Tools/Fruit Blast/Art/Restore Previous Art", priority = 1)]
        public static void Restore()
        {
            var backup = Backup.Load();
            if (backup.items.Count == 0 && backup.scenes.Count == 0)
            {
                EditorUtility.DisplayDialog("Fruit Blast art", "There is no saved previous art to restore.", "OK");
                return;
            }

            int restored = 0;
            foreach (var e in backup.items)
            {
                var item = AssetDatabase.LoadAssetAtPath<MatchItem>(e.asset);
                if (item == null) continue;
                var details = item.phases.Find(p => (int)p.phase == e.phase);
                if (details == null) continue;
                Undo.RecordObject(item, "Restore Previous Art");
                details.icon = e.sprite.Resolve();
                EditorUtility.SetDirty(item);
                restored++;
            }

            int boards = 0;
            foreach (var board in Object.FindObjectsByType<MatchBoard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var entry = backup.scenes.Find(s => s.scene == board.gameObject.scene.path);
                if (entry == null) continue;
                var so = new SerializedObject(board);
                var prop = so.FindProperty("colorBombPhase.icon");
                if (prop == null) continue;
                prop.objectReferenceValue = entry.sprite.Resolve();
                so.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(board.gameObject.scene);
                boards++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[FruitArt] Restored {restored} phase sprites and {boards} colour bomb(s).");
        }

        [MenuItem("Tools/Fruit Blast/Art/Select Fruit Pieces Atlas", priority = 20)]
        static void SelectAtlas()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PiecesPath);
            if (tex == null) return;
            Selection.activeObject = tex;
            EditorGUIUtility.PingObject(tex);
        }

        // ─────────────────────────────────────────────────────────── helpers

        static Dictionary<string, Sprite> LoadPieceSprites()
        {
            var map = new Dictionary<string, Sprite>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(PiecesPath))
                if (o is Sprite s) map[s.name] = s;
            return map;
        }

        static bool IsApplied(Dictionary<string, Sprite> sprites)
        {
            foreach (var item in ResolveGameItems())
            {
                if (!FruitById.TryGetValue(item.itemID, out var fruit)) continue;
                var normal = item.phases.Find(p => p.phase == MatchItem.Phase.normal);
                return normal != null && sprites.TryGetValue(fruit + "_normal", out var s) && normal.icon == s;
            }
            return false;
        }

        /// <summary>
        /// The MatchItems the game actually plays with: <c>Gameplay._allMatchItems</c> from the
        /// open scenes, or — when the game scene is not open — read (never written) from
        /// <c>Main.unity</c>. Falls back to every fruit MatchItem only if neither is available.
        /// </summary>
        static List<MatchItem> ResolveGameItems()
        {
            var result = new List<MatchItem>();
            foreach (var gp in Object.FindObjectsByType<Gameplay>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var list = new SerializedObject(gp).FindProperty("_allMatchItems");
                for (int i = 0; list != null && i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue is MatchItem mi && !result.Contains(mi))
                        result.Add(mi);
            }
            if (result.Count > 0) return result;

            const string gameScene = "Assets/Main.unity";
            if (File.Exists(gameScene))
            {
                bool inList = false;
                foreach (var line in File.ReadLines(gameScene))
                {
                    if (!inList)
                    {
                        inList = line.TrimStart().StartsWith("_allMatchItems:");
                        continue;
                    }
                    var m = System.Text.RegularExpressions.Regex.Match(line, @"^\s*- \{fileID: \d+, guid: ([0-9a-f]{32})");
                    if (!m.Success) break;
                    var mi = AssetDatabase.LoadAssetAtPath<MatchItem>(AssetDatabase.GUIDToAssetPath(m.Groups[1].Value));
                    if (mi != null && !result.Contains(mi)) result.Add(mi);
                }
                if (result.Count > 0) return result;
            }

            foreach (var guid in AssetDatabase.FindAssets("t:MatchItem"))
            {
                var mi = AssetDatabase.LoadAssetAtPath<MatchItem>(AssetDatabase.GUIDToAssetPath(guid));
                if (mi != null) result.Add(mi);
            }
            return result;
        }

        // ─────────────────────────────────────────────────────────── backup file

        [Serializable]
        class SpriteRef
        {
            public string guid;
            public long localId;

            public static SpriteRef From(Sprite s)
            {
                if (s == null) return new SpriteRef();
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(s, out string g, out long id);
                return new SpriteRef { guid = g, localId = id };
            }

            public Sprite Resolve()
            {
                if (string.IsNullOrEmpty(guid)) return null;
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) return null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (o is Sprite s && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(s, out _, out long id) && id == localId)
                        return s;
                }
                return null;
            }

            public bool IsFruitArt => AssetDatabase.GUIDToAssetPath(guid) == PiecesPath;
        }

        [Serializable]
        class ItemEntry
        {
            public string asset;
            public int phase;
            public SpriteRef sprite;
        }

        [Serializable]
        class SceneEntry
        {
            public string scene;
            public SpriteRef sprite;
        }

        [Serializable]
        class Backup
        {
            public List<ItemEntry> items = new List<ItemEntry>();
            public List<SceneEntry> scenes = new List<SceneEntry>();

            static string FullPath => Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", BackupPath);

            public static Backup Load()
            {
                try
                {
                    if (File.Exists(FullPath))
                        return JsonUtility.FromJson<Backup>(File.ReadAllText(FullPath)) ?? new Backup();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[FruitArt] Could not read the art backup: " + e.Message);
                }
                return new Backup();
            }

            public void Save()
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FullPath) ?? ".");
                File.WriteAllText(FullPath, JsonUtility.ToJson(this, true));
            }

            // Only the first, pre-fruit-art reference is kept, so applying twice never loses the original.
            public void RememberItem(string asset, MatchItem.Phase phase, Sprite current)
            {
                var r = SpriteRef.From(current);
                if (r.IsFruitArt || items.Any(e => e.asset == asset && e.phase == (int)phase)) return;
                items.Add(new ItemEntry { asset = asset, phase = (int)phase, sprite = r });
            }

            public void RememberScene(string scene, Sprite current)
            {
                var r = SpriteRef.From(current);
                if (r.IsFruitArt || scenes.Any(e => e.scene == scene)) return;
                scenes.Add(new SceneEntry { scene = scene, sprite = r });
            }
        }
    }
}
