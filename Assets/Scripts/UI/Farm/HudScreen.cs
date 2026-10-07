using FruitBlast.Characters;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// The in-level HUD: moves, the goal (icon, count, mode) and the score with its three star marks,
    /// a pause button, the level number, and the player's farm friend in the corner reacting to the
    /// game (combos, specials, shuffles, the last few moves). Reads the running <see cref="GameData"/>
    /// each frame; writes text only when a value changes.
    /// <para>
    /// Fruit Stand: moves, goal and level are kraft tags hung on a twine line that swing when their
    /// value changes (and on big combos), and the score fills a jam jar with star marks on the glass.
    /// Classic: a cream band with wells and a pill meter.
    /// </para>
    /// </summary>
    [AddComponentMenu("")]
    public sealed class HudScreen : MonoBehaviour
    {
        static FarmTheme T => FarmTheme.Active;
        static readonly float[] StarMarks = { 0.5f, 0.7f, 1f };

        FarmUiRoot root;
        bool built;

        FarmLabel moves, goalCount, score, levelSign;
        TextMeshProUGUI goalMode;
        Image goalSprite;
        RectTransform goalIconRoot, goalCheck, goalBox, movesBox;
        RectTransform goalFallbackIcon;
        FarmMeter scoreMeter;
        FruitBlast.UI.Liquid.LiquidGraphic scoreJar;
        UiSwing movesSwing, goalSwing;
        readonly LostOasis.SDF.SDFStar[] stars = new LostOasis.SDF.SDFStar[3];
        UiPunch movesPunch, goalPunch, scorePunch;
        CharacterView friend;
        RectTransform bubble;
        TextMeshProUGUI bubbleText;
        UiPunch bubblePunch;
        float bubbleUntil;

        GameData data;
        int lastMoves = -1, lastGoal = -1, lastScore = -1, lastStars = -1;
        bool goalDone, warnedLow;

        public void Build(FarmUiRoot owner)
        {
            root = owner;
            var rt = (RectTransform)transform;
            if (T.IsStand) BuildStand(rt);
            else BuildClassic(rt);
            BuildFriend(rt);
            built = true;
            gameObject.SetActive(false);
        }

        /// <summary>Tags on twine and a jam jar.</summary>
        void BuildStand(RectTransform rt)
        {
            FarmUi.Twine(rt, new Vector2(-20f, -36f), new Vector2(830f, -30f), 26f);

            // moves
            var movesTag = FarmUi.HangTag(rt, "Moves", new Vector2(210f, 214f), out movesSwing);
            movesBox = (RectTransform)movesTag.parent;
            FarmUi.Place(movesBox, new Vector2(0f, 1f), new Vector2(145f, -48f), new Vector2(210f, 214f), new Vector2(0.5f, 1f));
            var mEyebrow = FarmUi.Eyebrow(movesTag, "Moves", T.inkDark);
            FarmUi.Place(mEyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(200f, 34f));
            moves = FarmUi.Label(movesTag, "Value", "0", T.hero, T.inkDark, FarmTheme.Alpha(Color.white, 0.5f));
            FarmUi.Stretch(moves.rectTransform, 0f, 82f, 0f, 10f);
            movesPunch = movesTag.gameObject.AddComponent<UiPunch>();
            movesSwing.KickOnChange(moves);

            // goal
            var goalTag = FarmUi.HangTag(rt, "Goal", new Vector2(330f, 236f), out goalSwing, T.labelPaper);
            goalBox = (RectTransform)goalTag.parent;
            FarmUi.Place(goalBox, new Vector2(0f, 1f), new Vector2(438f, -42f), new Vector2(330f, 236f), new Vector2(0.5f, 1f));
            goalMode = FarmUi.Eyebrow(goalTag, "Goal", T.inkDark);
            FarmUi.Place(goalMode.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(320f, 34f));
            goalIconRoot = FarmUi.Rect(goalTag, "Icon");
            FarmUi.Place(goalIconRoot, new Vector2(0.5f, 0f), new Vector2(-72f, 72f), new Vector2(116f, 116f));
            goalSprite = goalIconRoot.gameObject.AddComponent<Image>();
            goalSprite.preserveAspect = true;
            goalSprite.raycastTarget = false;
            goalCount = FarmUi.Label(goalTag, "Count", "0", T.title, T.inkDark, FarmTheme.Alpha(Color.white, 0.5f), true, TextAlignmentOptions.Center);
            FarmUi.Place(goalCount.rectTransform, new Vector2(0.5f, 0f), new Vector2(70f, 72f), new Vector2(170f, 100f));
            var check = FarmUi.Circle(goalTag, "Done", T.leafInk, 70f);
            goalCheck = check.rectTransform;
            FarmUi.Place(goalCheck, new Vector2(1f, 0f), new Vector2(-26f, 30f), new Vector2(70f, 70f));
            FarmUi.Outline(check, T.inkDark, 3f);
            FarmUi.Print(check);
            var tick = FarmIcons.Build(FarmIcon.Check, goalCheck, 44f, Color.white);
            tick.anchoredPosition = Vector2.zero;
            goalPunch = goalTag.gameObject.AddComponent<UiPunch>();
            goalSwing.KickOnChange(goalCount);

            // level number on a small tag
            var levelTag = FarmUi.HangTag(rt, "Level", new Vector2(150f, 118f), out _, T.feltCream);
            FarmUi.Place((RectTransform)levelTag.parent, new Vector2(0f, 1f), new Vector2(706f, -36f), new Vector2(150f, 118f), new Vector2(0.5f, 1f));
            levelSign = FarmUi.Label(levelTag, "Text", "LEVEL 1", T.label, T.inkDark, null);
            FarmUi.Stretch(levelSign.rectTransform, 8f, 44f, 8f, 6f);

            // the score fills a jam jar; star marks sit on the glass at their thresholds
            var brand = FarmBrands.Current;
            scoreJar = FarmUi.Jar(rt, "Score Jar", new Vector2(132f, 196f), brand.juiceSurface, brand.juiceDeep, brand);
            var jarRt = (RectTransform)scoreJar.transform.parent;
            FarmUi.Place(jarRt, new Vector2(1f, 1f), new Vector2(-222f, -34f), new Vector2(132f, 196f), new Vector2(0.5f, 1f));
            jarRt.gameObject.AddComponent<UiHitArea>();
            jarRt.gameObject.AddComponent<UiPokeLiquid>().liquid = scoreJar;
            var glass = (RectTransform)scoreJar.transform;
            for (int i = 0; i < 3; i++)
            {
                stars[i] = FarmUi.Star(glass, "Star " + (i + 1), 44f, false);
                FarmUi.Place(stars[i].rectTransform, new Vector2(1f, Mathf.Min(StarMarks[i], 0.93f)), new Vector2(18f, 0f), new Vector2(44f, 44f));
                stars[i].gameObject.AddComponent<UiPunch>();
                var mark = FarmUi.Round(glass, "Mark", FarmTheme.Alpha(T.inkDark, 0.55f), FarmUi.Pill);
                FarmUi.Place(mark.rectTransform, new Vector2(0.5f, Mathf.Min(StarMarks[i], 0.93f)), Vector2.zero, new Vector2(96f, 3f));
            }
            score = FarmUi.Label(rt, "Score", "0", T.heading * 0.9f, T.inkDark, FarmTheme.Alpha(Color.white, 0.6f));
            FarmUi.Place(score.rectTransform, new Vector2(1f, 1f), new Vector2(-222f, -250f), new Vector2(240f, 60f));
            scorePunch = score.gameObject.AddComponent<UiPunch>();

            var pause = FarmUi.IconButton(rt, "Pause", FarmIcon.Pause, ButtonStyle.Sky, 100f, Color.white);
            FarmUi.Place((RectTransform)pause.transform, new Vector2(1f, 1f), new Vector2(-70f, -84f), new Vector2(100f, 100f));
            pause.onClick.AddListener(() => root.OpenPause());
        }

        void BuildClassic(RectTransform rt)
        {
            var band = FarmUi.Card(rt, "Top Band");
            FarmUi.Band(band.rectTransform, 1f, 250f, 14f, 16f);

            // moves
            movesBox = FarmUi.Well(band.transform, "Moves", T.butter).rectTransform;
            FarmUi.Place(movesBox, new Vector2(0f, 0.5f), new Vector2(125f, 0f), new Vector2(200f, 200f));
            var mEyebrow = FarmUi.Eyebrow(movesBox, "Moves");
            FarmUi.Place(mEyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(200f, 36f));
            moves = FarmUi.Label(movesBox, "Value", "0", T.hero, T.ink, FarmTheme.Alpha(Color.white, 0.8f));
            FarmUi.Stretch(moves.rectTransform, 0f, 40f, 0f, 6f);
            movesPunch = movesBox.gameObject.AddComponent<UiPunch>();

            // goal
            goalBox = FarmUi.Well(band.transform, "Goal").rectTransform;
            FarmUi.Place(goalBox, new Vector2(0f, 0.5f), new Vector2(430f, 0f), new Vector2(370f, 200f));
            goalMode = FarmUi.Eyebrow(goalBox, "Goal");
            FarmUi.Place(goalMode.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(360f, 36f));
            goalIconRoot = FarmUi.Rect(goalBox, "Icon");
            FarmUi.Place(goalIconRoot, new Vector2(0f, 0.5f), new Vector2(95f, -14f), new Vector2(118f, 118f));
            goalSprite = goalIconRoot.gameObject.AddComponent<Image>();
            goalSprite.preserveAspect = true;
            goalSprite.raycastTarget = false;
            goalIconRoot.gameObject.AddComponent<UiFloat>().bob = 4f;
            goalCount = FarmUi.Label(goalBox, "Count", "0/0", T.title, T.ink, FarmTheme.Alpha(Color.white, 0.8f), true, TextAlignmentOptions.Center);
            FarmUi.Place(goalCount.rectTransform, new Vector2(1f, 0.5f), new Vector2(-105f, -14f), new Vector2(200f, 100f));
            var check = FarmUi.Circle(goalBox, "Done", T.meadow, 72f);
            goalCheck = check.rectTransform;
            FarmUi.Place(goalCheck, new Vector2(0f, 0.5f), new Vector2(150f, -60f), new Vector2(72f, 72f));
            FarmUi.Outline(check, T.outline, 5f);
            var tick = FarmIcons.Build(FarmIcon.Check, goalCheck, 46f, Color.white);
            tick.anchoredPosition = Vector2.zero;
            goalPunch = goalBox.gameObject.AddComponent<UiPunch>();

            // score
            var scoreBox = FarmUi.Rect(band.transform, "Score");
            FarmUi.Place(scoreBox, new Vector2(1f, 0.5f), new Vector2(-280f, 0f), new Vector2(300f, 200f));
            var sEyebrow = FarmUi.Eyebrow(scoreBox, "Score");
            FarmUi.Place(sEyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(300f, 36f));
            score = FarmUi.Label(scoreBox, "Value", "0", T.heading, T.ink, FarmTheme.Alpha(Color.white, 0.8f));
            FarmUi.Place(score.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(300f, 70f));
            scorePunch = score.gameObject.AddComponent<UiPunch>();
            scoreMeter = FarmUi.Meter(scoreBox, "Meter", T.sunflower, 34f);
            FarmUi.Place((RectTransform)scoreMeter.transform, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(270f, 34f));
            for (int i = 0; i < 3; i++)
            {
                stars[i] = FarmUi.Star(scoreMeter.transform, "Star " + (i + 1), 54f, false);
                FarmUi.Place(stars[i].rectTransform, new Vector2(StarMarks[i], 0.5f), new Vector2(i == 2 ? -8f : 0f, 2f), new Vector2(54f, 54f));
                stars[i].gameObject.AddComponent<UiPunch>();
            }

            // pause
            var pause = FarmUi.IconButton(band.transform, "Pause", FarmIcon.Pause, ButtonStyle.Sky, 104f, Color.white);
            FarmUi.Place((RectTransform)pause.transform, new Vector2(1f, 0.5f), new Vector2(-72f, 0f), new Vector2(104f, 104f));
            pause.onClick.AddListener(() => root.OpenPause());

            var sign = FarmUi.Plank(rt, "Level Sign");
            FarmUi.Place(sign.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -262f), new Vector2(330f, 86f), new Vector2(0.5f, 1f));
            levelSign = FarmUi.Label(sign.transform, "Text", "LEVEL 1", T.label + 6f, Color.white, FarmTheme.Alpha(T.woodDark, 0.9f));
            FarmUi.Stretch(levelSign.rectTransform, 40f, 4f, 40f, 10f);
        }

        void BuildFriend(RectTransform rt)
        {
            // farm friend in the corner
            friend = CharacterView.Create(rt, "Friend", 240f, CharacterView.Framing.Full, true);
            MapScreen.MakePettable(friend);
            FarmUi.Place(friend.rectTransform, new Vector2(0f, 0f), new Vector2(150f, 30f), new Vector2(240f, 240f), new Vector2(0.5f, 0f));
            bubbleText = FarmUi.Bubble(rt, "Friend Bubble", 420f, 120f, out bubble);
            FarmUi.Place(bubble, new Vector2(0f, 0f), new Vector2(240f, 230f), new Vector2(420f, 120f), new Vector2(0f, 0f));
            bubbleText.font = T.displayFont;
            bubbleText.fontSize = T.body;
            bubblePunch = bubble.gameObject.AddComponent<UiPunch>();
            bubble.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            GameEvents.Cascade += OnCascade;
            GameEvents.SpecialsCombined += OnSpecials;
            GameEvents.BoardResetStarted += OnReset;
            GameEvents.BonusRound += OnBonus;
            CellSlotItem.SpecialFormed += OnSpecialFormed;
        }

        void OnDisable()
        {
            GameEvents.Cascade -= OnCascade;
            GameEvents.SpecialsCombined -= OnSpecials;
            GameEvents.BoardResetStarted -= OnReset;
            GameEvents.BonusRound -= OnBonus;
            CellSlotItem.SpecialFormed -= OnSpecialFormed;
        }

        /// <summary>
        /// Just-in-time tutorial: the first time the player makes each farm special, the friend says
        /// what it does and how it was made (once per install).
        /// </summary>
        void OnSpecialFormed(CellSlotItem item)
        {
            if (data == null || item == null || item.slot == null) return;
            string key, line;
            switch (item.slot.phase)
            {
                case MatchItem.Phase.horizontalStriped:
                case MatchItem.Phase.verticalStriped:
                    key = "Farm_Tip_Stitched"; line = "A stitched fruit! Match it to unzip the whole row."; break;
                case MatchItem.Phase.bomb:
                    key = "Farm_Tip_Jar"; line = "A jam jar - from an L or T shape. Pop it and jam goes everywhere!"; break;
                case MatchItem.Phase.search:
                    key = "Farm_Tip_Bee"; line = "Four in a square made a bee! It flies straight to your goal."; break;
                case MatchItem.Phase.colorbomb:
                    key = "Farm_Tip_Basket"; line = "A harvest basket! Swap it with a fruit to gather every one of that colour."; break;
                default: return;
            }
            if (!T.IsStand || PlayerPrefs.GetInt(key, 0) == 1) return;
            PlayerPrefs.SetInt(key, 1);
            Say(line, CharacterMood.Surprised, 3.4f);
        }

        public void Show(GameData game)
        {
            if (!built) return;
            data = game;
            gameObject.SetActive(true);
            lastMoves = lastGoal = lastScore = lastStars = -1;
            goalDone = warnedLow = false;
            goalCheck.gameObject.SetActive(false);

            var level = game.data;
            levelSign.text = $"LEVEL {level.level + 1}";
            goalMode.text = FarmModes.Name(level.mode).ToUpperInvariant();
            var icon = MatchBoard.ObjectiveIcon(level);
            if (goalFallbackIcon != null) Destroy(goalFallbackIcon.gameObject);
            goalFallbackIcon = null;
            goalSprite.sprite = icon;
            goalSprite.enabled = icon != null;
            if (icon == null)
            {
                goalFallbackIcon = FarmIcons.Build(FarmModes.Icon(level.mode), goalIconRoot, 96f, FarmModes.Tint(level.mode));
                goalFallbackIcon.anchoredPosition = Vector2.zero;
            }
            foreach (var s in stars) FarmUi.SetStarFilled(s, false);
            if (scoreMeter != null) scoreMeter.Set(0f, true);
            if (scoreJar != null)
            {
                var brand = FarmBrands.For(FarmProgress.AreaOf(level.level));
                scoreJar.SetColours(brand.juiceSurface, brand.juiceDeep);
                scoreJar.Snap(0f);
            }

            friend.Show(root != null ? root.Companion : CharacterRoster.All[0]);
            bubble.gameObject.SetActive(false);
            Say(CharacterRoster.TipFor(level.mode), CharacterMood.Talk, 3.5f);
        }

        public void Hide()
        {
            if (!built) return;
            data = null;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (data == null) return;
            if (bubble.gameObject.activeSelf && Time.unscaledTime > bubbleUntil) bubble.gameObject.SetActive(false);

            int m = data.MovesLeft;
            if (m != lastMoves)
            {
                if (lastMoves >= 0 && m < lastMoves && m <= 5) movesPunch.Punch(0.22f);
                lastMoves = m;
                moves.text = Mathf.Max(0, m).ToString();
                moves.color = m <= 5 ? (T.IsStand ? T.warnInk : T.strawberry) : (T.IsStand ? T.inkDark : T.ink);
                if (movesSwing != null && m <= 5 && m >= 0) movesSwing.Kick(160f);
                if (m == 5 && !warnedLow && data.state == GameData.GameState.running)
                {
                    warnedLow = true;
                    Say("Only 5 moves left!", CharacterMood.Surprised, 2.2f);
                }
            }

            int goal = data.ObjectiveGoal();
            int cur = Mathf.Min(data.ObjectiveCurrent(), goal);
            int key = cur * 100000 + goal;
            if (key != lastGoal)
            {
                if (lastGoal >= 0) goalPunch.Punch(0.12f);
                lastGoal = key;
                goalCount.text = data.data.mode == GameMode.Target
                    ? MegaUtils.AbbreviateNumber(Mathf.Max(0, goal - cur))
                    : $"{Mathf.Max(0, goal - cur)}";
            }
            if (!goalDone && data.IsObjectiveComplete())
            {
                goalDone = true;
                goalCheck.gameObject.SetActive(true);
                goalPunch.Punch(0.3f);
                Say("Goal complete!", CharacterMood.Cheer, 2.2f);
            }

            int sc = data.CurrentScore;
            if (sc != lastScore)
            {
                if (lastScore >= 0) scorePunch.Punch(0.08f);
                lastScore = sc;
                score.text = MegaUtils.AddCommasToNumber(sc);
                float target = Mathf.Max(1, data.data.targetScore);
                if (scoreMeter != null) scoreMeter.Set(Mathf.Clamp01(sc / target));
                if (scoreJar != null) scoreJar.Fill = Mathf.Clamp01(sc / target) * 0.93f;
                int earned = LevelInfo.CalculateStars(sc, target);
                if (earned != lastStars)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        bool on = i < earned;
                        FarmUi.SetStarFilled(stars[i], on);
                        if (on && lastStars >= 0 && i >= lastStars) stars[i].GetComponent<UiPunch>().Punch(0.4f);
                    }
                    lastStars = earned;
                }
            }
        }

        // ── Friend reactions ──────────────────────────────────────────────────

        void Say(string line, CharacterMood mood, float seconds)
        {
            if (friend == null) return;
            friend.React(mood);
            bubbleText.text = line;
            bubble.gameObject.SetActive(true);
            bubblePunch.Punch(0.2f);
            bubbleUntil = Time.unscaledTime + seconds;
        }

        void OnCascade(CascadeInfo info)
        {
            if (data == null) return;
            if (info.combo >= 3 || info.popped >= 7)
            {
                Say(CharacterRoster.Cheer(), CharacterMood.Cheer, 1.4f);
                UiSwing.KickAll(90f + info.combo * 20f);
                if (scoreJar != null) scoreJar.Poke(0.8f, Random.value < 0.5f ? -1f : 1f);
            }
            else if (info.combo == 2) friend.React(CharacterMood.Happy);
        }

        void OnSpecials(Vector2Int a, Vector2Int b)
        {
            if (data != null) Say("Whoa, a super combo!", CharacterMood.Love, 1.6f);
        }

        void OnReset()
        {
            if (data != null) Say(CharacterRoster.Shuffle(), CharacterMood.Surprised, 2.4f);
        }

        void OnBonus()
        {
            if (data != null) Say("Bonus time! Leftover moves go boom!", CharacterMood.Cheer, 2.4f);
        }
    }
}
