namespace FruitBlast.Audio
{
    /// <summary>
    /// Every sound the game can ask for, by id. Gameplay and UI code only ever name a cue
    /// (<c>Sfx.Play(Cue.BoardSwap)</c>); which clip, volume and pitch that maps to lives in the
    /// <see cref="SoundBank"/> asset, so sounds can be swapped without touching code.
    /// <para>Ids are <c>category.name</c>; the matching file name is the id with dots as underscores.</para>
    /// </summary>
    public static class Cue
    {
        // ── UI ──────────────────────────────────────────────────────────────────
        public const string UiTap = "ui.tap";
        public const string UiBack = "ui.back";
        public const string UiOpen = "ui.open";
        public const string UiClose = "ui.close";
        public const string UiToggle = "ui.toggle";
        public const string UiLocked = "ui.locked";
        public const string UiTab = "ui.tab";
        // Fruit Stand interface: paper, stamps, tags, pegs, stickers, jars and ribbons
        public const string UiPaperIn = "ui.paper_in";
        public const string UiPaperOut = "ui.paper_out";
        public const string UiStamp = "ui.stamp";
        public const string UiTagSwing = "ui.tag_swing";
        public const string UiPeg = "ui.peg";
        public const string UiStickerPeel = "ui.sticker_peel";
        public const string UiJarFill = "ui.jar_fill";
        public const string UiRosette = "ui.rosette";

        // ── Meta (map, rewards, economy) ────────────────────────────────────────
        public const string MetaCoin = "meta.coin";
        /// <summary>Played with step 1..3 (the star being awarded) to pick the variant / raise the pitch.</summary>
        public const string MetaStar = "meta.star";
        public const string MetaLevelUnlock = "meta.level_unlock";
        public const string MetaAreaUnlock = "meta.area_unlock";
        public const string MetaHeartLost = "meta.heart_lost";
        public const string MetaReward = "meta.reward";
        public const string MetaMapTravel = "meta.map_travel";

        // ── Board ───────────────────────────────────────────────────────────────
        public const string BoardSwap = "board.swap";
        public const string BoardSwapFail = "board.swap_fail";
        public const string BoardLand = "board.land";
        public const string BoardMatch = "board.match";
        /// <summary>Played with step = combo - 1 so each chain reaction is a little higher.</summary>
        public const string BoardCascade = "board.cascade";
        public const string BoardLineCreated = "board.special_line_created";
        public const string BoardBombCreated = "board.special_bomb_created";
        public const string BoardRainbowCreated = "board.special_rainbow_created";
        public const string BoardLineBlast = "board.line_blast";
        public const string BoardBomb = "board.bomb";
        public const string BoardRainbow = "board.rainbow";
        public const string BoardComboSpecial = "board.combo_special";
        public const string BoardBlockerBreak = "board.blocker_break";
        public const string BoardIceCrack = "board.ice_crack";
        public const string BoardStainClean = "board.stain_clean";
        public const string BoardTargetCollect = "board.target_collect";
        public const string BoardNoMoves = "board.no_moves";
        public const string BoardShuffle = "board.shuffle";
        public const string BoardReset = "board.reset";
        // the farm specials
        public const string BoardSeamUnzip = "board.seam_unzip";
        public const string BoardJarPop = "board.jar_pop";
        public const string BoardBee = "board.bee";
        public const string BoardBasket = "board.basket";

        // ── Level flow ──────────────────────────────────────────────────────────
        public const string LevelStart = "level.start";
        public const string LevelGoalDone = "level.goal_done";
        public const string LevelMovesLow = "level.moves_low";
        public const string LevelBonusRound = "level.bonus_round";
        public const string LevelWin = "level.win";
        public const string LevelLose = "level.lose";
        public const string LevelLastChance = "level.last_chance";

        // ── Liquid mode ─────────────────────────────────────────────────────────
        public const string LiquidPour = "liquid.pour";
        public const string LiquidSplash = "liquid.splash";
        public const string LiquidFillDone = "liquid.fill_done";
        public const string LiquidDrain = "liquid.drain";
        /// <summary>The juice-pour screen transition.</summary>
        public const string FxPour = "fx.pour";
        /// <summary>A jar or jam-drop button sloshes.</summary>
        public const string FxSlosh = "fx.slosh";

        // ── Characters ──────────────────────────────────────────────────────────
        public const string CharCheer = "char.cheer";
        public const string CharSad = "char.sad";
        public const string CharPopIn = "char.pop_in";
        public const string CharSpeech = "char.speech";

        // ── Music ───────────────────────────────────────────────────────────────
        public const string MusicMenu = "music.menu";
        public const string MusicLevel = "music.level";
        public const string MusicBonus = "music.bonus";

        /// <summary>Every cue id, in display order.</summary>
        public static readonly string[] All =
        {
            UiTap, UiBack, UiOpen, UiClose, UiToggle, UiLocked, UiTab,
            UiPaperIn, UiPaperOut, UiStamp, UiTagSwing, UiPeg, UiStickerPeel, UiJarFill, UiRosette,
            MetaCoin, MetaStar, MetaLevelUnlock, MetaAreaUnlock, MetaHeartLost, MetaReward, MetaMapTravel,
            BoardSwap, BoardSwapFail, BoardLand, BoardMatch, BoardCascade,
            BoardLineCreated, BoardBombCreated, BoardRainbowCreated,
            BoardLineBlast, BoardBomb, BoardRainbow, BoardComboSpecial,
            BoardBlockerBreak, BoardIceCrack, BoardStainClean, BoardTargetCollect,
            BoardNoMoves, BoardShuffle, BoardReset,
            BoardSeamUnzip, BoardJarPop, BoardBee, BoardBasket,
            LevelStart, LevelGoalDone, LevelMovesLow, LevelBonusRound, LevelWin, LevelLose, LevelLastChance,
            LiquidPour, LiquidSplash, LiquidFillDone, LiquidDrain, FxPour, FxSlosh,
            CharCheer, CharSad, CharPopIn, CharSpeech,
            MusicMenu, MusicLevel, MusicBonus
        };

