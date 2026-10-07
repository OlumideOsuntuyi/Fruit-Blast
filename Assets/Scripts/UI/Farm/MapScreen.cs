using System.Collections;
using System.Collections.Generic;

using FruitBlast.Audio;
using FruitBlast.Backdrops;
using FruitBlast.Characters;

using LostOasis.SDF;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// The saga map. One area (20 levels) at a time on a winding path over that area's backdrop art;
    /// arrows or a sideways swipe change area. Completed levels show their stars, the next level
    /// pulses with the player's farm friend standing beside it, hard levels and finales are marked,
    /// and each node carries a badge for its mode. The header shows the area's name and progress
    /// (levels cleared, stars), the top bar lives / coins / stars, and the bottom bar Friends,
    /// Play and the Farm Stand.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class MapScreen : MonoBehaviour
    {
        const float NodeSpacing = 230f, NodeSize = 150f, PathSwing = 280f, BottomPad = 320f, TopPad = 300f;

        static FarmTheme T => FarmTheme.Active;

        FarmUiRoot root;
        CanvasGroup group;
        int area = -1;
        bool built;

        // backdrop
        SDFRectangle sky;
        Image far, ground, grass, propA, propB, sun;
        RectTransform clouds;
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        BackdropTheme spritesFor = BackdropTheme.Auto;
        RectTransform spinner, scenery;
        UiFloat propBFloat;

        // header & bars
        FarmLabel areaName, heartsValue, coinsValue, starsValue, playLabel;
        TextMeshProUGUI areaEyebrow, heartsTimer, progressText, starsText;
        FarmMeter progress;
        UiPunch heartsPunch, coinsPunch;
        FarmButton prevArea, nextArea, play;
        SDFRectangle signLabel;      // Fruit Stand: the area's crate label
        FruitBlast.UI.Liquid.LiquidGraphic areaJar;   // Fruit Stand: fills with the area's stars
        RectTransform signRoot;

        // path
        ScrollRect scroll;
        RectTransform content, pathGroup;
        CanvasGroup pathFade;
        RectTransform lockedCard;
        TextMeshProUGUI lockedText;
        CharacterView companion;
        CharacterView host;
        RectTransform hostBubble;
        TextMeshProUGUI hostBubbleText;
        readonly List<RectTransform> nodes = new List<RectTransform>();

        Vector2 pressPos;
        bool pressing;
        float hostBubbleUntil;
        Coroutine switching;

        public int Area => area;

        public void Build(FarmUiRoot owner)
        {
            root = owner;
            group = FarmUi.Group(this);
            var rt = (RectTransform)transform;
            BuildBackdrop(rt);
            BuildPath(rt);
            BuildTopBar(rt);
            BuildHeader(rt);
            BuildBottomBar(rt);
            built = true;
            gameObject.SetActive(false);
        }

        // ── Build ─────────────────────────────────────────────────────────────

        void BuildBackdrop(RectTransform rt)
        {
            var bg = FarmUi.Rect(rt, "Backdrop");
            FarmUi.Stretch(bg, -300f, -400f, -300f, -400f);
            sky = FarmUi.Round(bg, "Sky", Color.white, 0f);
            FarmUi.Stretch(sky.rectTransform);

            sun = MakeImage(bg, "Sun", new Vector2(0.82f, 0.86f), new Vector2(300f, 300f));
            clouds = FarmUi.Rect(bg, "Clouds");
            FarmUi.Stretch(clouds);
            for (int i = 0; i < 4; i++)
            {
                var c = MakeImage(clouds, "Cloud", new Vector2(0.15f + i * 0.26f, 0.72f + (i % 2) * 0.08f), new Vector2(360f, 180f));
                c.gameObject.AddComponent<UiFloat>().bob = 8f + i * 3f;
            }
            // the land is laid out from the bottom of the screen up (see LayoutScenery), so it
            // meets up on every aspect ratio instead of floating at a percentage of the sky
            scenery = FarmUi.Rect(rt, "Scenery");
            FarmUi.Stretch(scenery);
            far = MakeImage(scenery, "Far", new Vector2(0.5f, 0f), new Vector2(1680f, 700f));
            propB = MakeImage(scenery, "Prop B", new Vector2(0.82f, 0f), new Vector2(200f, 260f));
            propBFloat = propB.gameObject.AddComponent<UiFloat>();
            propBFloat.bob = 14f;
            ground = MakeImage(scenery, "Ground", new Vector2(0.5f, 0f), new Vector2(1680f, 620f));
            propA = MakeImage(scenery, "Prop A", new Vector2(0.14f, 0f), new Vector2(240f, 340f));
            spinner = FarmUi.Rect(propA.transform, "Blades");
            FarmUi.Place(spinner, new Vector2(0.5f, 0.78f), Vector2.zero, new Vector2(260f, 260f));
            spinner.gameObject.AddComponent<Image>().raycastTarget = false;
            grass = MakeImage(scenery, "Grass", new Vector2(0.5f, 0f), new Vector2(1680f, 260f));
            foreach (var img in new[] { far, ground, grass, propA, propB })
            {
                img.rectTransform.pivot = new Vector2(0.5f, 0f);
                img.preserveAspect = false;
            }
        }

        /// <summary>Lets a friend be tapped and rubbed (Fruit Stand).</summary>
        internal static void MakePettable(CharacterView view)
        {
            if (!FarmTheme.Active.IsStand || view == null) return;
            var g = view.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            else view.gameObject.AddComponent<UiHitArea>();
            view.gameObject.AddComponent<UiPet>().view = view;
        }

        static Image MakeImage(Transform parent, string name, Vector2 anchor, Vector2 size)
        {
            var r = FarmUi.Rect(parent, name);
            FarmUi.Place(r, anchor, Vector2.zero, size);
            var img = r.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }

        void BuildPath(RectTransform rt)
        {
            var viewport = FarmUi.Rect(rt, "Path");
            FarmUi.Stretch(viewport, 0f, 520f, 0f, 250f);
            viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 60);
            viewport.gameObject.AddComponent<UiHitArea>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.12f;
            scroll.decelerationRate = 0.12f;
            scroll.scrollSensitivity = 40f;
            scroll.viewport = viewport;

            content = FarmUi.Rect(viewport, "Content");
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(1f, 0f);
            content.pivot = new Vector2(0.5f, 0f);
            content.sizeDelta = new Vector2(0f, BottomPad + TopPad + NodeSpacing * (FarmProgress.AreaSize - 1));
            scroll.content = content;

            pathGroup = FarmUi.Rect(content, "Nodes");
            FarmUi.Stretch(pathGroup);
            pathFade = FarmUi.Group(pathGroup);

            companion = CharacterView.Create(content, "Companion", 250f, CharacterView.Framing.Full, true);
            companion.rectTransform.pivot = new Vector2(0.5f, 0f);
            MakePettable(companion);

            // the area's host peeks in from the top right with a greeting
            host = CharacterView.Create(rt, "Host", 210f, CharacterView.Framing.Portrait, false);
            FarmUi.Place(host.rectTransform, new Vector2(1f, 1f), new Vector2(-120f, -640f), new Vector2(170f, 170f));
            var frame = FarmUi.Circle(host.transform, "Frame", FarmTheme.Alpha(Color.white, 0f), 178f);
            FarmUi.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(178f, 178f));
            FarmUi.Outline(frame, T.outline, 7f);
            host.gameObject.AddComponent<UiFloat>().bob = 6f;
            hostBubbleText = FarmUi.Bubble(rt, "Host Bubble", 560f, 150f, out hostBubble);
            FarmUi.Place(hostBubble, new Vector2(1f, 1f), new Vector2(-230f, -600f), new Vector2(560f, 150f), new Vector2(1f, 0.5f));
            hostBubbleText.fontSize = T.label + 4f;
            hostBubble.gameObject.SetActive(false);

            lockedCard = FarmUi.Card(rt, "Locked").rectTransform;
            FarmUi.Place(lockedCard, new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(760f, 420f));
            var lockIcon = FarmIcons.Build(FarmIcon.Lock, lockedCard, 130f, T.woodDark);
            FarmUi.Place(lockIcon, new Vector2(0.5f, 1f), new Vector2(0f, -100f), lockIcon.sizeDelta);
            lockedText = FarmUi.Text(lockedCard, "Text", "", T.body + 4f, T.ink, false);
            FarmUi.Stretch(lockedText.rectTransform, 50f, 180f, 50f, 40f);
            lockedCard.gameObject.SetActive(false);
        }

        void BuildTopBar(RectTransform rt)
        {
            var bar = FarmUi.Rect(rt, "Top Bar");
            FarmUi.Band(bar, 1f, 110f, 26f, 30f);
            if (T.IsStand) FarmUi.Twine(bar, new Vector2(-40f, 30f), new Vector2(800f, 36f), 16f);

            heartsValue = FarmUi.Chip(bar, "Lives", FarmIcon.Heart, T.strawberry, 210f, out var hearts);
            FarmUi.Place(hearts, new Vector2(0f, 0.5f), new Vector2(105f, 0f), hearts.sizeDelta);
            heartsTimer = FarmUi.Text(hearts, "Timer", "", T.caption, T.inkSoft);
            FarmUi.Place(heartsTimer.rectTransform, new Vector2(0.5f, 0f), new Vector2(20f, -26f), new Vector2(200f, 40f));
            heartsPunch = hearts.gameObject.AddComponent<UiPunch>();
            var heartsTap = hearts.gameObject.AddComponent<Button>();
            heartsTap.transition = Selectable.Transition.None;
            var heartsShape = hearts.GetComponentInChildren<SDFRectangle>();
            if (heartsShape != null) heartsShape.raycastTarget = true;
            heartsTap.onClick.AddListener(() => { Sfx.Play(Cue.UiTap); root.Shop.Open(); });

            coinsValue = FarmUi.Chip(bar, "Coins", FarmIcon.Coin, Color.white, 240f, out var coins);
            FarmUi.Place(coins, new Vector2(0f, 0.5f), new Vector2(368f, 0f), coins.sizeDelta);
            coinsPunch = coins.gameObject.AddComponent<UiPunch>();

            starsValue = FarmUi.Chip(bar, "Stars", FarmIcon.Star, Color.white, 220f, out var stars);
            FarmUi.Place(stars, new Vector2(0f, 0.5f), new Vector2(632f, 0f), stars.sizeDelta);

            var gear = FarmUi.IconButton(bar, "Settings", FarmIcon.Gear, ButtonStyle.Cream, 104f, T.woodDark);
            FarmUi.Place((RectTransform)gear.transform, new Vector2(1f, 0.5f), new Vector2(-52f, 0f), new Vector2(104f, 104f));
            gear.onClick.AddListener(() => root.Settings.Open());
        }

        void BuildHeader(RectTransform rt)
        {
            var header = FarmUi.Rect(rt, "Area Header");
            FarmUi.Band(header, 1f, 330f, 170f, 0f);

            SDFRectangle plank;
            if (T.IsStand)
            {
                // the area is its crate label: brand ground, border, printed rule and motif
                plank = FarmUi.Round(header, "Sign", T.crateBlue, 16f);
                FarmUi.Place(plank.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(680f, 190f), new Vector2(0.5f, 1f));
                FarmUi.Outline(plank, T.sunInk, 6f);
                FarmUi.Print(plank);
                FarmUi.Rule(plank, T.citrus, 15f, 3f);
                FarmUi.Wobble(plank, 1.4f);
                FarmUi.Shadow(plank, FarmTheme.Alpha(T.inkDark, 0.35f), new Vector2(5f, -9f), 5f);
                signLabel = plank;
                signRoot = plank.rectTransform;
                areaEyebrow = FarmUi.Eyebrow(plank.transform, "Area 1", FarmTheme.Alpha(T.labelPaper, 0.85f));
                FarmUi.Place(areaEyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(620f, 40f));
                areaName = FarmUi.Label(plank.transform, "Name", "Clover Meadow", T.title, T.labelPaper, FarmTheme.Alpha(T.citrus, 0.95f), true, TextAlignmentOptions.Center, 5f);
                if (areaName.shadow != null) areaName.shadow.rectTransform.anchoredPosition = new Vector2(4f, -5f);
                FarmUi.Stretch(areaName.rectTransform, 60f, 62f, 60f, 18f);
                FarmUi.Tilt(plank.transform, 1.2f);
                // peel the label sideways to turn to the next (or previous) area
                plank.raycastTarget = true;
                var peel = plank.gameObject.AddComponent<UiPeel>();
                peel.target = plank.rectTransform;
                peel.onPeeled = dir => SwitchArea(area + dir);
            }
            else
            {
                plank = FarmUi.Plank(header, "Sign");
                FarmUi.Place(plank.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(660f, 176f), new Vector2(0.5f, 1f));
                plank.gameObject.AddComponent<UiFloat>().bob = 3f;
                areaEyebrow = FarmUi.Eyebrow(plank.transform, "Area 1", FarmTheme.Light(T.butter, 0.3f));
                FarmUi.Place(areaEyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(600f, 40f));
                areaName = FarmUi.Label(plank.transform, "Name", "Clover Meadow", T.title, Color.white, FarmTheme.Alpha(T.woodDark, 0.9f));
                FarmUi.Stretch(areaName.rectTransform, 60f, 58f, 60f, 16f);
            }

            prevArea = FarmUi.IconButton(header, "Previous Area", FarmIcon.Left, ButtonStyle.Cream, 110f, T.woodDark);
            FarmUi.Place((RectTransform)prevArea.transform, new Vector2(0.5f, 1f), new Vector2(-420f, -98f), new Vector2(110f, 110f));
            prevArea.cue = Cue.UiTab;
            prevArea.onClick.AddListener(() => SwitchArea(area - 1));
            nextArea = FarmUi.IconButton(header, "Next Area", FarmIcon.Right, ButtonStyle.Cream, 110f, T.woodDark);
            FarmUi.Place((RectTransform)nextArea.transform, new Vector2(0.5f, 1f), new Vector2(420f, -98f), new Vector2(110f, 110f));
            nextArea.cue = Cue.UiTab;
            nextArea.onClick.AddListener(() => SwitchArea(area + 1));

            SDFRectangle progressRow;
            if (T.IsStand)
            {
                progressRow = FarmUi.Sheet(header, "Progress", T.kraft, 12f, true);
                FarmUi.Place(progressRow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -212f), new Vector2(760f, 88f), new Vector2(0.5f, 1f));
            }
            else
            {
                progressRow = FarmUi.Round(header, "Progress", FarmTheme.Alpha(T.cream, 0.92f), 36f);
                FarmUi.Place(progressRow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -212f), new Vector2(760f, 88f), new Vector2(0.5f, 1f));
                FarmUi.Outline(progressRow, T.outline, 5f);
                FarmUi.Shadow(progressRow, T.shadow, new Vector2(0f, -6f), 8f);
            }
            progress = FarmUi.Meter(progressRow.transform, "Levels", T.meadow, 40f);
            FarmUi.Place((RectTransform)progress.transform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(380f, 40f), new Vector2(0f, 0.5f));
            progressText = FarmUi.Text(progressRow.transform, "Levels Text", "0/20", T.label, T.ink);
            FarmUi.Place(progressText.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f + 190f, 0f), new Vector2(380f, 60f));
            var star = FarmUi.Star(progressRow.transform, "Star", 58f, true);
            FarmUi.Place(star.rectTransform, new Vector2(1f, 0.5f), new Vector2(-250f, 2f), new Vector2(58f, 58f));
            starsText = FarmUi.Text(progressRow.transform, "Stars Text", "0/60", T.heading * 0.8f, T.ink, true, TextAlignmentOptions.Left);
            FarmUi.Place(starsText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-115f, 0f), new Vector2(200f, 70f));
            if (T.IsStand)
            {
                var brand = FarmBrands.Current;
                areaJar = FarmUi.Jar(progressRow.transform, "Area Jar", new Vector2(64f, 96f), brand.juiceSurface, brand.juiceDeep, brand);
                FarmUi.Place((RectTransform)areaJar.transform.parent, new Vector2(1f, 0.5f), new Vector2(56f, 4f), new Vector2(64f, 96f));
            }
        }

        void BuildBottomBar(RectTransform rt)
        {
            var bar = FarmUi.Rect(rt, "Bottom Bar");
            FarmUi.Band(bar, 0f, 190f, 34f, 30f);

            var friends = FarmUi.IconButton(bar, "Friends", FarmIcon.Paw, ButtonStyle.Sky, 150f, Color.white);
            FarmUi.Place((RectTransform)friends.transform, new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(150f, 150f));
            friends.onClick.AddListener(() => root.Friends.Open());

            play = FarmUi.Button(bar, "Play", "Play", ButtonStyle.Primary, 560f, 150f);
            FarmUi.Place((RectTransform)play.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 150f));
            play.idleBreath = 0.025f;
            playLabel = play.label;
            play.onClick.AddListener(() => root.OpenLevel(PlayTarget()));

            var shop = FarmUi.IconButton(bar, "Shop", FarmIcon.Basket, ButtonStyle.Sun, 150f, T.woodDark);
            FarmUi.Place((RectTransform)shop.transform, new Vector2(1f, 0.5f), new Vector2(-80f, 0f), new Vector2(150f, 150f));
            shop.onClick.AddListener(() => root.Shop.Open());
        }

        // ── Show / refresh ────────────────────────────────────────────────────

        public void Show()
        {
            if (!built) return;
            gameObject.SetActive(true);
            int target = FarmPrefs.LastArea >= 0 ? FarmPrefs.LastArea : FarmProgress.CurrentArea;
            // after progress, jump to where the player is now
            if (FarmProgress.CurrentArea > target && FarmProgress.IsAreaUnlocked(FarmProgress.CurrentArea)) target = FarmProgress.CurrentArea;
            SetArea(Mathf.Clamp(target, 0, FarmProgress.AreaCount - 1), true);
            group.alpha = 1f;
        }

        public void Hide()
        {
            if (!built) return;
            gameObject.SetActive(false);
        }

        /// <summary>The level the Play button opens: the next unbeaten one in the area shown, else the frontier.</summary>
        int PlayTarget() => area == FarmProgress.CurrentArea || !FarmProgress.IsAreaUnlocked(area)
            ? FarmProgress.CurrentLevel
            : Mathf.Min(FarmProgress.LastLevel(area), NextInArea(area));

        static int NextInArea(int a)
        {
            int first = FarmProgress.FirstLevel(a);
            for (int i = 0; i < FarmProgress.LevelsIn(a); i++)
                if (!FarmProgress.IsCompleted(first + i)) return first + i;
            return first;
        }

        void SwitchArea(int to)
        {
            if (to < 0 || to >= FarmProgress.AreaCount || to == area) return;
            if (switching != null) StopCoroutine(switching);
            switching = StartCoroutine(SwitchRoutine(to));
        }

        IEnumerator SwitchRoutine(int to)
        {
            int dir = to > area ? 1 : -1;
            Sfx.Play(Cue.MetaMapTravel);
            bool flip = signRoot != null && !T.MotionReduced;
            if (flip) Sfx.Play(Cue.UiStickerPeel);
            float t = 0f;
            while (t < 0.16f)
            {
                t += FarmMotion.Delta;
                float k = FarmMotion.InCubic(t / 0.16f);
                pathFade.alpha = 1f - k;
                pathGroup.anchoredPosition = new Vector2(-dir * 240f * k, 0f);
                if (flip) signRoot.localScale = new Vector3(1f - k, 1f + 0.06f * k, 1f);   // the label turns edge-on
                yield return null;
            }
            SetArea(to, false);
            t = 0f;
            while (t < 0.3f)
            {
                t += FarmMotion.Delta;
                float k = FarmMotion.OutBack(t / 0.3f, 1.4f);
                pathFade.alpha = Mathf.Clamp01(t / 0.2f);
                pathGroup.anchoredPosition = new Vector2(dir * 240f * (1f - k), 0f);
                if (flip) signRoot.localScale = new Vector3(k, 1f + 0.06f * (1f - Mathf.Clamp01(k)), 1f);
                yield return null;
            }
            if (signRoot != null) signRoot.localScale = Vector3.one;
            pathFade.alpha = 1f;
            pathGroup.anchoredPosition = Vector2.zero;
            switching = null;
        }

        void SetArea(int to, bool instant)
        {
            area = to;
            FarmPrefs.LastArea = to;
            var theme = FarmProgress.ThemeOf(to);
            ApplyBackdrop(theme);

            var stats = FarmProgress.StatsFor(to);
            areaEyebrow.text = $"AREA {to + 1}  ·  {FarmProgress.ThemeName(theme).ToUpperInvariant()}";
            if (signLabel != null)
            {
                var brand = FarmBrands.For(to);
                signLabel.color = Color.white;
                var f = signLabel.Fill;
                f.color = brand.ground;
                signLabel.Fill = f;
                FarmUi.Outline(signLabel, brand.accent, 6f);
                FarmUi.BrandPrint(signLabel, brand, FarmTheme.Alpha(brand.accent, 0.14f), 1f, 30f);
                areaEyebrow.text = brand.line.ToUpperInvariant();
                if (areaName.shadow != null) areaName.shadow.color = FarmTheme.Alpha(brand.accent, 0.95f);
                areaName.color = brand.title;
            }
            areaName.text = FarmProgress.AreaName(to);
            progress.Set(stats.Fraction, instant);
            if (areaJar != null)
            {
                var jb = FarmBrands.For(to);
                areaJar.SetColours(jb.juiceSurface, jb.juiceDeep);
                float starShare = stats.maxStars > 0 ? stats.stars / (float)stats.maxStars : 0f;
                if (instant) areaJar.Snap(starShare * 0.92f); else areaJar.Fill = starShare * 0.92f;
            }
            progressText.text = $"{stats.completed}/{stats.levels} levels";
            starsText.text = $"{stats.stars}/{stats.maxStars}";
            prevArea.gameObject.SetActive(to > 0);
            nextArea.gameObject.SetActive(to < FarmProgress.AreaCount - 1);

            bool unlocked = FarmProgress.IsAreaUnlocked(to);
            lockedCard.gameObject.SetActive(!unlocked);
            if (!unlocked)
                lockedText.text = $"<b>{FarmProgress.AreaName(to)}</b> opens when you finish\n{FarmProgress.AreaName(Mathf.Max(0, to - 1))}.";

            BuildNodes(to);
            var h = CharacterRoster.HostOf(to);
            host.Show(h);
            if (unlocked) Say(h, h.catchphrase);
            else hostBubble.gameObject.SetActive(false);
            RefreshBars();
        }

        void Say(FarmCharacter who, string line)
        {
            hostBubbleText.text = $"<b>{who.ShortName}:</b> {line}";
            hostBubble.gameObject.SetActive(true);
            hostBubbleUntil = Time.unscaledTime + 3.5f;
            host.React(CharacterMood.Talk);
        }

        void ApplyBackdrop(BackdropTheme theme)
        {
            Color top, bottom;
            switch (theme)
            {
                case BackdropTheme.Beach: top = FarmTheme.Hex("5EC6F2"); bottom = FarmTheme.Hex("FFF0C4"); break;
                case BackdropTheme.Orchard: top = FarmTheme.Hex("9ED9EE"); bottom = FarmTheme.Hex("E3F5C8"); break;
                case BackdropTheme.Sunset: top = FarmTheme.Hex("6A5AA8"); bottom = FarmTheme.Hex("FFB47C"); break;
                default: top = FarmTheme.Hex("86CEF3"); bottom = FarmTheme.Hex("DDF4FF"); break;
            }
            FarmUi.Gradient(sky, top, bottom);

            if (spritesFor != theme)
            {
                spritesFor = theme;
                sprites.Clear();
                string atlas = theme == BackdropTheme.Auto ? "Farm" : theme.ToString();
                foreach (var s in Resources.LoadAll<Sprite>(FruitBackdrop.Folder + atlas)) sprites[s.name] = s;
                foreach (var s in Resources.LoadAll<Sprite>(FruitBackdrop.Folder + "Common")) sprites[s.name] = s;
                var cloudSprites = Resources.LoadAll<Sprite>(FruitBackdrop.Folder + "Clouds");
                for (int i = 0; i < clouds.childCount; i++)
                {
                    var img = clouds.GetChild(i).GetComponent<Image>();
                    img.sprite = cloudSprites.Length > 0 ? cloudSprites[i % cloudSprites.Length] : null;
                    img.enabled = img.sprite != null;
                    img.color = theme == BackdropTheme.Sunset ? new Color(1f, 0.85f, 0.9f, 0.9f) : new Color(1f, 1f, 1f, 0.95f);
                }
            }
            Set(far, "far");
            Set(ground, "ground");
            Set(grass, "grass");
            Set(sun, theme == BackdropTheme.Sunset ? "moon" : "sun");
            if (sun.sprite == null) Set(sun, "sun");
            switch (theme)
            {
                case BackdropTheme.Beach: Set(propA, "umbrella"); Set(propB, "boat"); break;
                case BackdropTheme.Orchard: Set(propA, "canopy"); Set(propB, "butterfly_a"); break;
                case BackdropTheme.Sunset: Set(propA, "lighthouse"); Set(propB, "lantern"); break;
                default: Set(propA, "windmill"); Set(propB, "balloon"); break;
            }
            var blades = spinner.GetComponent<Image>();
            blades.sprite = theme is BackdropTheme.Farm or BackdropTheme.Auto && sprites.TryGetValue("blades", out var b) ? b : null;
            blades.enabled = blades.sprite != null;
            LayoutScenery(theme);
        }

        /// <summary>
        /// Stacks the land from the bottom of the screen: the ground (path, fence) first, the far hills
        /// tucked behind its top edge, the grass strip in front; props stand on the ground or float in
        /// the sky. Heights come from each sprite's own aspect, widths overscan the screen.
        /// </summary>
        void LayoutScenery(BackdropTheme theme)
        {
            float w = ((RectTransform)transform).rect.width;
            if (w < 1f) w = FarmUiRoot.Reference.x;

            float groundTop = Fit(ground, w * 2.1f, -90f);
            float farBottom = groundTop - Height(far, w * 2.1f) * 0.34f;
            float farTop = Fit(far, w * 2.1f, farBottom);
            Fit(grass, w * 1.4f, -30f);

            // the landmark stands on the ground; the orchard's branch hangs from the top corner instead
            var a = propA.rectTransform;
            if (theme == BackdropTheme.Orchard)
            {
                a.anchorMin = a.anchorMax = new Vector2(0f, 1f);
                a.pivot = new Vector2(0f, 1f);
                FitBox(propA, 520f, 420f);
                a.anchoredPosition = new Vector2(-40f, -140f);
            }
            else
            {
                a.anchorMin = a.anchorMax = new Vector2(0.14f, 0f);
                a.pivot = new Vector2(0.5f, 0f);
                FitBox(propA, 260f, 380f);
                a.anchoredPosition = new Vector2(0f, groundTop - 150f);
                // blades turn about the hub just under the roof, spanning ~1.7 tower widths
                float span = a.sizeDelta.x * 1.7f;
                FarmUi.Place(spinner, new Vector2(0.5f, 0.6f), Vector2.zero, new Vector2(span, span));
            }

            var bRt = propB.rectTransform;
            bRt.anchorMin = bRt.anchorMax = new Vector2(0.84f, 0f);
            FitBox(propB, theme == BackdropTheme.Beach ? 260f : 200f, 260f);
            float by = theme switch
            {
                BackdropTheme.Beach => farBottom + (farTop - farBottom) * 0.35f,   // the boat rides the sea
                BackdropTheme.Orchard => groundTop + 60f,
                _ => farTop + 180f
            };
            bRt.anchoredPosition = new Vector2(0f, by);
            propBFloat.Rebase();
        }

        /// <summary>Sizes a full-width layer by its sprite's aspect with its bottom at <paramref name="bottom"/>; returns its top.</summary>
        static float Fit(Image img, float width, float bottom)
        {
            float h = Height(img, width);
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            r.sizeDelta = new Vector2(width, h);
            r.anchoredPosition = new Vector2(0f, bottom);
            return bottom + h;
        }

        static float Height(Image img, float width)
        {
            if (img.sprite == null) return 0f;
            var rect = img.sprite.rect;
            return rect.width > 0f ? width * rect.height / rect.width : 0f;
        }

        /// <summary>Largest size with the sprite's aspect that fits in the box.</summary>
        static void FitBox(Image img, float maxW, float maxH)
        {
            if (img.sprite == null) return;
            var rect = img.sprite.rect;
            float k = Mathf.Min(maxW / rect.width, maxH / rect.height);
            img.rectTransform.sizeDelta = new Vector2(rect.width * k, rect.height * k);
        }

        void Set(Image img, string sprite)
        {
            img.sprite = sprites.TryGetValue(sprite, out var s) ? s : null;
            img.enabled = img.sprite != null;
        }

        // ── Nodes ─────────────────────────────────────────────────────────────

        static Vector2 NodePos(int i) => new Vector2(Mathf.Sin(i * 0.85f + 0.6f) * PathSwing, BottomPad + i * NodeSpacing);

        void BuildNodes(int a)
        {
            foreach (var n in nodes)
                if (n != null) Destroy(n.gameObject);
            nodes.Clear();
            for (int i = pathGroup.childCount - 1; i >= 0; i--) Destroy(pathGroup.GetChild(i).gameObject);

            int first = FarmProgress.FirstLevel(a);
            int count = FarmProgress.LevelsIn(a);
            int current = FarmProgress.CurrentLevel;
            bool areaOpen = FarmProgress.IsAreaUnlocked(a);

            // dotted path first so nodes draw over it (Fruit Stand: a running stitch)
            for (int i = 0; i < count - 1; i++)
            {
                var p0 = NodePos(i);
                var p1 = NodePos(i + 1);
                bool done = FarmProgress.IsCompleted(first + i);
                if (T.IsStand)
                {
                    var dir = (p1 - p0).normalized;
                    float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    for (int d = 1; d <= 4; d++)
                    {
                        var dash = FarmUi.Round(pathGroup, "Stitch", done ? T.labelPaper : FarmTheme.Alpha(T.labelPaper, 0.6f), FarmUi.Pill);
                        var pos = Vector2.Lerp(p0, p1, d / 5f);
                        FarmUi.Place(dash.rectTransform, new Vector2(0.5f, 0f), pos, new Vector2(30f, 10f));
                        dash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ang);
                        FarmUi.Shadow(dash, FarmTheme.Alpha(T.inkDark, done ? 0.35f : 0.18f), new Vector2(0f, -3f), 1f);
                    }
                    continue;
                }
                for (int d = 1; d <= 3; d++)
                {
                    var dot = FarmUi.Circle(pathGroup, "Dot", done ? T.cream : FarmTheme.Alpha(T.cream, 0.55f), 26f);
                    var pos = Vector2.Lerp(p0, p1, d / 4f);
                    FarmUi.Place(dot.rectTransform, new Vector2(0.5f, 0f), pos, new Vector2(26f, 26f));
                    FarmUi.Outline(dot, FarmTheme.Alpha(T.woodDark, done ? 0.6f : 0.25f), 4f);
                }
            }

            RectTransform currentNode = null;
            for (int i = 0; i < count; i++)
            {
                int level = first + i;
                var node = BuildNode(level, NodePos(i), level == current && areaOpen);
                nodes.Add(node);
                if (level == current) currentNode = node;
            }

            bool showCompanion = currentNode != null && areaOpen;
            companion.gameObject.SetActive(showCompanion);
            if (showCompanion)
            {
                companion.Show(root != null ? root.Companion : CharacterRoster.All[0]);
                var p = currentNode.anchoredPosition;
                float side = p.x > 0 ? -1f : 1f;
                FarmUi.Place(companion.rectTransform, new Vector2(0.5f, 0f), new Vector2(p.x + side * 175f, p.y - 70f), new Vector2(250f, 250f), new Vector2(0.5f, 0f));
                companion.transform.SetAsLastSibling();
            }

            // scroll so the next level sits a little below the middle
            Canvas.ForceUpdateCanvases();
            float viewH = ((RectTransform)scroll.transform).rect.height;
            float focusY = currentNode != null && areaOpen ? currentNode.anchoredPosition.y : BottomPad;
            float range = Mathf.Max(1f, content.rect.height - viewH);
            scroll.verticalNormalizedPosition = Mathf.Clamp01((focusY - viewH * 0.4f) / range);
            scroll.velocity = Vector2.zero;
        }

        RectTransform BuildNode(int level, Vector2 pos, bool isCurrent)
        {
            if (T.IsStand) return BuildLidNode(level, pos, isCurrent);
            bool unlocked = FarmProgress.IsUnlocked(level);
            int stars = FarmProgress.Stars(level);
            bool hard = FarmProgress.IsHard(level), boss = FarmProgress.IsBoss(level);
            var info = FarmProgress.Level(level);

            float size = isCurrent ? NodeSize * 1.2f : NodeSize;
            var style = !unlocked ? ButtonStyle.Wood : isCurrent ? ButtonStyle.Primary : boss ? ButtonStyle.Sun : hard ? ButtonStyle.Berry : ButtonStyle.Secondary;
            var b = FarmUi.Button(pathGroup, "Level " + (level + 1), null, style, size, size);
            var rt = (RectTransform)b.transform;
            FarmUi.Place(rt, new Vector2(0.5f, 0f), pos, new Vector2(size, size));
            if (!unlocked) b.body.color = new Color(0.85f, 0.8f, 0.75f, 1f);

            StyleColorsFor(style, out var ink, out var inkShadow);
            if (unlocked)
            {
                var num = FarmUi.Label(b.face, "Number", (level + 1).ToString(), isCurrent ? T.heading + 8f : T.heading, ink, inkShadow);
                FarmUi.Stretch(num.rectTransform, 0f, 0f, 0f, 10f);
            }
            else
            {
                var lk = FarmIcons.Build(FarmIcon.Lock, b.face, size * 0.42f, FarmTheme.Alpha(Color.white, 0.9f));
                lk.anchoredPosition = new Vector2(0f, 6f);
            }

            if (unlocked && stars > 0)
            {
                for (int s = 0; s < 3; s++)
                {
                    var st = FarmUi.Star(rt, "Star", 50f, s < stars);
                    FarmUi.Place(st.rectTransform, new Vector2(0.5f, 0f), new Vector2((s - 1) * 46f, (s == 1 ? -20f : -8f)), new Vector2(50f, 50f));
                }
            }

            if (info != null && unlocked)
            {
                var badge = FarmUi.Circle(rt, "Mode", Color.white, 58f);
                badge.color = FarmModes.Tint(info.mode);
                FarmUi.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(58f, 58f));
                FarmUi.Outline(badge, T.outline, 4f);
                var ic = FarmIcons.Build(FarmModes.Icon(info.mode), badge.transform, 34f, Color.white);
                ic.anchoredPosition = Vector2.zero;
            }
            if (boss)
            {
                var crown = FarmIcons.Build(FarmIcon.Crown, rt, 80f, T.sunflower);
                FarmUi.Place(crown, new Vector2(0.5f, 1f), new Vector2(0f, 26f), crown.sizeDelta);
            }
            else if (hard && unlocked)
            {
                var tag = FarmUi.Round(rt, "Hard", T.berry, FarmUi.Pill);
                FarmUi.Place(tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 20f), new Vector2(120f, 44f));
                FarmUi.Outline(tag, T.outline, 4f);
                var tt = FarmUi.Text(tag.transform, "Text", "HARD", T.caption, Color.white);
                FarmUi.Stretch(tt.rectTransform);
            }

            if (isCurrent)
            {
                b.idleBreath = 0.04f;
                FarmUi.Idle(b.body, 0.35f, 0.25f, 0.02f);
            }

            int captured = level;
            b.onClick.AddListener(() => root.OpenLevel(captured));
            if (!unlocked)
            {
                b.locked = true;
                b.onLocked.AddListener(() => root.Toasts.Show("Beat the level before it to open this one!", FarmIcon.Lock));
            }
            return rt;
        }

        static void StyleColorsFor(ButtonStyle style, out Color ink, out Color inkShadow) => FarmUi.StyleColors(style, out _, out ink, out inkShadow);

        /// <summary>
        /// A level as a jam-jar lid: gingham cloth in the area's colour (berry for HARD, citrus with a
        /// crown for the finale, tomato with a glow for the next level, plain kraft when locked),
        /// tied with twine, a paper disc with the number, and stars stamped underneath.
        /// </summary>
        RectTransform BuildLidNode(int level, Vector2 pos, bool isCurrent)
        {
            bool unlocked = FarmProgress.IsUnlocked(level);
            int stars = FarmProgress.Stars(level);
            bool hard = FarmProgress.IsHard(level), boss = FarmProgress.IsBoss(level);
            var info = FarmProgress.Level(level);
            var brand = FarmBrands.For(FarmProgress.AreaOf(level));
            float size = isCurrent ? NodeSize * 1.22f : NodeSize;

            var root = FarmUi.Rect(pathGroup, "Level " + (level + 1));
            FarmUi.Place(root, new Vector2(0.5f, 0f), pos, new Vector2(size, size));
            var hit = root.gameObject.AddComponent<UiHitArea>();
            var face = FarmUi.Rect(root, "Face");
            FarmUi.Stretch(face);

            if (isCurrent)
            {
                var glow = FarmUi.Circle(face, "Glow", FarmTheme.Alpha(T.sunInk, 0.45f), size * 1.28f);
                FarmUi.Place(glow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 1.28f, size * 1.28f));
                FarmUi.Idle(glow, 0.2f, 0.35f, 0.05f);
            }
            Color cloth = !unlocked ? T.kraft : isCurrent ? T.tomato : boss ? T.citrus : hard ? T.berry : brand.cloth;
            var lid = FarmUi.Circle(face, "Lid", Color.white, size);
            FarmUi.Place(lid.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            if (unlocked) FarmUi.BrandPrint(lid, new AreaBrand(brand.area, brand.name, brand.line, brand.ground, brand.accent, brand.title, brand.ink, cloth, brand.stamp, brand.juiceSurface, brand.juiceDeep, BrandPattern.Gingham, brand.flavour),
                                            FarmTheme.Alpha(cloth, 0.9f), 1f, size * 0.14f);
            else FarmUi.Grain(lid, T.kraftTexture, T.kraftGrain);
            if (!unlocked) { var lf = lid.Fill; lf.color = T.kraft; lid.Fill = lf; }
            FarmUi.Outline(lid, Color.white, 5f);
            FarmUi.Wobble(lid, 1.6f);
            FarmUi.Shadow(lid, FarmTheme.Alpha(T.inkDark, 0.35f), new Vector2(3f, -8f), 3f);
            var band = FarmUi.Circle(face, "Twine", new Color(1f, 1f, 1f, 0f), size * 0.74f);
            FarmUi.Place(band.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.74f, size * 0.74f));
            FarmUi.Stitch(band, T.twine, 4f, 3f, 10f, 4f);

            var disc = FarmUi.Circle(face, "Disc", T.labelPaper, size * 0.6f);
            FarmUi.Place(disc.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.6f, size * 0.6f));
            FarmUi.Grain(disc, T.paperTexture, T.paperGrain);
            FarmUi.Outline(disc, FarmTheme.Alpha(T.inkDark, 0.5f), 2f);
            if (unlocked)
            {
                var num = FarmUi.Label(face, "Number", (level + 1).ToString(), isCurrent ? T.heading : T.heading * 0.86f, T.inkDark, null);
                FarmUi.Stretch(num.rectTransform, 0f, 0f, 0f, 4f);
            }
            else
            {
                var lk = FarmIcons.Build(FarmIcon.Lock, face, size * 0.34f, FarmTheme.Alpha(T.inkDark, 0.7f));
                lk.anchoredPosition = new Vector2(0f, 2f);
            }

            if (unlocked && stars > 0)
            {
                for (int s = 0; s < 3; s++)
                {
                    var st = FarmUi.Star(root, "Star", 46f, s < stars);
                    FarmUi.Place(st.rectTransform, new Vector2(0.5f, 0f), new Vector2((s - 1) * 44f, (s == 1 ? -18f : -8f)), new Vector2(46f, 46f));
                }
            }
            if (info != null && unlocked)
            {
                var badge = FarmUi.Circle(root, "Mode", Color.white, 56f);
                badge.color = FarmModes.Tint(info.mode);
                FarmUi.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(56f, 56f));
                FarmUi.Outline(badge, T.inkDark, 3f);
                FarmUi.Print(badge, new Vector2(2f, -2f));
                var ic = FarmIcons.Build(FarmModes.Icon(info.mode), badge.transform, 32f, Color.white);
                ic.anchoredPosition = Vector2.zero;
            }
            if (boss)
            {
                var crown = FarmIcons.Build(FarmIcon.Crown, root, 80f, T.sunInk);
                FarmUi.Place(crown, new Vector2(0.5f, 1f), new Vector2(0f, 26f), crown.sizeDelta);
            }
            else if (hard && unlocked)
            {
                var stamp = FarmUi.Stamp(root, "Hard", "Hard", T.berry, T.caption + 2f, new Vector2(130f, 50f));
                FarmUi.Place((RectTransform)stamp.transform.parent, new Vector2(0.5f, 1f), new Vector2(0f, 22f), new Vector2(130f, 50f));
                stamp.transform.parent.localRotation = Quaternion.Euler(0f, 0f, -8f);
            }

            var b = root.gameObject.AddComponent<FarmButton>();
            b.targetGraphic = hit;
            b.face = face;
            b.body = lid;
            if (unlocked && info != null)
            {
                // press and hold a lid to read its goal and your best
                var hold = root.gameObject.AddComponent<UiLongPress>();
                string goal = FarmModes.Goal(info);
                hold.onHold = () =>
                {
                    Sfx.Play(Cue.UiTagSwing);
                    this.root.Toasts.Show($"Level {level + 1}: {goal}" + (stars > 0 ? $"  ·  best {stars} of 3 stars" : ""), FarmModes.Icon(info.mode));
                };
            }
            if (isCurrent) b.idleBreath = 0.04f;
            int captured = level;
            b.onClick.AddListener(() => this.root.OpenLevel(captured));
            if (!unlocked)
            {
                b.locked = true;
                b.onLocked.AddListener(() => this.root.Toasts.Show("Beat the level before it to open this one!", FarmIcon.Lock));
            }
            return root;
        }

        // ── Per frame ─────────────────────────────────────────────────────────

        public void RefreshBars()
        {
            var player = FruitBlast.Player.Player.Instance;
            if (player == null) return;
            int hearts = player.Hearts();
            string h = hearts.ToString();
            if (heartsValue.text != h && heartsValue.text != null) heartsPunch.Punch();
            heartsValue.text = h;
            if (hearts >= FruitBlast.Player.PlayerInfo.MAX_HEARTS) heartsTimer.text = "FULL";
            else
            {
                int secs = Mathf.Max(0, Mathf.CeilToInt(player.TimeTillNextHeart()));
                heartsTimer.text = $"{secs / 60:00}:{secs % 60:00}";
            }
            string c = MegaUtils.AddCommasToNumber(player.Coins());
            if (coinsValue.text != c && coinsValue.text != null) coinsPunch.Punch();
            coinsValue.text = c;
            starsValue.text = FarmProgress.TotalStars.ToString();
            int target = PlayTarget();
            playLabel.text = $"PLAY  {target + 1}";
        }

        float barTimer;

        void Update()
        {
            barTimer -= Time.unscaledDeltaTime;
            if (barTimer <= 0f)
            {
                barTimer = 0.5f;
                RefreshBars();
            }
            if (hostBubble.gameObject.activeSelf && Time.unscaledTime > hostBubbleUntil) hostBubble.gameObject.SetActive(false);
            if (spinner.gameObject.activeInHierarchy && !T.MotionReduced) spinner.Rotate(0f, 0f, -40f * FarmMotion.Delta);
            if (FruitBlast.Quality.FarmQuality.Tilt && FruitBlast.Quality.FarmQuality.Current.backdrop >= 2)
            {
                // tilt parallax: far layers drift more than near ones
                float ax = Input.acceleration.x;
                scenery.anchoredPosition = Vector2.Lerp(scenery.anchoredPosition, new Vector2(-ax * 24f, 0f), FarmMotion.Delta * 4f);
                clouds.anchoredPosition = Vector2.Lerp(clouds.anchoredPosition, new Vector2(-ax * 60f, 0f), FarmMotion.Delta * 4f);
            }
            DetectSwipe();
        }

        /// <summary>A sideways swipe over the path changes area (vertical drags scroll the path).</summary>
        void DetectSwipe()
        {
            if (root != null && root.AnyPopupOpen) { pressing = false; return; }
            bool down, up;
            Vector2 pos;
            if (Input.touchCount > 0)
            {
                var touch = Input.GetTouch(0);
                pos = touch.position;
                down = touch.phase == TouchPhase.Began;
                up = touch.phase is TouchPhase.Ended or TouchPhase.Canceled;
            }
            else
            {
                pos = Input.mousePosition;
                down = Input.GetMouseButtonDown(0);
                up = Input.GetMouseButtonUp(0);
            }
            if (down)
            {
                pressing = RectTransformUtility.RectangleContainsScreenPoint((RectTransform)scroll.transform, pos, null);
                pressPos = pos;
            }
            else if (up && pressing)
            {
                pressing = false;
                var d = pos - pressPos;
                float threshold = Screen.width * 0.18f;
                if (Mathf.Abs(d.x) > threshold && Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.8f)
                    SwitchArea(area + (d.x < 0 ? 1 : -1));
            }
        }
    }
}
