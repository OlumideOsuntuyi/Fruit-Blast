using System;
using System.IO;

using UnityEngine;

namespace FruitBlast
{
    /// <summary>
    /// All local persistence. Everything lives under <c>persistentDataPath/local/</c>, written
    /// atomically (temp file then move) and read defensively. Includes a generic key/value
    /// store plus convenience methods for the resumable in-progress game.
    /// </summary>
    public static class SaveSystem
    {
        const string GameFile = "game.save";

        /// <summary>Root folder for all local data: <c>persistentDataPath/local</c>.</summary>
        public static string Root => Path.Combine(Application.persistentDataPath, "local");

        static string PathFor(string name) => Path.Combine(Root, name);

        // ── Generic store ─────────────────────────────────────────────────────────
        /// <summary>Serializes <paramref name="data"/> to <c>local/&lt;name&gt;</c> as JSON.</summary>
        public static void Save(string name, object data)
        {
            try
            {
                Directory.CreateDirectory(Root);
                string json = JsonUtility.ToJson(data);
                string path = PathFor(name);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogError($"SaveSystem.Save('{name}') failed: {e.Message}");
            }
        }

        /// <summary>Loads <c>local/&lt;name&gt;</c>, or null if missing/corrupt.</summary>
        public static T Load<T>(string name) where T : class
        {
            try
            {
                string path = PathFor(name);
                if (!File.Exists(path)) return null;
                return JsonUtility.FromJson<T>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogError($"SaveSystem.Load('{name}') failed: {e.Message}");
                return null;
            }
        }

        /// <summary>True if a local file exists.</summary>
        public static bool Has(string name) => File.Exists(PathFor(name));

        /// <summary>Deletes a local file if present.</summary>
        public static void Delete(string name)
        {
            try
            {
                string path = PathFor(name);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogError($"SaveSystem.Delete('{name}') failed: {e.Message}");
            }
        }

        // ── Resumable game ────────────────────────────────────────────────────────
        /// <summary>Persists the in-progress game snapshot.</summary>
        public static void SaveGame(GameSnapshot snapshot) => Save(GameFile, snapshot);

        /// <summary>Loads the in-progress game snapshot, or null.</summary>
        public static GameSnapshot LoadGame() => Load<GameSnapshot>(GameFile);

        /// <summary>True if a saved in-progress game exists.</summary>
        public static bool HasSavedGame() => Has(GameFile);

        /// <summary>Removes the saved in-progress game (e.g. after it ends or is resumed).</summary>
        public static void ClearGame() => Delete(GameFile);
    }
}