        /// <summary>The part of an id before the first dot ("board" for "board.swap"), or the whole id.</summary>
        public static string CategoryOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            int dot = id.IndexOf('.');
            return dot < 0 ? id : id.Substring(0, dot);
        }

        /// <summary>A one-line description of when the cue plays. Unknown ids return an empty string.</summary>
        public static string Describe(string id)
        {
            switch (id)
            {
                case UiTap: return "Generic button press.";
                case UiBack: return "Back or cancel button.";
                case UiOpen: return "A panel, popup or menu opens.";
                case UiClose: return "A panel, popup or menu closes.";
                case UiToggle: return "A switch or checkbox is flipped.";
                case UiLocked: return "Tapping something locked or unavailable.";
                case UiTab: return "Switching tabs or pages.";
                case UiPaperIn: return "A paper sheet or label slaps down (popups arriving).";
                case UiPaperOut: return "A sheet is lifted away (popups leaving).";
                case UiStamp: return "An ink stamp thunks down (grades, rewards, HARD).";
                case UiTagSwing: return "A hanging tag is flicked and swings on its twine.";
                case UiPeg: return "A clothes peg clips a card in place.";
                case UiStickerPeel: return "A sticker is peeled off or stuck down.";
                case UiJarFill: return "Jam or juice pours into a jar (score jar, area jars).";
                case UiRosette: return "A fair rosette is pinned on (step 1 to 3: white, red, blue).";

                case MetaCoin: return "Coins are earned or counted up.";
                case MetaStar: return "A result star lands (step 1 to 3 picks the variant and raises the pitch).";
                case MetaLevelUnlock: return "A new level becomes available on the map.";
                case MetaAreaUnlock: return "A new world or area unlocks.";
                case MetaHeartLost: return "A heart (life) is spent or lost.";
                case MetaReward: return "A reward is claimed or a chest opens.";
                case MetaMapTravel: return "The map marker hops to the next level.";

                case BoardSwap: return "A swap between two fruits is accepted.";
                case BoardSwapFail: return "A swap is rejected (no match) and the fruits bounce back.";
                case BoardLand: return "Fruit settles after falling.";
                case BoardMatch: return "A normal match pops (first pass of a move).";
                case BoardCascade: return "A chain reaction pops (step is combo minus one; pitch climbs).";
                case BoardLineCreated: return "A striped (line) special fruit is formed.";
                case BoardBombCreated: return "A bomb special fruit is formed.";
                case BoardRainbowCreated: return "A colour-bomb or search (fish) special is formed.";
                case BoardLineBlast: return "A striped fruit sweeps its row or column.";
                case BoardBomb: return "A bomb explodes.";
                case BoardRainbow: return "A colour bomb fires, or a search fish launches.";
                case BoardComboSpecial: return "Two specials are swapped into each other.";
                case BoardSeamUnzip: return "A stitched fruit fires: its seam unzips along the row or column.";
                case BoardJarPop: return "A jam jar special fires: the lid pops and jam splashes.";
                case BoardBee: return "A bee special takes off toward the goal.";
                case BoardBasket: return "A harvest basket gathers every fruit of one colour.";
                case BoardBlockerBreak: return "A crate, lock or chain is broken.";
                case BoardIceCrack: return "Ice around a fruit cracks.";
                case BoardStainClean: return "A juice stain loses a layer.";
                case BoardTargetCollect: return "A target fruit is collected.";
                case BoardNoMoves: return "The board has no possible move (banner appears).";
                case BoardShuffle: return "The pieces are shuffled or refilled after no moves.";
                case BoardReset: return "The shuffle finishes and the pieces settle.";

                case LevelStart: return "A level begins.";
                case LevelGoalDone: return "The level goal is reached.";
                case LevelMovesLow: return "Only a few moves are left (5).";
                case LevelBonusRound: return "The bonus round starts and the leftover moves turn into specials.";
                case LevelWin: return "The level is won (result panel).";
                case LevelLose: return "The level is lost (result panel).";
                case LevelLastChance: return "The very last move.";

                case LiquidPour: return "Liquid fills another cell (step is the fill count; throttled).";
                case LiquidSplash: return "Liquid starts spreading after a move.";
                case LiquidFillDone: return "The liquid goal is reached.";
                case FxPour: return "The juice-pour transition between the map and the board.";
                case FxSlosh: return "A jar or the jam in a button sloshes.";
                case LiquidDrain: return "The liquid drains away.";

                case CharCheer: return "The mascot cheers.";
                case CharSad: return "The mascot is sad.";
                case CharPopIn: return "The mascot pops into view.";
                case CharSpeech: return "A speech bubble appears or a short voice bit plays.";

                case MusicMenu: return "Looping background music for the menu and map.";
                case MusicLevel: return "Looping background music while playing a level.";
                case MusicBonus: return "Looping music during the bonus round.";
            }
            return string.Empty;
        }
    }
}
