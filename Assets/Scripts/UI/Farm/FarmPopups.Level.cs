using System.Collections;

using Core.Audio;

using FruitBlast.Audio;
using FruitBlast.Characters;

using LostOasis.SDF;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>Volume and mute helpers over <see cref="AudioSystem"/> (which saves volumes itself).</summary>
    public static class FarmAudio
    {
        public static float Volume(AudioChannelType type)
        {
            var ch = AudioSystem.GetChannel(type);
            return ch != null ? ch.RawVolume : PlayerPrefs.GetFloat("Audio_Volume_" + type, 1f);
        }

        public static void SetVolume(AudioChannelType type, float v)
        {
            if (AudioSystem.GetChannel(type) != null) AudioSystem.SetChannelVolume(type, v);
            else PlayerPrefs.SetFloat("Audio_Volume_" + type, v);
        }

        public static bool Muted(AudioChannelType type)
        {
            var ch = AudioSystem.GetChannel(type);
            return ch != null && ch.IsMuted;
        }

        public static void SetMuted(AudioChannelType type, bool muted)
        {
            if (AudioSystem.GetChannel(type) != null) AudioSystem.SetChannelMute(type, muted);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Before a level: the level number on a ribbon, the area, the best stars so far, the goal (mode
    /// badge, objective picture, a plain sentence and the move budget), a tip from the area's farm
    /// friend, and one big Play button that costs a life. With no lives left the button is locked and
    /// opens the Farm Stand instead.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class LevelStartPopup : FarmPopup
    {
        // the Stand card is taller: its goal lines hang from the top and the friend's note sits on
        // the bottom, and at 1300 the two overlapped
        protected override Vector2 CardSize => new Vector2(920f, FarmTheme.Active.IsStand ? 1440f : 1300f);

        int level;
        FarmLabel ribbon;
        TextMeshProUGUI eyebrow, goalText, movesText, tipText, livesText, tagText;
        RectTransform tag;
        SDFRectangle tagShape;
        readonly SDFStar[] stars = new SDFStar[3];
        SDFRectangle modeChip;
        TextMeshProUGUI modeName;
        RectTransform modeIconHolder, objectiveHolder;
        Image objective;
        CharacterView friend;
        FarmButton play;

        // Fruit Stand: the popup is the level's crate label
        SDFRectangle label;
        TextMeshProUGUI brandName;
        FarmLabel stamp;

        public void Show(int levelIndex)
        {
            level = levelIndex;
            Open();
        }

        protected override void BuildContent(RectTransform card)
        {
            if (T.IsStand)
            {
                BuildStand(card);
                return;
            }
            ribbon = BuildFrame(card, "Level 1", T.strawberry);

            eyebrow = Reveal(FarmUi.Eyebrow(card, "Area"), 5);
            FarmUi.Place(eyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(800f, 40f));

            tagShape = FarmUi.Round(card, "Tag", Color.white, FarmUi.Pill);
            tag = Reveal(tagShape.rectTransform, 6);
            FarmUi.Place(tag, new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(240f, 54f));
            FarmUi.Outline(tagShape, T.outline, 4f);
            tagText = FarmUi.Text(tag, "Text", "HARD", T.label, Color.white);
            FarmUi.Stretch(tagText.rectTransform);

            for (int i = 0; i < 3; i++)
            {
                stars[i] = FarmUi.Star(card, "Star " + (i + 1), i == 1 ? 110f : 90f, false);
                FarmUi.Place(stars[i].rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 118f, i == 1 ? -262f : -250f), stars[i].rectTransform.sizeDelta);
                Reveal(stars[i], 7 + i);
            }

            var well = FarmUi.Well(card, "Goal");
            Reveal(well, 10);
            FarmUi.Place(well.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(800f, 330f), new Vector2(0.5f, 1f));
            modeChip = FarmUi.Round(well.transform, "Mode", Color.white, FarmUi.Pill);
            FarmUi.Place(modeChip.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(300f, 64f));
            FarmUi.Outline(modeChip, T.outline, 5f);
            FarmUi.Gloss(modeChip, 0.35f, 0.4f, 0.16f);
            modeIconHolder = FarmUi.Rect(modeChip.transform, "Icon");
            FarmUi.Place(modeIconHolder, new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(48f, 48f));
            modeName = FarmUi.Text(modeChip.transform, "Name", "COLLECT", T.label + 2f, Color.white);
            FarmUi.Stretch(modeName.rectTransform, 70f, 0f, 20f, 0f);
            modeName.characterSpacing = T.buttonTracking;

            objectiveHolder = FarmUi.Rect(well.transform, "Objective");
            FarmUi.Place(objectiveHolder, new Vector2(0f, 0.5f), new Vector2(150f, -20f), new Vector2(170f, 170f));
            objective = objectiveHolder.gameObject.AddComponent<Image>();
            objective.preserveAspect = true;
            objective.raycastTarget = false;
            objectiveHolder.gameObject.AddComponent<UiFloat>().bob = 6f;
            goalText = FarmUi.Text(well.transform, "Goal Text", "", T.heading, T.ink, true, TextAlignmentOptions.Left);
            FarmUi.Stretch(goalText.rectTransform, 270f, 80f, 30f, 90f);
            movesText = FarmUi.Text(well.transform, "Moves", "", T.body, T.inkSoft, false, TextAlignmentOptions.Left);
            FarmUi.Place(movesText.rectTransform, new Vector2(0f, 0f), new Vector2(270f, 30f), new Vector2(500f, 60f), new Vector2(0f, 0f));

            friend = CharacterView.Create(card, "Friend", 200f, CharacterView.Framing.Portrait, false);
            FarmUi.Place(friend.rectTransform, new Vector2(0f, 1f), new Vector2(160f, -810f), new Vector2(190f, 190f));
            var ring = FarmUi.Circle(friend.transform, "Ring", FarmTheme.Alpha(Color.white, 0f), 196f);
            FarmUi.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(196f, 196f));
            FarmUi.Outline(ring, T.outline, 7f);
            Reveal(friend, 12);
            tipText = FarmUi.Bubble(card, "Tip", 560f, 200f, out var bubble);
            FarmUi.Place(bubble, new Vector2(0f, 1f), new Vector2(285f, -810f), new Vector2(560f, 200f), new Vector2(0f, 0.5f));
            tipText.fontSize = T.body - 2f;
            Reveal(bubble, 13);

            livesText = Reveal(FarmUi.Text(card, "Lives", "", T.label, T.inkSoft, false), 20);
            FarmUi.Place(livesText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(800f, 50f));

            play = FarmUi.Button(card, "Play", "Play", ButtonStyle.Primary, 560f, 150f);
            FarmUi.Place((RectTransform)play.transform, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(560f, 150f));
            play.idleBreath = 0.03f;
            play.cue = Cue.LevelStart;
            var heart = FarmIcons.Build(FarmIcon.Heart, play.face, 70f, Color.white);
            FarmUi.Place(heart, new Vector2(1f, 0.5f), new Vector2(-70f, 6f), heart.sizeDelta);
            play.onClick.AddListener(() => Root.PlayLevel(level));
            play.onLocked.AddListener(() => Root.Shop.Open());
            Reveal(play, 21);
        }

        /// <summary>
        /// A crate label for the level: the area's brand ground and border, a sunburst behind the goal
        /// fruit, the level number in big cream letters, a HARD or FINALE stamp, the friend's tip on a
        /// taped note, and the jam-drop Play.
        /// </summary>
        void BuildStand(RectTransform card)
        {
            label = FarmUi.Round(card, "Label", T.crateBlue, 18f);
            FarmUi.Stretch(label.rectTransform);
            FarmUi.Outline(label, T.sunInk, 7f);
            FarmUi.Print(label);
            FarmUi.Rule(label, T.citrus, 20f, 3f);
            FarmUi.Wobble(label, 1.6f, true);
            FarmUi.Shadow(label, FarmTheme.Alpha(T.inkDark, 0.4f), new Vector2(6f, -12f), 6f);

            var burst = FarmUi.Circle(card, "Burst", FarmTheme.Light(T.crateBlue, 0.12f), 760f);
            FarmUi.Place(burst.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(760f, 760f));
            var p = burst.Pattern;
            p.type = SDFPatternType.Rays;
            p.colorA = new Color(1f, 1f, 1f, 0f);
            p.colorB = FarmTheme.Alpha(T.citrus, 0.4f);
            p.scale = new Vector2(20f, 20f);
            p.strength = 1f;
            p.softness = 0.04f;
            p.contrast = 1f;
            burst.Pattern = p;
            var g = burst.Gradient;
            g.mode = SDFGradientMode.Radial;
            g.colorA = Color.white;
            g.colorB = new Color(1f, 1f, 1f, 0f);
            g.scale = 1f;
            g.power = 1.4f;
            burst.Gradient = g;
            Reveal(burst, 9);

            eyebrow = Reveal(FarmUi.Eyebrow(card, "Brand", FarmTheme.Alpha(T.labelPaper, 0.8f)), 3);
            FarmUi.Place(eyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(760f, 40f));
            brandName = Reveal(FarmUi.Text(card, "Brand Name", "", T.title * 0.8f, T.citrus), 4);
            FarmUi.Place(brandName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(760f, 70f));
            ribbon = FarmUi.Label(card, "Level", "LEVEL 1", T.hero * 1.05f, T.labelPaper, FarmTheme.Alpha(T.tomato, 0.95f), true, TextAlignmentOptions.Center, 6f);
            if (ribbon.shadow != null) ribbon.shadow.rectTransform.anchoredPosition = new Vector2(5f, -6f);
            FarmUi.Place(ribbon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -225f), new Vector2(800f, 120f));
            Reveal(ribbon, 5);

            stamp = FarmUi.Stamp(card, "Tag", "Hard", T.berry, T.heading * 0.9f, new Vector2(260f, 84f));
            tag = (RectTransform)stamp.transform.parent;
            FarmUi.Place(tag, new Vector2(1f, 1f), new Vector2(-170f, -330f), new Vector2(260f, 84f));

            for (int i = 0; i < 3; i++)
            {
                stars[i] = FarmUi.Star(card, "Star " + (i + 1), i == 1 ? 76f : 64f, false);
                FarmUi.Place(stars[i].rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 80f, i == 1 ? -325f : -318f), stars[i].rectTransform.sizeDelta);
                Reveal(stars[i], 7 + i);
            }

            objectiveHolder = FarmUi.Rect(card, "Objective");
            FarmUi.Place(objectiveHolder, new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(250f, 250f));
            objective = objectiveHolder.gameObject.AddComponent<Image>();
            objective.preserveAspect = true;
            objective.raycastTarget = false;
            objectiveHolder.gameObject.AddComponent<UiFloat>().bob = 6f;
            Reveal(objectiveHolder, 10);

            modeChip = FarmUi.Round(card, "Mode", T.feltCream, FarmUi.Pill);
            FarmUi.Place(modeChip.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -735f), new Vector2(300f, 66f));
            FarmUi.Grain(modeChip, T.feltTexture, T.feltGrain);
            FarmUi.Stitch(modeChip, FarmTheme.Alpha(T.tomato, 0.7f), 2.5f, 7f, 9f, 6f);
            modeIconHolder = FarmUi.Rect(modeChip.transform, "Icon");
            FarmUi.Place(modeIconHolder, new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(46f, 46f));
            modeName = FarmUi.Text(modeChip.transform, "Name", "COLLECT", T.label + 2f, T.inkDark);
            FarmUi.Stretch(modeName.rectTransform, 70f, 0f, 20f, 0f);
            modeName.characterSpacing = T.buttonTracking;
            Reveal(modeChip, 11);

            goalText = Reveal(FarmUi.Text(card, "Goal Text", "", T.heading, T.labelPaper, true), 12);
            FarmUi.Place(goalText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -825f), new Vector2(800f, 70f));
            movesText = Reveal(FarmUi.Text(card, "Moves", "", T.body, FarmTheme.Alpha(T.labelPaper, 0.8f), false), 12);
            FarmUi.Place(movesText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -885f), new Vector2(800f, 50f));

            var sticker = FarmUi.Sticker(card, "Friend Sticker", new Vector2(180f, 180f), T.labelPaper);
            FarmUi.Place(sticker, new Vector2(0f, 0f), new Vector2(150f, 395f), new Vector2(180f, 180f));
            sticker.localRotation = Quaternion.Euler(0f, 0f, -7f);
            friend = CharacterView.Create(sticker, "Friend", 180f, CharacterView.Framing.Portrait, false);
            FarmUi.Stretch(friend.rectTransform, 6f, 6f, 6f, 6f);
            Reveal(sticker, 13);
            tipText = FarmUi.Bubble(card, "Tip", 560f, 190f, out var bubble);
            FarmUi.Place(bubble, new Vector2(0f, 0f), new Vector2(270f, 395f), new Vector2(560f, 190f), new Vector2(0f, 0.5f));
            tipText.fontSize = T.body - 2f;
            FarmTextFit.For(tipText).Grow(bubble, 250f);   // room to grow without reaching the goal lines
            bubble.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            Reveal(bubble, 14);

            livesText = Reveal(FarmUi.Text(card, "Lives", "", T.label, FarmTheme.Alpha(T.labelPaper, 0.85f), false), 20);
            FarmUi.Place(livesText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 240f), new Vector2(800f, 50f));

            play = FarmUi.Button(card, "Play", "Play", ButtonStyle.Primary, 540f, 150f);
            FarmUi.Place((RectTransform)play.transform, new Vector2(0.5f, 0f), new Vector2(0f, 125f), new Vector2(540f, 150f));
            play.idleBreath = 0.03f;
            play.cue = Cue.LevelStart;
            var heart = FarmIcons.Build(FarmIcon.Heart, play.face, 64f, Color.white);
            FarmUi.Place(heart, new Vector2(1f, 0.5f), new Vector2(-72f, 6f), heart.sizeDelta);
            play.onClick.AddListener(() => Root.PlayLevel(level));
            play.onLocked.AddListener(() => Root.Shop.Open());
            Reveal(play, 21);

            var close = FarmUi.IconButton(card, "Close", FarmIcon.Close, ButtonStyle.Cream, 96f, T.inkDark);
            FarmUi.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-20f, -20f), new Vector2(96f, 96f));
            close.cue = Cue.UiBack;
            close.onClick.AddListener(Back);
            Reveal(close, 1);
        }

        protected override void OnOpening()
        {
            var info = FarmProgress.Level(level);
            if (info == null) return;
            int area = FarmProgress.AreaOf(level);
            bool hard = FarmProgress.IsHard(level), boss = FarmProgress.IsBoss(level);
            if (T.IsStand)
            {
                var brand = FarmBrands.For(area);
                ribbon.text = $"LEVEL {level + 1}";
                eyebrow.text = brand.line.ToUpperInvariant();
                brandName.text = brand.name;
                brandName.color = brand.accent;
                var lf = label.Fill; lf.color = brand.ground; label.Fill = lf;
                FarmUi.Outline(label, brand.accent, 7f);
                tag.gameObject.SetActive(hard || boss);
                stamp.text = boss ? "FINALE" : "HARD";
                stamp.color = boss ? T.sunInk : FarmTheme.Light(T.berry, 0.25f);
                if (hard || boss) tag.GetComponent<UiStamp>().Play(0.45f);
            }
            else
            {
                ribbon.text = $"Level {level + 1}";
                eyebrow.text = $"{FarmProgress.AreaName(area)}  ·  Area {area + 1}".ToUpperInvariant();
                tag.gameObject.SetActive(hard || boss);
                tagText.text = boss ? "FINALE" : "HARD LEVEL";
                tagShape.color = boss ? T.sunflowerDark : T.berry;
            }

            int best = FarmProgress.Stars(level);
            for (int i = 0; i < 3; i++) FarmUi.SetStarFilled(stars[i], i < best);

            var tint = FarmModes.Tint(info.mode);
            if (!T.IsStand) modeChip.color = tint;   // white fill, vertex tint: one material for every mode
            modeName.text = FarmModes.Name(info.mode).ToUpperInvariant();
            for (int i = modeIconHolder.childCount - 1; i >= 0; i--) Destroy(modeIconHolder.GetChild(i).gameObject);
            var mi = FarmIcons.Build(FarmModes.Icon(info.mode), modeIconHolder, 44f, T.IsStand ? tint : Color.white);
            mi.anchoredPosition = Vector2.zero;

            var sprite = MatchBoard.ObjectiveIcon(info);
            for (int i = objectiveHolder.childCount - 1; i >= 0; i--) Destroy(objectiveHolder.GetChild(i).gameObject);
            objective.sprite = sprite;
            objective.enabled = sprite != null;
            if (sprite == null)
            {
                var big = FarmIcons.Build(FarmModes.Icon(info.mode), objectiveHolder, 140f, tint);
                big.anchoredPosition = Vector2.zero;
            }
            goalText.text = FarmModes.Goal(info);
            movesText.text = info.maxTime > 0 ? $"in {info.maxTime} seconds" : $"in {info.maxMoves} moves";

            var host = CharacterRoster.HostOf(area);
            friend.Show(host);
            tipText.text = $"<b>{host.ShortName}:</b> {CharacterRoster.TipFor(info.mode)}";

            var player = FruitBlast.Player.Player.Instance;
            int hearts = player != null ? player.Hearts() : 0;
            play.locked = hearts <= 0;
            if (hearts > 0) livesText.text = $"Costs 1 life  ·  you have {hearts}";
            else
            {
                int secs = player != null ? Mathf.Max(0, Mathf.CeilToInt(player.TimeTillNextHeart())) : 0;
                livesText.text = $"Out of lives! Next one in {secs / 60:00}:{secs % 60:00}";
            }
        }

        protected override void OnOpened() => friend.React(CharacterMood.Talk);
    }

    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Pause: resume, quick sound toggles, settings, and quitting (tap twice to confirm).</summary>
    [AddComponentMenu("")]
    public sealed class PausePopup : FarmPopup
    {
        protected override Vector2 CardSize => new Vector2(860f, 1060f);

        TextMeshProUGUI info;
        FarmToggle music, sound;
        FarmButton quit;
        float quitArmedUntil;

        protected override void BuildContent(RectTransform card)
        {
            BuildFrame(card, "Paused", T.skyDeep);
            info = Reveal(FarmUi.Text(card, "Info", "", T.body, T.inkSoft, false), 5);
            FarmUi.Place(info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(760f, 90f));

            music = Row(card, "Music", -270f, 10, on => FarmAudio.SetMuted(AudioChannelType.Music, !on));
            sound = Row(card, "Sound", -380f, 11, on =>
            {
                FarmAudio.SetMuted(AudioChannelType.SFX, !on);
                FarmAudio.SetMuted(AudioChannelType.UI, !on);
                Sfx.Muted = !on;
            });

            var resume = FarmUi.Button(card, "Resume", "Resume", ButtonStyle.Primary, 560f, 140f);
            FarmUi.Place((RectTransform)resume.transform, new Vector2(0.5f, 0f), new Vector2(0f, 420f), new Vector2(560f, 140f));
            resume.idleBreath = 0.02f;
            resume.onClick.AddListener(Back);
            Reveal(resume, 20);

            var settings = FarmUi.Button(card, "Settings", "Settings", ButtonStyle.Cream, 460f, 112f);
            FarmUi.Place((RectTransform)settings.transform, new Vector2(0.5f, 0f), new Vector2(0f, 270f), new Vector2(460f, 112f));
            settings.onClick.AddListener(() => Root.Settings.Open());
            Reveal(settings, 21);

            quit = FarmUi.Button(card, "Quit", "Quit level", ButtonStyle.Wood, 460f, 112f);
            FarmUi.Place((RectTransform)quit.transform, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(460f, 112f));
            quit.cue = Cue.UiBack;
            quit.onClick.AddListener(OnQuit);
            Reveal(quit, 22);
        }

        FarmToggle Row(RectTransform card, string label, float y, int order, System.Action<bool> changed)
        {
            var row = FarmUi.Well(card, label);
            FarmUi.Place(row.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(700f, 96f));
            var t = FarmUi.Text(row.transform, "Label", label, T.heading * 0.85f, T.ink, true, TextAlignmentOptions.Left);
            FarmUi.Stretch(t.rectTransform, 40f, 0f, 200f, 0f);
            var toggle = FarmToggle.Create(row.transform, "Toggle", true);
            FarmUi.Place((RectTransform)toggle.transform, new Vector2(1f, 0.5f), new Vector2(-110f, 0f), new Vector2(150f, 72f));
            toggle.onChanged = changed;
            Reveal(row, order);
            return toggle;
        }

        protected override void OnOpening()
        {
            quitArmedUntil = 0f;
            quit.SetText("Quit level");
            var board = MatchBoard.Instance;
            var game = board != null ? board._info : null;
            if (game != null)
            {
                int left = Mathf.Max(0, game.ObjectiveGoal() - game.ObjectiveCurrent());
                info.text = $"Level {game.data.level + 1}  ·  {FarmModes.Goal(game.data)}\n{(left > 0 ? left + " to go" : "Goal done!")}  ·  {game.MovesLeft} moves left";
            }
            music.SetWithoutNotify(!FarmAudio.Muted(AudioChannelType.Music));
            sound.SetWithoutNotify(!FarmAudio.Muted(AudioChannelType.SFX));
        }

        void OnQuit()
        {
            if (Time.unscaledTime > quitArmedUntil)
            {
                quitArmedUntil = Time.unscaledTime + 2.5f;
                quit.SetText("Tap again - lose a life");
                return;
            }
            Root.QuitToMap();
        }

        void Update()
        {
            if (quitArmedUntil > 0f && Time.unscaledTime > quitArmedUntil)
            {
                quitArmedUntil = 0f;
                quit.SetText("Quit level");
            }
        }

        public override void Back() => Close(() => Root.ResumeLevel());
    }

    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// After a level. A win stamps the stars in one by one (rising chimes), counts the score up, pays
    /// out the coins and has the farm friend dance; a loss says how close it was ("just 3 to go")
    /// with the friend sad, and offers a retry.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class ResultsPopup : FarmPopup
    {
        protected override Vector2 CardSize => new Vector2(920f, 1240f);
        protected override bool ClosesOnScrim => false;
        protected override string OpenCue => null;

        FarmLabel ribbon, scoreLabel, coinsLabel;
        TextMeshProUGUI subtitle, lineText;
        readonly SDFStar[] stars = new SDFStar[3];
        readonly UiPunch[] starPunch = new UiPunch[3];
        RectTransform coinsRow;
        UiPunch coinsPunch;
        CharacterView friend;
        FarmButton primary, secondary;
        GameOverInfo result;
        int coins;
        Coroutine sequence;

        // Fruit Stand: county-fair judging
        readonly RectTransform[] rosettes = new RectTransform[3];
        FarmLabel gradeStamp, mentionStamp;

        static string Grade(int stars) => stars >= 3 ? "Fancy" : stars == 2 ? "Choice" : "Good";
        static string Prize(int stars) => stars >= 3 ? "Blue Ribbon!" : stars == 2 ? "Red Ribbon!" : "White Ribbon!";

        public void Show(GameOverInfo info, int coinsEarned)
        {
            result = info;
            coins = coinsEarned;
            Open();
        }

        protected override void BuildContent(RectTransform card)
        {
            ribbon = BuildFrame(card, "Level Complete!", T.meadow, false);
            if (T.IsStand)
            {
                BuildStand(card);
                return;
            }

            friend = CharacterView.Create(card, "Friend", 330f, CharacterView.Framing.Full, true);
            FarmUi.Place(friend.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(330f, 330f), new Vector2(0.5f, 1f));
            Reveal(friend, 4);

            lineText = Reveal(FarmUi.Text(card, "Line", "", T.heading, T.ink), 5);
            FarmUi.Place(lineText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -470f), new Vector2(820f, 70f));

            for (int i = 0; i < 3; i++)
            {
                stars[i] = FarmUi.Star(card, "Star " + (i + 1), i == 1 ? 170f : 140f, false);
                FarmUi.Place(stars[i].rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 190f, i == 1 ? -600f : -580f), stars[i].rectTransform.sizeDelta);
                starPunch[i] = stars[i].gameObject.AddComponent<UiPunch>();
                Reveal(stars[i], 8 + i);
            }

            subtitle = Reveal(FarmUi.Eyebrow(card, "Score"), 11);
            FarmUi.Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -710f), new Vector2(700f, 40f));
            scoreLabel = FarmUi.Label(card, "Score", "0", T.hero, T.ink, FarmTheme.Alpha(Color.white, 0.8f));
            FarmUi.Place(scoreLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -790f), new Vector2(800f, 110f));
            Reveal(scoreLabel, 12);

            var coinShape = FarmUi.Round(card, "Coins", T.butter, 40f);
            coinsRow = coinShape.rectTransform;
            FarmUi.Place(coinsRow, new Vector2(0.5f, 1f), new Vector2(0f, -900f), new Vector2(300f, 84f));
            FarmUi.Outline(coinShape, T.outline, 5f);
            var coinIcon = FarmIcons.Build(FarmIcon.Coin, coinsRow, 76f, Color.white);
            FarmUi.Place(coinIcon, new Vector2(0f, 0.5f), new Vector2(50f, 0f), coinIcon.sizeDelta);
            coinsLabel = FarmUi.Label(coinsRow, "Value", "+0", T.heading, T.ink, FarmTheme.Alpha(Color.white, 0.8f));
            FarmUi.Stretch(coinsLabel.rectTransform, 90f, 0f, 20f, 4f);
            coinsPunch = coinsRow.gameObject.AddComponent<UiPunch>();
            Reveal(coinsRow, 13);

            primary = FarmUi.Button(card, "Primary", "Next", ButtonStyle.Primary, 420f, 140f);
            FarmUi.Place((RectTransform)primary.transform, new Vector2(0.5f, 0f), new Vector2(200f, 120f), new Vector2(420f, 140f));
            primary.idleBreath = 0.025f;
            primary.onClick.AddListener(OnPrimary);
            primary.onLocked.AddListener(() => Root.Shop.Open());
            Reveal(primary, 21);

            secondary = FarmUi.Button(card, "Map", "Map", ButtonStyle.Cream, 340f, 124f);
            FarmUi.Place((RectTransform)secondary.transform, new Vector2(0.5f, 0f), new Vector2(-240f, 120f), new Vector2(340f, 124f));
            secondary.cue = Cue.UiBack;
            secondary.onClick.AddListener(() => Root.QuitToMap());
            Reveal(secondary, 20);
        }

        /// <summary>The judging table: bunting, rosettes, a grade stamp, coins on a kraft tag.</summary>
        void BuildStand(RectTransform card)
        {
            Reveal(FarmUi.Bunting(card, card.sizeDelta.x - 60f, 11, -118f), 2);

            friend = CharacterView.Create(card, "Friend", 300f, CharacterView.Framing.Full, true);
            FarmUi.Place(friend.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(300f, 300f), new Vector2(0.5f, 1f));
            Reveal(friend, 4);

            lineText = Reveal(FarmUi.Text(card, "Line", "", T.heading * 0.9f, T.inkDark, false), 5);
            FarmUi.Place(lineText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -500f), new Vector2(820f, 70f));

            Color[] ribbons = { T.ribbonWhite, T.ribbonRed, T.ribbonBlue };
            for (int i = 0; i < 3; i++)
            {
                float size = i == 2 ? 170f : 140f;
                rosettes[i] = FarmUi.Rosette(card, "Rosette " + (i + 1), ribbons[i], size);
                // blue (first prize) in the middle, red on the right, white on the left
                float x = i == 0 ? -220f : i == 1 ? 220f : 0f;
                FarmUi.Place(rosettes[i], new Vector2(0.5f, 1f), new Vector2(x, i == 2 ? -560f : -585f), rosettes[i].sizeDelta, new Vector2(0.5f, 1f));
                FarmUi.Group(rosettes[i]);
                starPunch[i] = rosettes[i].gameObject.AddComponent<UiPunch>();
            }

            subtitle = Reveal(FarmUi.Eyebrow(card, "Score", T.inkDark), 11);
            FarmUi.Place(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -835f), new Vector2(700f, 40f));
            scoreLabel = FarmUi.Label(card, "Score", "0", T.hero * 0.9f, T.inkDark, FarmTheme.Alpha(Color.white, 0.5f));
            FarmUi.Place(scoreLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -905f), new Vector2(800f, 100f));
            Reveal(scoreLabel, 12);

            gradeStamp = FarmUi.Stamp(card, "Grade", "Fancy", T.leafInk, T.heading, new Vector2(330f, 96f));
            FarmUi.Place((RectTransform)gradeStamp.transform.parent, new Vector2(0.5f, 1f), new Vector2(-200f, -1000f), new Vector2(330f, 96f));
            mentionStamp = FarmUi.Stamp(card, "Mention", "Honourable mention", T.crateBlueLight, T.label, new Vector2(520f, 80f));
            FarmUi.Place((RectTransform)mentionStamp.transform.parent, new Vector2(0.5f, 1f), new Vector2(0f, -1000f), new Vector2(520f, 80f));

            var coinShape = FarmUi.Sheet(card, "Coins", T.kraft, 10f, true);
            coinsRow = coinShape.rectTransform;
            FarmUi.Place(coinsRow, new Vector2(0.5f, 1f), new Vector2(200f, -1000f), new Vector2(250f, 84f));
            var coinIcon = FarmIcons.Build(FarmIcon.Coin, coinsRow, 70f, Color.white);
            FarmUi.Place(coinIcon, new Vector2(0f, 0.5f), new Vector2(46f, 0f), coinIcon.sizeDelta);
            coinsLabel = FarmUi.Label(coinsRow, "Value", "+0", T.heading, T.inkDark, FarmTheme.Alpha(Color.white, 0.5f));
            FarmUi.Stretch(coinsLabel.rectTransform, 84f, 0f, 16f, 4f);
            coinsPunch = coinsRow.gameObject.AddComponent<UiPunch>();

            primary = FarmUi.Button(card, "Primary", "Next", ButtonStyle.Primary, 420f, 140f);
            FarmUi.Place((RectTransform)primary.transform, new Vector2(0.5f, 0f), new Vector2(200f, 110f), new Vector2(420f, 140f));
            primary.idleBreath = 0.025f;
            primary.onClick.AddListener(OnPrimary);
            primary.onLocked.AddListener(() => Root.Shop.Open());
            Reveal(primary, 21);

            secondary = FarmUi.Button(card, "Map", "Map", ButtonStyle.Cream, 340f, 124f);
            FarmUi.Place((RectTransform)secondary.transform, new Vector2(0.5f, 0f), new Vector2(-240f, 110f), new Vector2(340f, 124f));
            secondary.cue = Cue.UiBack;
            secondary.onClick.AddListener(() => Root.QuitToMap());
            Reveal(secondary, 20);
        }

        protected override void OnOpening()
        {
            bool won = result.won;
            ribbon.text = won ? (T.IsStand ? Prize(Mathf.Clamp(result.stars, 1, 3)) : "Level Complete!") : "Out of Moves";
            if (T.IsStand)
            {
                for (int i = 0; i < 3; i++)
                {
                    FarmUi.Group(rosettes[i]).alpha = won ? 0.18f : 0f;
                    rosettes[i].localScale = Vector3.one;
                }
                gradeStamp.transform.parent.gameObject.SetActive(won);
                mentionStamp.transform.parent.gameObject.SetActive(!won);
                gradeStamp.transform.parent.GetComponent<UiStamp>().Hide();
                mentionStamp.transform.parent.GetComponent<UiStamp>().Hide();
                gradeStamp.text = Grade(Mathf.Clamp(result.stars, 1, 3)).ToUpperInvariant();
            }
            friend.Show(Root != null ? Root.Companion : CharacterRoster.All[0]);
            foreach (var s in stars) if (s != null) FarmUi.SetStarFilled(s, false);
            scoreLabel.text = "0";
            coinsRow.gameObject.SetActive(won && coins > 0);
            coinsLabel.text = "+0";
            primary.SetText(won ? "Next" : "Try again");
            var player = FruitBlast.Player.Player.Instance;
            primary.locked = !won && (player == null || player.Hearts() <= 0);

            if (won) lineText.text = CharacterRoster.Win();
            else
            {
                var game = MatchBoard.Instance != null ? MatchBoard.Instance._info : null;
                int left = game != null ? Mathf.Max(0, game.ObjectiveGoal() - game.ObjectiveCurrent()) : 0;
                lineText.text = left > 0 && game != null && game.data.mode != GameMode.Target
                    ? $"So close - just {left} to go!"
                    : CharacterRoster.Lose();
            }
        }

        protected override void OnOpened()
        {
            if (sequence != null) StopCoroutine(sequence);
            sequence = StartCoroutine(Sequence());
        }

        protected override void OnClosing()
        {
            if (sequence != null) StopCoroutine(sequence);
            sequence = null;
        }

        IEnumerator Sequence()
        {
            bool won = result.won;
            friend.React(won ? CharacterMood.Cheer : CharacterMood.Sad);
            if (!won) Sfx.Play(Cue.CharSad);
            else Sfx.Play(Cue.CharCheer);

            // score count-up
            float t = 0f;
            const float CountTime = 0.9f;
            while (t < CountTime)
            {
                t += FarmMotion.Delta;
                float k = FarmMotion.OutCubic(t / CountTime);
                scoreLabel.text = MegaUtils.AddCommasToNumber(Mathf.RoundToInt(result.score * k));
                yield return null;
            }
            scoreLabel.text = MegaUtils.AddCommasToNumber(result.score);

            // stars, one by one (Fruit Stand: rosettes pinned on, white, red, then blue)
            int earned = won ? Mathf.Clamp(result.stars, 1, 3) : 0;
            for (int i = 0; i < earned; i++)
            {
                if (T.IsStand)
                {
                    FarmUi.Group(rosettes[i]).alpha = 1f;
                    starPunch[i].Punch(0.6f);
                    Sfx.Play(Cue.UiRosette, i + 1);
                    Sfx.Play(Cue.MetaStar, i + 1);
                    UiSwing.KickAll(70f);
                }
                else
                {
                    FarmUi.SetStarFilled(stars[i], true);
                    starPunch[i].Punch(0.55f);
                    Sfx.Play(Cue.MetaStar, i + 1);
                }
                yield return new WaitForSecondsRealtime(0.36f);
            }
            if (T.IsStand)
            {
                if (won) gradeStamp.transform.parent.GetComponent<UiStamp>().Play();
                else mentionStamp.transform.parent.GetComponent<UiStamp>().Play(0.2f);
                yield return new WaitForSecondsRealtime(0.4f);
            }

            if (won && coins > 0)
            {
                if (T.IsStand)
                {
                    // the coins wait on the sheet: a swipe sweeps them in, or they go in by themselves
                    float wait = 0f;
                    Vector2 last = Input.mousePosition;
                    while (wait < 1.5f)
                    {
                        wait += FarmMotion.Delta;
                        bool swiped = Input.touchCount > 0 ? Input.GetTouch(0).deltaPosition.magnitude > 18f
                                                           : Input.GetMouseButton(0) && ((Vector2)Input.mousePosition - last).magnitude > 18f;
                        last = Input.mousePosition;
                        if (swiped) break;
                        yield return null;
                    }
                }
                for (int c = 1; c <= coins; c++)
                {
                    coinsLabel.text = "+" + c;
                    coinsPunch.Punch(0.12f);
                    Sfx.Play(Cue.MetaCoin, 0, 0.7f);
                    yield return new WaitForSecondsRealtime(0.07f);
                }
            }
            sequence = null;
        }

        void OnPrimary() => Root.Replay(result.won);
    }
}
