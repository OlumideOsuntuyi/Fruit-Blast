using UnityEngine;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// Player settings the farm UI owns (volumes live in <c>Core.Audio.AudioSystem</c>, which already
    /// saves them). Stored in PlayerPrefs so they survive reinstalls of the save folder.
    /// </summary>
    public static class FarmPrefs
    {
        const string K_Vibration = "Farm_Vibration";
        const string K_ReduceMotion = "Farm_ReduceMotion";
        const string K_OnlineCharacters = "Farm_OnlineCharacters";
        const string K_Companion = "Farm_Companion";
        const string K_LastArea = "Farm_LastArea";
        const string K_SeenAreas = "Farm_SeenAreas";

        /// <summary>Vibrate on big specials.</summary>
        public static bool Vibration
        {
            get => PlayerPrefs.GetInt(K_Vibration, 1) == 1;
            set => PlayerPrefs.SetInt(K_Vibration, value ? 1 : 0);
        }

        /// <summary>Calmer transitions and no idle bobbing.</summary>
        public static bool ReduceMotion
        {
            get => PlayerPrefs.GetInt(K_ReduceMotion, 0) == 1;
            set => PlayerPrefs.SetInt(K_ReduceMotion, value ? 1 : 0);
        }

        /// <summary>Download animated characters from the ArkPlay avatar service (else the bundled pictures).</summary>
        public static bool OnlineCharacters
        {
            get => PlayerPrefs.GetInt(K_OnlineCharacters, 1) == 1;
            set => PlayerPrefs.SetInt(K_OnlineCharacters, value ? 1 : 0);
        }

        /// <summary>Id of the farm friend that travels with the player (empty: the first one).</summary>
        public static string Companion
        {
            get => PlayerPrefs.GetString(K_Companion, "");
            set => PlayerPrefs.SetString(K_Companion, value ?? "");
        }

        /// <summary>The area the map showed last (-1: follow the player's progress).</summary>
        public static int LastArea
        {
            get => PlayerPrefs.GetInt(K_LastArea, -1);
            set => PlayerPrefs.SetInt(K_LastArea, value);
        }

        /// <summary>Highest area whose unlock celebration has been shown.</summary>
        public static int SeenAreas
        {
            get => PlayerPrefs.GetInt(K_SeenAreas, 0);
            set => PlayerPrefs.SetInt(K_SeenAreas, value);
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
