using UnityEngine;

namespace FruitBlast.UI.Farm
{
    /// <summary>How each game mode is presented: badge name, colour, icon and a one-line goal.</summary>
    public static class FarmModes
    {
        public static string Name(GameMode mode) => mode switch
        {
            GameMode.Target => "Score",
            GameMode.Pieces => "Collect",
            GameMode.Freedom => "Free",
            GameMode.Liquid => "Juice",
            GameMode.Thaw => "Thaw",
            GameMode.Unchain => "Unchain",
            GameMode.Clean => "Clean",
            GameMode.Demolish => "Demolish",
            _ => "Match"
        };

        public static Color Tint(GameMode mode)
        {
            var t = FarmTheme.Active;
            return mode switch
            {
                GameMode.Target => t.sunflowerDark,
                GameMode.Pieces => t.orange,
                GameMode.Freedom => t.berry,
                GameMode.Liquid => t.juice,
                GameMode.Thaw => t.skyDeep,
                GameMode.Unchain => t.wood,
                GameMode.Clean => t.mint,
                GameMode.Demolish => t.woodDark,
                _ => t.meadow
            };
        }

        public static FarmIcon Icon(GameMode mode) => mode switch
        {
            GameMode.Target => FarmIcon.Star,
            GameMode.Pieces => FarmIcon.Basket,
            GameMode.Freedom => FarmIcon.Lock,
            GameMode.Liquid => FarmIcon.Drop,
            GameMode.Thaw => FarmIcon.Snow,
            GameMode.Unchain => FarmIcon.Chain,
            GameMode.Clean => FarmIcon.Sparkle,
            GameMode.Demolish => FarmIcon.Crate,
            _ => FarmIcon.Star
        };

        /// <summary>A friendly sentence for the level start popup.</summary>
        public static string Goal(LevelInfo level)
        {
            if (level == null) return "";
            int n = level.ObjectiveGoal();
            return level.mode switch
            {
                GameMode.Target => $"Score {level.targetScore:N0} points",
                GameMode.Pieces => $"Collect {n} golden fruit",
                GameMode.Freedom => $"Free {n} locked specials",
                GameMode.Liquid => $"Fill {n} cells with juice",
                GameMode.Thaw => $"Break {n} blocks of ice",
                GameMode.Unchain => $"Snap {n} chains",
                GameMode.Clean => $"Wash {n} juice stains",
                GameMode.Demolish => $"Clear {n} crates and jam",
                _ => level.GoalText()
            };
        }
    }
}
