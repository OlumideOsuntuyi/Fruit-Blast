using System.Collections.Generic;

using Core.Audio;

using FruitBlast.Audio;
using FruitBlast.Characters;
using FruitBlast.Quality;

using LostOasis.SDF;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// Settings: music and sound volumes, vibration, calmer motion, animated friends, credits.
    /// Fruit Stand: the back of a seed packet, with picture quality as four juice glasses (from
    /// nearly empty to full), Auto, the frame rate, and a switch for each effect.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class SettingsPopup : FarmPopup
    {
        protected override Vector2 CardSize => T.IsStand ? new Vector2(920f, 1560f) : new Vector2(900f, 1240f);

        FarmSlider music, sound;
        FarmToggle vibration, calm, online;

        // Fruit Stand: picture quality
        readonly List<FruitBlast.UI.Liquid.LiquidGraphic> glasses = new List<FruitBlast.UI.Liquid.LiquidGraphic>();
        readonly List<RectTransform> glassRings = new List<RectTransform>();
        readonly List<FarmButton> fpsChips = new List<FarmButton>();
        static readonly int[] FpsChoices = { 0, 30, 60, 120 };
        FarmToggle auto, juice, backgrounds, shake, tilt, flashing;
        TextMeshProUGUI autoNote;
        RectTransform list;
        float rowY;

        protected override void BuildContent(RectTransform card)
        {
            BuildFrame(card, "Settings", T.meadow);
            if (T.IsStand)
            {
                BuildStand(card);
                return;
            }

            music = SliderRow(card, "Music", -170f, 10, AudioChannelType.Music);
            sound = SliderRow(card, "Sound", -330f, 11, AudioChannelType.SFX);
            sound.onChanged += v => FarmAudio.SetVolume(AudioChannelType.UI, v);

            vibration = ToggleRow(card, "Vibration", -500f, 12, on => FarmPrefs.Vibration = on);
            calm = ToggleRow(card, "Calm motion", -620f, 13, on => FarmPrefs.ReduceMotion = on);
            online = ToggleRow(card, "Animated friends", -740f, 14, on =>
            {
                FarmPrefs.OnlineCharacters = on;
                if (Root != null) Root.Toasts.Show(on ? "Farm friends will come to life next time they appear." : "Farm friends will use their pictures.", FarmIcon.Paw);
            });

            var credits = Reveal(FarmUi.Text(card, "Credits", "Sounds from Pixabay (Pixabay Content License).\nFarm friends drawn by the ArkPlay avatar engine.",
                                              T.label, T.inkSoft, false), 20);
            FarmUi.Place(credits.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 260f), new Vector2(800f, 110f));

            var done = FarmUi.Button(card, "Done", "Done", ButtonStyle.Secondary, 420f, 130f);
            FarmUi.Place((RectTransform)done.transform, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(420f, 130f));
            done.onClick.AddListener(Back);
            Reveal(done, 21);
        }

        FarmSlider SliderRow(RectTransform card, string label, float y, int order, AudioChannelType channel)
        {
            var row = FarmUi.Well(card, label);
            FarmUi.Place(row.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(780f, 140f), new Vector2(0.5f, 1f));
            var t = FarmUi.Text(row.transform, "Label", label, T.heading * 0.85f, T.ink, true, TextAlignmentOptions.Left);
            FarmUi.Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(240f, 80f), new Vector2(0f, 0.5f));
            var slider = FarmSlider.Create(row.transform, "Slider", 420f, FarmAudio.Volume(channel));
            FarmUi.Place((RectTransform)slider.transform, new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(420f, 40f), new Vector2(1f, 0.5f));
            slider.onChanged = v => FarmAudio.SetVolume(channel, v);
            Reveal(row, order);
            return slider;
        }

        FarmToggle ToggleRow(RectTransform card, string label, float y, int order, System.Action<bool> changed)
        {
            var row = FarmUi.Well(card, label);
            FarmUi.Place(row.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(780f, 100f), new Vector2(0.5f, 1f));
            var t = FarmUi.Text(row.transform, "Label", label, T.heading * 0.8f, T.ink, true, TextAlignmentOptions.Left);
            FarmUi.Stretch(t.rectTransform, 40f, 0f, 220f, 0f);
            var toggle = FarmToggle.Create(row.transform, "Toggle", true);
            FarmUi.Place((RectTransform)toggle.transform, new Vector2(1f, 0.5f), new Vector2(-110f, 0f), new Vector2(150f, 72f));
            toggle.onChanged = changed;
            Reveal(row, order);
            return toggle;
        }

        void BuildStand(RectTransform card)
        {
            var sub = Reveal(FarmUi.Eyebrow(card, "Planting instructions", T.inkDark), 4);
            FarmUi.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(760f, 40f));

            var viewport = FarmUi.Rect(card, "List");
            FarmUi.Stretch(viewport, 40f, 170f, 40f, 250f);
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 30);
            viewport.gameObject.AddComponent<UiHitArea>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            scroll.viewport = viewport;
            list = FarmUi.Rect(viewport, "Rows");
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = new Vector2(1f, 1f);
            list.pivot = new Vector2(0.5f, 1f);
            scroll.content = list;
            Reveal(viewport, 10);
            rowY = -10f;

            music = StandSlider("Music", AudioChannelType.Music);
            sound = StandSlider("Sound", AudioChannelType.SFX);
            sound.onChanged += v => FarmAudio.SetVolume(AudioChannelType.UI, v);

            // picture quality: four juice glasses
            Heading("Picture quality");
            var row = FarmUi.Rect(list, "Glasses");
            FarmUi.Place(row, new Vector2(0.5f, 1f), new Vector2(0f, rowY), new Vector2(800f, 230f), new Vector2(0.5f, 1f));
            string[] names = { "Saver", "Balanced", "Juicy", "Max" };
            for (int i = 0; i < 4; i++)
            {
                int tier = i;
                var cell = FarmUi.Rect(row, names[i]);
                FarmUi.Place(cell, new Vector2(0f, 1f), new Vector2(100f + i * 200f, -110f), new Vector2(170f, 210f));
                var hit = cell.gameObject.AddComponent<UiHitArea>();
                var face = FarmUi.Rect(cell, "Face");
                FarmUi.Stretch(face);
                var ring = FarmUi.Round(face, "Ring", new Color(1f, 1f, 1f, 0f), 22f);
                FarmUi.Stretch(ring.rectTransform, 10f, 0f, 10f, 0f);
                FarmUi.Stitch(ring, FarmTheme.Alpha(T.tomato, 0.9f), 3f, 4f, 10f, 6f);
                glassRings.Add(ring.rectTransform);
                var glassRt = FarmUi.Rect(face, "Glass");
                FarmUi.Place(glassRt, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(78f, 120f), new Vector2(0.5f, 1f));
                var glass = glassRt.gameObject.AddComponent<FruitBlast.UI.Liquid.LiquidGraphic>();
                glass.cornerRadius = 0.16f;
                glass.glass = true;
                glass.bubbles = true;
                glass.SetColours(FarmTheme.Light(T.citrus, 0.3f), FarmTheme.Shade(T.citrus, 0.2f));
                glass.Snap(0.22f + i * 0.24f);
                glasses.Add(glass);
                var label = FarmUi.Text(face, "Name", names[i].ToUpperInvariant(), T.caption + 2f, T.inkDark);
                FarmUi.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(170f, 40f));
                label.characterSpacing = 3f;
                var b = cell.gameObject.AddComponent<FarmButton>();
                b.targetGraphic = hit;
                b.face = face;
                b.jam = glass;
                b.cue = Cue.UiJarFill;
                b.onClick.AddListener(() => { FarmQuality.ManualTier = (QualityTier)tier; RefreshQuality(); });
            }
            rowY -= 240f;
            auto = StandToggle("Pick for me (Auto)", on => { FarmQuality.Auto = on; RefreshQuality(); });
            autoNote = FarmUi.Text(list, "Auto Note", "", T.caption + 2f, T.inkSoft, false, TextAlignmentOptions.Left);
            FarmUi.Place(autoNote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, rowY + 6f), new Vector2(760f, 40f), new Vector2(0.5f, 1f));
            rowY -= 50f;

            // frame rate chips
            var fpsRow = FarmUi.Rect(list, "Frame Rate");
            FarmUi.Place(fpsRow, new Vector2(0.5f, 1f), new Vector2(0f, rowY), new Vector2(800f, 90f), new Vector2(0.5f, 1f));
            var fpsLabel = FarmUi.Text(fpsRow, "Label", "Frame rate", T.heading * 0.75f, T.inkDark, true, TextAlignmentOptions.Left);
            FarmUi.Stretch(fpsLabel.rectTransform, 20f, 0f, 460f, 0f);
            string[] fpsNames = { "Auto", "30", "60", "120" };
            for (int i = 0; i < 4; i++)
            {
                int choice = FpsChoices[i];
                var chip = FarmUi.Button(fpsRow, "Fps " + fpsNames[i], fpsNames[i], ButtonStyle.Cream, 100f, 74f);
                FarmUi.Place((RectTransform)chip.transform, new Vector2(1f, 0.5f), new Vector2(-400f + i * 106f + 50f, 0f), new Vector2(100f, 74f));
                chip.label.fontSize = T.label;
                chip.label.face.characterSpacing = 0f;
                chip.label.face.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                Stretch0(chip.label);
                if (chip.label.shadow != null)
                {
                    chip.label.shadow.characterSpacing = 0f;
                    chip.label.shadow.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                }
                chip.onClick.AddListener(() => { FarmQuality.FrameRateChoice = choice; RefreshQuality(); });
                fpsChips.Add(chip);
            }
            rowY -= 100f;

            Heading("Effects");
            juice = StandToggle("Juice & splashes", on => FarmQuality.JuiceEffects = on);
            backgrounds = StandToggle("Moving backgrounds", on => FarmQuality.MovingBackgrounds = on);
            shake = StandToggle("Screen shake", on => FarmQuality.ScreenShake = on);
            tilt = StandToggle("Tilt the phone to slosh", on => FarmQuality.TiltEffects = on);
            vibration = StandToggle("Vibration", on => FarmPrefs.Vibration = on);

            Heading("Comfort");
            calm = StandToggle("Calm motion", on => FarmQuality.CalmMotion = on);
            flashing = StandToggle("Fewer flashes", on => FarmQuality.ReduceFlashing = on);
            online = StandToggle("Animated friends", on =>
            {
                FarmPrefs.OnlineCharacters = on;
                if (Root != null) Root.Toasts.Show(on ? "Farm friends will come to life next time they appear." : "Farm friends will use their pictures.", FarmIcon.Paw);
            });

            var credits = FarmUi.Text(list, "Credits", "Sounds from Pixabay (Pixabay Content License).\nFarm friends drawn by the ArkPlay avatar engine.", T.label, T.inkSoft, false);
            FarmUi.Place(credits.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, rowY - 10f), new Vector2(760f, 110f), new Vector2(0.5f, 1f));
            rowY -= 130f;
            list.sizeDelta = new Vector2(0f, -rowY);

            var done = FarmUi.Button(card, "Done", "Done", ButtonStyle.Secondary, 420f, 130f);
            FarmUi.Place((RectTransform)done.transform, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(420f, 130f));
            done.onClick.AddListener(Back);
            Reveal(done, 21);
        }

        static void Stretch0(FarmLabel l) => FarmUi.Stretch(l.rectTransform, 4f, 0f, 4f, 4f);

        void Heading(string text)
        {
            var h = FarmUi.Eyebrow(list, text, T.tomato);
            FarmUi.Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, rowY - 18f), new Vector2(760f, 40f), new Vector2(0.5f, 1f));
            h.alignment = TextAlignmentOptions.Left;
            rowY -= 56f;
        }

        FarmSlider StandSlider(string label, AudioChannelType channel)
        {
            var row = FarmUi.Well(list, label);
            FarmUi.Place(row.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, rowY), new Vector2(800f, 118f), new Vector2(0.5f, 1f));
            var t = FarmUi.Text(row.transform, "Label", label, T.heading * 0.8f, T.inkDark, true, TextAlignmentOptions.Left);
            FarmUi.Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(240f, 80f), new Vector2(0f, 0.5f));
            var slider = FarmSlider.Create(row.transform, "Slider", 420f, FarmAudio.Volume(channel));
            FarmUi.Place((RectTransform)slider.transform, new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(420f, 40f), new Vector2(1f, 0.5f));
            slider.onChanged = v => FarmAudio.SetVolume(channel, v);
            rowY -= 132f;
            return slider;
        }

        FarmToggle StandToggle(string label, System.Action<bool> changed)
        {
            var row = FarmUi.Rect(list, label);
            FarmUi.Place(row, new Vector2(0.5f, 1f), new Vector2(0f, rowY), new Vector2(800f, 86f), new Vector2(0.5f, 1f));
            var line = FarmUi.Round(row, "Rule", FarmTheme.Alpha(T.inkDark, 0.18f), FarmUi.Pill);
            FarmUi.Place(line.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(780f, 3f));
            var t = FarmUi.Text(row, "Label", label, T.heading * 0.72f, T.inkDark, true, TextAlignmentOptions.Left);
            FarmUi.Stretch(t.rectTransform, 20f, 0f, 200f, 0f);
            var toggle = FarmToggle.Create(row, "Toggle", true);
            FarmUi.Place((RectTransform)toggle.transform, new Vector2(1f, 0.5f), new Vector2(-95f, 0f), new Vector2(150f, 72f));
            toggle.onChanged = changed;
            rowY -= 92f;
            return toggle;
        }

        void RefreshQuality()
        {
            if (!T.IsStand) return;
            var tier = FarmQuality.Tier;
            for (int i = 0; i < glassRings.Count; i++) glassRings[i].gameObject.SetActive(i == (int)tier);
            auto.SetWithoutNotify(FarmQuality.Auto);
            autoNote.text = FarmQuality.Auto
                ? $"Auto is using {tier}. It steps down if the game slows, and back up when it can."
                : "Tap a glass to choose. Fuller glasses look juicier and use more battery.";
            int fps = FarmQuality.FrameRateChoice;
            for (int i = 0; i < fpsChips.Count; i++)
                fpsChips[i].body.color = FpsChoices[i] == fps ? FarmTheme.Hex("F5C542") : Color.white;
        }

        protected override void OnOpening()
        {
            music.SetWithoutNotify(FarmAudio.Volume(AudioChannelType.Music));
            sound.SetWithoutNotify(FarmAudio.Volume(AudioChannelType.SFX));
            vibration.SetWithoutNotify(FarmPrefs.Vibration);
            calm.SetWithoutNotify(FarmPrefs.ReduceMotion);
            online.SetWithoutNotify(FarmPrefs.OnlineCharacters);
            if (T.IsStand)
            {
                juice.SetWithoutNotify(FarmQuality.JuiceEffects);
                backgrounds.SetWithoutNotify(FarmQuality.MovingBackgrounds);
                shake.SetWithoutNotify(FarmQuality.ScreenShake);
                tilt.SetWithoutNotify(FarmQuality.TiltEffects);
                flashing.SetWithoutNotify(FarmQuality.ReduceFlashing);
                RefreshQuality();
            }
        }

        protected override void OnClosing() => FarmPrefs.Save();
    }

    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Farm Friends: every creature, who's unlocked (one joins per area) and who travels with you.
    /// The chosen friend stands on the map, reacts in levels and cheers on the results screen.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class FriendsPopup : FarmPopup
    {
        protected override Vector2 CardSize => new Vector2(960f, 1340f);

        CharacterView featured;
        TextMeshProUGUI featuredName, featuredLine;
        readonly List<CharacterView> portraits = new List<CharacterView>();
        readonly List<RectTransform> locks = new List<RectTransform>();
        readonly List<RectTransform> checks = new List<RectTransform>();
        readonly List<TextMeshProUGUI> names = new List<TextMeshProUGUI>();
        readonly List<FarmButton> cards = new List<FarmButton>();
        FarmCharacter shown;

        protected override void BuildContent(RectTransform card)
        {
            BuildFrame(card, "Farm Friends", T.skyDeep);

            var stage = FarmUi.Well(card, "Stage", T.butter);
            FarmUi.Place(stage.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(860f, 330f), new Vector2(0.5f, 1f));
            Reveal(stage, 5);
            featured = CharacterView.Create(stage.transform, "Featured", 300f, CharacterView.Framing.Full, true);
            FarmUi.Place(featured.rectTransform, new Vector2(0f, 0f), new Vector2(180f, 10f), new Vector2(300f, 300f), new Vector2(0.5f, 0f));
            featuredName = FarmUi.Text(stage.transform, "Name", "", T.heading, T.ink, true, TextAlignmentOptions.Left);
            FarmUi.Place(featuredName.rectTransform, new Vector2(0f, 1f), new Vector2(350f, -40f), new Vector2(480f, 70f), new Vector2(0f, 1f));
            featuredLine = FarmUi.Text(stage.transform, "Line", "", T.body, T.inkSoft, false, TextAlignmentOptions.TopLeft);
            FarmUi.Place(featuredLine.rectTransform, new Vector2(0f, 1f), new Vector2(350f, -115f), new Vector2(480f, 200f), new Vector2(0f, 1f));

            var grid = FarmUi.Rect(card, "Grid");
            FarmUi.Place(grid, new Vector2(0.5f, 1f), new Vector2(0f, -480f), new Vector2(860f, 1000f), new Vector2(0.5f, 1f));
            const int Columns = 4;
            const float CellW = 208f, CellH = 250f;
            for (int i = 0; i < CharacterRoster.All.Count; i++)
            {
                var c = CharacterRoster.All[i];
                int col = i % Columns, row = i / Columns;
                var b = FarmUi.Button(grid, c.id, null, ButtonStyle.Cream, CellW - 16f, CellH - 16f);
                var brt = (RectTransform)b.transform;
                FarmUi.Place(brt, new Vector2(0f, 1f), new Vector2(col * CellW + CellW * 0.5f, -row * CellH - CellH * 0.5f), new Vector2(CellW - 16f, CellH - 16f));
                b.body.SetCornerRadius(34f);
                var pv = CharacterView.Create(b.face, "Portrait", 150f, CharacterView.Framing.Portrait, false);
                FarmUi.Place(pv.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(150f, 150f));
                pv.Show(c);
                var nm = FarmUi.Text(b.face, "Name", c.ShortName, T.label + 2f, T.ink);
                FarmUi.Place(nm.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(190f, 44f));
                var lockRoot = FarmUi.Round(b.face, "Locked", FarmTheme.Alpha(T.IsStand ? T.kraft : T.woodDark, T.IsStand ? 0.88f : 0.55f), 30f);
                FarmUi.Stretch(lockRoot.rectTransform, 8f, 8f, 8f, 8f + T.lip);
                if (T.IsStand)
                {
                    // an empty spot in the album: kraft with a pencilled outline
                    FarmUi.Grain(lockRoot, T.kraftTexture, T.kraftGrain);
                    FarmUi.Stitch(lockRoot, FarmTheme.Alpha(T.inkDark, 0.45f), 2f, 12f, 8f, 6f);
                }
                var inkOnLock = T.IsStand ? T.inkDark : T.cream;
                var li = FarmIcons.Build(FarmIcon.Lock, lockRoot.rectTransform, 70f, inkOnLock);
                li.anchoredPosition = new Vector2(0f, 24f);
                var lt = FarmUi.Text(lockRoot.transform, "Area", $"Area {c.unlockArea + 1}", T.label, inkOnLock);
                FarmUi.Place(lt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(180f, 40f));
                var check = FarmUi.Circle(b.face, "Chosen", T.meadow, 60f);
                FarmUi.Place(check.rectTransform, new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(60f, 60f));
                FarmUi.Outline(check, T.outline, 4f);
                var tick = FarmIcons.Build(FarmIcon.Check, check.rectTransform, 38f, Color.white);
                tick.anchoredPosition = Vector2.zero;
                int captured = i;
                b.onClick.AddListener(() => Choose(captured));
                b.onLocked.AddListener(() => Root.Toasts.Show($"{c.ShortName} joins you in Area {c.unlockArea + 1}!", FarmIcon.Lock));
                Reveal(b, 10 + i);
                portraits.Add(pv);
                locks.Add(lockRoot.rectTransform);
                checks.Add(check.rectTransform);
                names.Add(nm);
                cards.Add(b);
            }
        }

        protected override void OnOpening()
        {
            int area = FarmProgress.CurrentArea;
            var companion = Root != null ? Root.Companion : CharacterRoster.All[0];
            for (int i = 0; i < cards.Count; i++)
            {
                var c = CharacterRoster.All[i];
                bool unlocked = CharacterRoster.IsUnlocked(c, area);
                cards[i].locked = !unlocked;
                locks[i].gameObject.SetActive(!unlocked);
                checks[i].gameObject.SetActive(c == companion);
            }
            Feature(companion, false);
        }

        void Choose(int index)
        {
            var c = CharacterRoster.All[index];
            FarmPrefs.Companion = c.id;
            FarmPrefs.Save();
            for (int i = 0; i < checks.Count; i++) checks[i].gameObject.SetActive(i == index);
            Feature(c, true);
            Sfx.Play(Cue.CharPopIn);
        }

        void Feature(FarmCharacter c, bool react)
        {
            shown = c;
            featured.Show(c);
            featuredName.text = c.name;
            featuredLine.text = $"{c.personality}\n<i>\"{c.catchphrase}\"</i>";
            if (react) featured.React(CharacterMood.Cheer);
        }

        protected override void OnClosing()
        {
            if (Root != null && Root.Current == FarmUiRoot.Mode.Map) Root.Map.Show();
        }
    }

    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The Farm Stand: trade coins for an extra life (the one item the economy implements).</summary>
    [AddComponentMenu("")]
    public sealed class ShopPopup : FarmPopup
    {
        protected override Vector2 CardSize => T.IsStand ? new Vector2(880f, 1200f) : new Vector2(880f, 1000f);
        const int LifeItem = 0;

        FarmLabel coinsLabel;
        TextMeshProUGUI livesLine, priceText;
        FarmButton buy;

        protected override void BuildContent(RectTransform card)
        {
            BuildFrame(card, "Farm Stand", T.sunflowerDark);

            var coins = FarmUi.Chip(card, "Coins", FarmIcon.Coin, Color.white, 280f, out var coinsRt);
            coinsLabel = coins;
            FarmUi.Place(coinsRt, new Vector2(0.5f, 1f), new Vector2(0f, -170f), coinsRt.sizeDelta);
            Reveal(coinsRt, 5);

            float rowTop = -250f;
            if (T.IsStand)
            {
                // a roadside honesty stand: chalk on a board in a wooden frame
                var board = FarmUi.Round(card, "Chalkboard", FarmTheme.Hex("2E3A33"), 10f);
                FarmUi.Place(board.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(760f, 190f), new Vector2(0.5f, 1f));
                FarmUi.Outline(board, T.kraftDark, 12f);
                var chalk = board.Pattern;
                chalk.type = SDFPatternType.Noise;
                chalk.colorA = new Color(1f, 1f, 1f, 0f);
                chalk.colorB = FarmTheme.Alpha(Color.white, 0.05f);   // faint smudges of old chalk
                chalk.scale = new Vector2(22f, 10f);
                chalk.strength = 1f;
                chalk.contrast = 0.8f;
                chalk.softness = 0.3f;
                chalk.octaves = 2;
                board.Pattern = chalk;
                FarmUi.Wobble(board, 1f);
                FarmUi.Shadow(board, FarmTheme.Alpha(T.inkDark, 0.35f), new Vector2(4f, -8f), 4f);
                var chalkText = FarmUi.Text(board.transform, "Chalk", "Fresh lives today!\nLeave your coins in the tin.", T.body + 4f, FarmTheme.Alpha(Color.white, 0.9f), false);
                FarmUi.Stretch(chalkText.rectTransform, 30f, 16f, 30f, 16f);
                Reveal(board, 8);
                rowTop = -470f;
            }
            var row = FarmUi.Well(card, "Life");
            FarmUi.Place(row.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, rowTop), new Vector2(780f, 330f), new Vector2(0.5f, 1f));
            Reveal(row, 10);
            var heart = FarmIcons.Build(FarmIcon.Heart, row.transform, 170f, T.strawberry);
            FarmUi.Place(heart, new Vector2(0f, 0.5f), new Vector2(150f, 20f), heart.sizeDelta);
            heart.gameObject.AddComponent<UiFloat>().bob = 6f;
            var title = FarmUi.Text(row.transform, "Title", "Extra Life", T.heading, T.ink, true, TextAlignmentOptions.Left);
            FarmUi.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(280f, -28f), new Vector2(460f, 70f), new Vector2(0f, 1f));
            // the lives line ends above the Buy button (which takes the bottom 140 of the row)
            livesLine = FarmUi.Text(row.transform, "Lives", "", T.body, T.inkSoft, false, TextAlignmentOptions.TopLeft);
            FarmUi.Place(livesLine.rectTransform, new Vector2(0f, 1f), new Vector2(280f, -98f), new Vector2(460f, 86f), new Vector2(0f, 1f));

            buy = FarmUi.Button(row.transform, "Buy", null, ButtonStyle.Sun, 300f, 110f);
            FarmUi.Place((RectTransform)buy.transform, new Vector2(1f, 0f), new Vector2(-180f, 30f), new Vector2(300f, 110f), new Vector2(0.5f, 0f));
            var coinIcon = FarmIcons.Build(FarmIcon.Coin, buy.face, 64f, Color.white);
            FarmUi.Place(coinIcon, new Vector2(0f, 0.5f), new Vector2(60f, 5f), coinIcon.sizeDelta);
            priceText = FarmUi.Text(buy.face, "Price", "100", T.heading, T.ink);
            FarmUi.Stretch(priceText.rectTransform, 90f, 0f, 20f, 8f);
            buy.cue = Cue.MetaCoin;
            buy.onClick.AddListener(Buy);
            buy.onLocked.AddListener(() => Root.Toasts.Show(LockReason(), FarmIcon.Coin));

            var note = Reveal(FarmUi.Text(card, "Note", "Win a level to earn coins - and a life back!", T.body, T.inkSoft, false), 15);
            FarmUi.Place(note.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(760f, 90f));

            var done = FarmUi.Button(card, "Done", "Done", ButtonStyle.Secondary, 400f, 130f);
            FarmUi.Place((RectTransform)done.transform, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(400f, 130f));
            done.onClick.AddListener(Back);
            Reveal(done, 20);
        }

        /// <summary>The economy's life item (id 0), or null before the economy has loaded.</summary>
        static FruitBlast.Player.EconomyManager.InventoryItem Item()
        {
            var items = FruitBlast.Player.EconomyManager.Items;
            return items != null && items.TryGetValue(LifeItem, out var item) ? item : null;
        }

        static int Price => Item() != null ? Item().price : 100;

        string LockReason()
        {
            var player = FruitBlast.Player.Player.Instance;
            if (player == null) return "The farm stand is closed.";
            if (player.Hearts() >= FruitBlast.Player.PlayerInfo.MAX_HEARTS) return "Your lives are already full!";
            return $"You need {Price} coins. Win levels to earn more!";
        }

        protected override void OnOpening() => Refresh();

        void Refresh()
        {
            var player = FruitBlast.Player.Player.Instance;
            if (player == null) return;
            coinsLabel.text = MegaUtils.AddCommasToNumber(player.Coins());
            int hearts = player.Hearts();
            int price = Price;
            priceText.text = price.ToString();
            if (hearts >= FruitBlast.Player.PlayerInfo.MAX_HEARTS) livesLine.text = $"Lives full ({hearts}/{FruitBlast.Player.PlayerInfo.MAX_HEARTS})";
            else
            {
                int secs = Mathf.Max(0, Mathf.CeilToInt(player.TimeTillNextHeart()));
                livesLine.text = $"{hearts}/{FruitBlast.Player.PlayerInfo.MAX_HEARTS} lives\nNext free one in {secs / 60:00}:{secs % 60:00}";
            }
            buy.locked = hearts >= FruitBlast.Player.PlayerInfo.MAX_HEARTS || player.Coins() < price;
        }

        float refresh;

        void Update()
        {
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f) return;
            refresh = 0.5f;
            Refresh();
        }

        void Buy()
        {
            var entry = Item();
            var player = FruitBlast.Player.Player.Instance;
            if (entry == null || player == null) return;
            int before = entry.item.value;
            entry.Buy();
            if (entry.item.value > before && entry.CanUse())
            {
                entry.Use();
                Sfx.Play(Cue.MetaReward);
                Root.Toasts.Show("+1 life!", FarmIcon.Heart);
            }
            Refresh();
        }
    }

    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Celebrates finishing an area: stars earned there, the next area and the friend who joins.</summary>
    [AddComponentMenu("")]
    public sealed class AreaCompletePopup : FarmPopup
    {
        protected override Vector2 CardSize => new Vector2(920f, 1280f);
        protected override string OpenCue => Cue.MetaAreaUnlock;

        int finished;
        TextMeshProUGUI summary, nextName, friendLine;
        CharacterView friend;
        readonly SDFStar[] stars = new SDFStar[3];
        FarmLabel brandLabel;
        Coroutine flip;

        public void Show(int finishedArea)
        {
            finished = finishedArea;
            Open();
        }

        protected override void BuildContent(RectTransform card)
        {
            BuildFrame(card, "Area Complete!", T.sunflowerDark, false);
            float shift = 0f;
            if (T.IsStand)
            {
                brandLabel = FarmUi.CrateLabel(card, "Brand", "Clover Meadow", T.citrus, 620f, 150f);
                FarmUi.Place((RectTransform)brandLabel.transform.parent, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(620f, 135f));
                Reveal(brandLabel.transform.parent, 3);
                shift = -150f;
            }
            summary = Reveal(FarmUi.Text(card, "Summary", "", T.heading, T.ink), 5);
            FarmUi.Place(summary.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f + shift), new Vector2(820f, 140f));
            for (int i = 0; i < 3; i++)
            {
                stars[i] = FarmUi.Star(card, "Star", i == 1 ? 150f : 120f, true);
                FarmUi.Place(stars[i].rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 170f, (i == 1 ? -330f : -315f) + (T.IsStand ? -130f : 0f)), stars[i].rectTransform.sizeDelta);
                Reveal(stars[i], 6 + i);
            }
            var well = FarmUi.Well(card, "Next", T.butter);
            FarmUi.Place(well.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, T.IsStand ? -560f : -440f), new Vector2(820f, 460f), new Vector2(0.5f, 1f));
            Reveal(well, 10);
            var eyebrow = FarmUi.Eyebrow(well.transform, "Next stop");
            FarmUi.Place(eyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(700f, 40f));
            nextName = FarmUi.Text(well.transform, "Name", "", T.title, T.ink);
            FarmUi.Place(nextName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(780f, 80f));
            friend = CharacterView.Create(well.transform, "Friend", 250f, CharacterView.Framing.Full, true);
            FarmUi.Place(friend.rectTransform, new Vector2(0f, 0f), new Vector2(190f, 20f), new Vector2(250f, 250f), new Vector2(0.5f, 0f));
            friendLine = FarmUi.Text(well.transform, "Friend Line", "", T.body + 2f, T.ink, false, TextAlignmentOptions.Left);
            FarmUi.Place(friendLine.rectTransform, new Vector2(0f, 0f), new Vector2(340f, 40f), new Vector2(440f, 220f), new Vector2(0f, 0f));

            var go = FarmUi.Button(card, "Go", "Let's go!", ButtonStyle.Primary, 520f, 150f);
            FarmUi.Place((RectTransform)go.transform, new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(520f, 150f));
            go.idleBreath = 0.03f;
            go.onClick.AddListener(Back);
            Reveal(go, 20);
        }

        protected override void OnOpening()
        {
            var stats = FarmProgress.StatsFor(finished);
            if (brandLabel != null)
            {
                var brand = FarmBrands.For(finished);
                var bar = brandLabel.transform.parent.GetComponent<SDFRectangle>();
                bar.rectTransform.localScale = Vector3.one;
                var f = bar.Fill; f.color = brand.ground; f.useTexture = false; bar.Fill = f;
                FarmUi.Outline(bar, brand.accent, 5f);
                brandLabel.text = brand.name;
                brandLabel.color = brand.title;
            }
            summary.text = $"You finished <b>{FarmProgress.AreaName(finished)}</b>\nwith {stats.stars} of {stats.maxStars} stars!";
            float share = stats.maxStars > 0 ? stats.stars / (float)stats.maxStars : 0f;
            FarmUi.SetStarFilled(stars[0], share > 0f);
            FarmUi.SetStarFilled(stars[1], share >= 0.6f);
            FarmUi.SetStarFilled(stars[2], share >= 0.9f);
            int next = Mathf.Min(finished + 1, FarmProgress.AreaCount - 1);
            nextName.text = FarmProgress.AreaName(next);
            var joiner = CharacterRoster.HostOf(next);
            bool isNewFriend = joiner.unlockArea == next;
            friend.Show(joiner);
            friendLine.text = isNewFriend
                ? $"<b>{joiner.name}</b> joins your farm!\n<i>\"{joiner.catchphrase}\"</i>"
                : $"<b>{joiner.ShortName}</b> is waiting for you there!";
        }

        protected override void OnOpened()
        {
            friend.React(CharacterMood.Cheer);
            Sfx.Play(Cue.CharCheer);
            if (brandLabel != null)
            {
                if (flip != null) StopCoroutine(flip);
                flip = StartCoroutine(FlipLabel());
            }
        }

        /// <summary>
        /// The finished area's crate label turns over to show its cardboard back ("next stop..."),
        /// then turns again to show the next area's label.
        /// </summary>
        System.Collections.IEnumerator FlipLabel()
        {
            var bar = (SDFRectangle)brandLabel.transform.parent.GetComponent<SDFRectangle>();
            var rt = bar.rectTransform;
            int next = Mathf.Min(finished + 1, FarmProgress.AreaCount - 1);
            yield return new WaitForSecondsRealtime(0.9f);
            for (int side = 0; side < 2; side++)
            {
                Sfx.Play(Cue.UiStickerPeel);
                yield return Turn(rt, 1f, 0f);
                if (side == 0)
                {
                    var f = bar.Fill; f.color = T.kraft; bar.Fill = f;
                    FarmUi.Grain(bar, T.kraftTexture, T.kraftGrain);
                    FarmUi.Outline(bar, FarmTheme.Alpha(T.inkDark, 0.4f), 3f);
                    brandLabel.text = "next stop...";
                    brandLabel.color = T.inkDark;
                }
                else
                {
                    var brand = FarmBrands.For(next);
                    var f = bar.Fill; f.color = brand.ground; f.useTexture = false; bar.Fill = f;
                    FarmUi.Outline(bar, brand.accent, 5f);
                    brandLabel.text = brand.name;
                    brandLabel.color = brand.title;
                    if (brandLabel.shadow != null) brandLabel.shadow.color = FarmTheme.Alpha(brand.accent, 0.95f);
                }
                yield return Turn(rt, 0f, 1f);
                yield return new WaitForSecondsRealtime(side == 0 ? 0.55f : 0f);
            }
            Sfx.Play(Cue.UiPaperIn);
            UiSwing.KickAll(80f);
            flip = null;
        }

        static System.Collections.IEnumerator Turn(RectTransform rt, float from, float to)
        {
            float t = 0f;
            while (t < 0.18f)
            {
                t += FarmMotion.Delta;
                float k = FarmMotion.InOutSine(t / 0.18f);
                rt.localScale = new Vector3(Mathf.Lerp(from, to, k), 1f, 1f);
                yield return null;
            }
            rt.localScale = new Vector3(to, 1f, 1f);
        }

        public override void Back()
        {
            Close(() =>
            {
                if (Root == null) return;
                FarmPrefs.LastArea = Mathf.Min(finished + 1, FarmProgress.AreaCount - 1);
                Root.Map.Show();
            });
        }
    }
}
