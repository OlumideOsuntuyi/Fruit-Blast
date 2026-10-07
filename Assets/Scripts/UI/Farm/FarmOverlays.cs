using System.Collections;
using System.Collections.Generic;

using FruitBlast.Audio;
using LostOasis.SDF;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// The "No more moves!" banner. When the board runs out of swaps
    /// (<see cref="GameEvents.BoardResetStarted"/>) a picnic-cloth ribbon swings in across the board
    /// with a spinning shuffle badge while the pieces vanish; when they pop back
    /// (<see cref="GameEvents.BoardResetFinished"/>) the line changes to what happened - shuffled, or
    /// fresh fruit when no shuffle could work - and the banner swings away. The cues play from the
    /// audio hooks on the same events.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class BoardResetBanner : MonoBehaviour
    {
        static FarmTheme T => FarmTheme.Active;

        RectTransform ribbon, badge;
        CanvasGroup group, dim;
        FarmLabel title;
        TextMeshProUGUI subtitle;
        Coroutine routine;
        bool finished;

        public void Build(FarmUiRoot owner)
        {
            var rt = (RectTransform)transform;
            group = FarmUi.Group(this);
            group.blocksRaycasts = false;
            group.interactable = false;

            var dimRt = FarmUi.Rect(rt, "Dim");
            FarmUi.Stretch(dimRt, -300f, -400f, -300f, -400f);
            var dimShape = FarmUi.Round(dimRt, "Shade", T.scrim, 0f);
            FarmUi.Stretch(dimShape.rectTransform);
            dim = FarmUi.Group(dimRt);

            ribbon = FarmUi.Rect(rt, "Ribbon");
            FarmUi.Place(ribbon, new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(1180f, 250f));
            var cloth = FarmUi.Round(ribbon, "Cloth", T.cream, 28f);
            FarmUi.Stretch(cloth.rectTransform);
            FarmUi.Outline(cloth, T.outline, 7f);
            FarmUi.Shadow(cloth, T.shadow, new Vector2(0f, -14f), 16f);
            var pattern = cloth.Pattern;
            pattern.type = SDFPatternType.Checker;
            pattern.colorA = FarmTheme.Light(T.strawberry, 0.1f);
            pattern.colorB = T.cream;
            pattern.scale = new Vector2(9f, 2.2f);
            pattern.angle = 0f;
            pattern.contrast = 1f;
            pattern.softness = 0.05f;
            pattern.strength = 0.28f;
            pattern.blend = SDFPatternBlend.Mix;
            pattern.octaves = 1;
            pattern.thickness = 0.5f;
            cloth.Pattern = pattern;
            FarmUi.Gloss(cloth, 0.3f, 0.55f, 0.1f);

            var inner = FarmUi.Round(ribbon, "Label Plate", FarmTheme.Alpha(T.cream, 0.94f), 22f);
            FarmUi.Stretch(inner.rectTransform, 190f, 26f, 60f, 26f);
            FarmUi.Outline(inner, FarmTheme.Alpha(T.wood, 0.6f), 4f);

            title = FarmUi.Label(ribbon, "Title", "No more moves!", T.title, T.strawberryDark, FarmTheme.Alpha(Color.white, 0.9f));
            FarmUi.Stretch(title.rectTransform, 200f, 36f, 70f, 100f);
            subtitle = FarmUi.Text(ribbon, "Subtitle", "Shuffling the fruit...", T.body, T.inkSoft, false);
            FarmUi.Stretch(subtitle.rectTransform, 200f, 140f, 70f, 34f);

            var badgeShape = FarmUi.Circle(ribbon, "Badge", T.meadow, 190f);
            badge = badgeShape.rectTransform;
            FarmUi.Place(badge, new Vector2(0f, 0.5f), new Vector2(150f, 0f), new Vector2(190f, 190f));
            FarmUi.Outline(badgeShape, T.outline, 7f);
            FarmUi.Pillow(badgeShape, 16f, 0.45f);
            FarmUi.Gloss(badgeShape, 0.4f, 0.45f, 0.16f);
            var icon = FarmIcons.Build(FarmIcon.Shuffle, badge, 110f, Color.white);
            icon.anchoredPosition = Vector2.zero;

            gameObject.SetActive(true);
            group.alpha = 0f;
            ribbon.gameObject.SetActive(false);
            dim.alpha = 0f;
        }

        void OnEnable()
        {
            GameEvents.BoardResetStarted += OnStarted;
            GameEvents.BoardResetFinished += OnFinished;
        }

        void OnDisable()
        {
            GameEvents.BoardResetStarted -= OnStarted;
            GameEvents.BoardResetFinished -= OnFinished;
        }

        void OnStarted()
        {
            finished = false;
            title.text = "No more moves!";
            subtitle.text = "Shuffling the fruit...";
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Play());
        }

        void OnFinished(BoardResetKind k)
        {
            finished = true;
            if (k == BoardResetKind.Refill)
            {
                title.text = "Fresh fruit!";
                subtitle.text = "Nothing matched, so the farm sent a new crop.";
            }
            else
            {
                title.text = "All mixed up!";
                subtitle.text = "Find a match and keep going.";
            }
        }

        IEnumerator Play()
        {
            ribbon.gameObject.SetActive(true);
            group.alpha = 1f;
            bool calm = T.MotionReduced;
            float t = 0f;
            // swing in from the left
            while (t < 0.42f)
            {
                t += FarmMotion.Delta;
                float k = FarmMotion.OutBack(t / 0.42f, 1.6f);
                ribbon.anchoredPosition = new Vector2(calm ? 0f : Mathf.LerpUnclamped(-1400f, 0f, k), 0f);
                ribbon.localEulerAngles = new Vector3(0f, 0f, calm ? 0f : Mathf.LerpUnclamped(-8f, 0f, k));
                dim.alpha = Mathf.Clamp01(t / 0.3f) * 0.45f;
                Spin();
                yield return null;
            }
            // hold until the board has been reset (with a safety timeout), then a beat to read
            float wait = 0f;
            while (!finished && wait < 4f)
            {
                wait += FarmMotion.Delta;
                Spin();
                yield return null;
            }
            float hold = 0.9f;
            while (hold > 0f)
            {
                hold -= FarmMotion.Delta;
                Spin();
                yield return null;
            }
            // swing out to the right
            t = 0f;
            while (t < 0.3f)
            {
                t += FarmMotion.Delta;
                float k = FarmMotion.InCubic(t / 0.3f);
                ribbon.anchoredPosition = new Vector2(calm ? 0f : Mathf.Lerp(0f, 1400f, k), 0f);
                ribbon.localEulerAngles = new Vector3(0f, 0f, calm ? 0f : Mathf.Lerp(0f, 6f, k));
                dim.alpha = (1f - k) * 0.45f;
                if (calm) group.alpha = 1f - k;
                yield return null;
            }
            group.alpha = 0f;
            dim.alpha = 0f;
            ribbon.gameObject.SetActive(false);
            routine = null;
        }

        void Spin()
        {
            if (!T.MotionReduced) badge.Rotate(0f, 0f, -220f * FarmMotion.Delta);
        }
    }

    /// <summary>
    /// The juice pour between the map and a level: the area's juice floods up the screen with the
    /// level's crate label floating on it, the level starts behind it, then the juice drains away
    /// through the board. Saver tier or juice off: a plain fade. Calm motion: a gentle fade.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class JuicePour : MonoBehaviour
    {
        static FarmTheme T => FarmTheme.Active;

        FruitBlast.UI.Liquid.LiquidGraphic juice;
        Image fade;
        CanvasGroup labelGroup;
        FarmLabel label;
        RectTransform labelRt;
        Coroutine running;

        public bool Busy => running != null;

        public void Build(FarmUiRoot owner)
        {
            var rt = (RectTransform)transform;
            FarmUi.Stretch(rt, -40f, -60f, -40f, -60f);
            var fadeRt = FarmUi.Rect(rt, "Fade");
            FarmUi.Stretch(fadeRt);
            fade = fadeRt.gameObject.AddComponent<Image>();
            fade.raycastTarget = true;
            var jrt = FarmUi.Rect(rt, "Juice");
            FarmUi.Stretch(jrt, 0f, -200f, 0f, 0f);
            juice = jrt.gameObject.AddComponent<FruitBlast.UI.Liquid.LiquidGraphic>();
            juice.glass = false;
            juice.bubbles = true;
            juice.cornerRadius = 0f;
            juice.restEnergy = 1.2f;
            juice.raycastTarget = true;
            label = FarmUi.CrateLabel(rt, "Label", "Level 1", T.citrus, 700f, 170f);
            labelRt = (RectTransform)label.transform.parent;
            FarmUi.Place(labelRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 150f));
            labelGroup = FarmUi.Group(labelRt);
            gameObject.SetActive(false);
        }

        /// <summary>Pours in, calls <paramref name="atFull"/> behind the juice, then drains.</summary>
        public void Pour(AreaBrand brand, string title, System.Action atFull)
        {
            if (running != null) { atFull?.Invoke(); return; }
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            running = StartCoroutine(Run(brand, title, atFull));
        }

        IEnumerator Run(AreaBrand brand, string title, System.Action atFull)
        {
            var q = FruitBlast.Quality.FarmQuality.Current;
            bool pour = q.juicePour > 0 && !T.MotionReduced;
            juice.gameObject.SetActive(pour);
            juice.SetColours(brand.juiceSurface, brand.juiceDeep);
            fade.color = FarmTheme.Alpha(brand.juiceDeep, pour ? 0f : 1f);
            label.text = title;
            labelGroup.alpha = 0f;
            var bar = labelRt.GetComponent<LostOasis.SDF.SDFRectangle>();
            var f = bar.Fill; f.color = brand.ground; bar.Fill = f;
            FarmUi.Outline(bar, brand.accent, 5f);
            label.color = brand.title;

            if (pour) Sfx.Play(Cue.FxPour);
            float t = 0f, rise = pour ? 0.5f : 0.25f;
            while (t < rise)
            {
                t += FarmMotion.Delta;
                float k = Mathf.Clamp01(t / rise);
                if (pour) juice.Snap(FarmMotion.OutCubic(k) * 1.05f);
                else fade.color = FarmTheme.Alpha(brand.juiceDeep, k);
                labelGroup.alpha = Mathf.Clamp01((k - 0.4f) * 2.5f);
                labelRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-300f, 0f, FarmMotion.OutBack(k, 1.4f)));
                labelRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3f) * 3f);
                yield return null;
            }
            if (pour) juice.Poke(1.2f, 1f);
            atFull?.Invoke();
            // hold a moment on the label (the board builds behind the juice)
            float hold = 0.35f;
            while (hold > 0f)
            {
                hold -= FarmMotion.Delta;
                labelRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 3f) * 3f);
                yield return null;
            }
            t = 0f;
            float drain = pour ? 0.55f : 0.3f;
            while (t < drain)
            {
                t += FarmMotion.Delta;
                float k = Mathf.Clamp01(t / drain);
                if (pour) juice.Snap((1f - FarmMotion.InCubic(k)) * 1.05f);
                else fade.color = FarmTheme.Alpha(brand.juiceDeep, 1f - k);
                labelGroup.alpha = 1f - k;
                labelRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, -520f, FarmMotion.InCubic(k)));
                yield return null;
            }
            gameObject.SetActive(false);
            running = null;
        }
    }

    /// <summary>Short notices that drop in at the top ("Farm friend unlocked!", "Not enough coins").</summary>
    [AddComponentMenu("")]
    public sealed class FarmToasts : MonoBehaviour
    {
        static FarmTheme T => FarmTheme.Active;

        struct Pending
        {
            public string text;
            public FarmIcon icon;
        }

        readonly Queue<Pending> queue = new Queue<Pending>();
        RectTransform card;
        RectTransform iconHolder;
        TextMeshProUGUI text;
        CanvasGroup group;
        UiSwing swing;
        bool showing;

        public void Build(FarmUiRoot owner)
        {
            var rt = (RectTransform)transform;
            // Fruit Stand: a kraft label lowered on two strings that swings as it arrives
            var shape = T.IsStand ? FarmUi.Sheet(rt, "Toast", T.kraft, 14f, true) : FarmUi.Card(rt, "Toast", T.cream, 50f);
            card = shape.rectTransform;
            FarmUi.Place(card, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 130f), new Vector2(0.5f, 1f));
            if (T.IsStand)
            {
                for (int i = 0; i < 2; i++)
                {
                    var str = FarmUi.Round(card, "String", T.twine, FarmUi.Pill);
                    FarmUi.Place(str.rectTransform, new Vector2(i == 0 ? 0.12f : 0.88f, 1f), new Vector2(0f, -6f), new Vector2(4f, 400f), new Vector2(0.5f, 0f));
                    str.transform.SetAsFirstSibling();
                }
                swing = card.gameObject.AddComponent<UiSwing>();
                swing.frequency = 1.3f;
                swing.maxAngle = 6f;
            }
            group = FarmUi.Group(card);
            group.blocksRaycasts = false;
            iconHolder = FarmUi.Rect(card, "Icon");
            FarmUi.Place(iconHolder, new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(80f, 80f));
            text = FarmUi.Text(card, "Text", "", T.body, T.ink, true, TextAlignmentOptions.Left);
            FarmUi.Stretch(text.rectTransform, 150f, 10f, 40f, 10f);
            card.gameObject.SetActive(false);
        }

        public void Show(string message, FarmIcon icon = FarmIcon.Star)
        {
            queue.Enqueue(new Pending { text = message, icon = icon });
            if (!showing) StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            showing = true;
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                text.text = p.text;
                for (int i = iconHolder.childCount - 1; i >= 0; i--) Destroy(iconHolder.GetChild(i).gameObject);
                var ic = FarmIcons.Build(p.icon, iconHolder, 76f, p.icon == FarmIcon.Heart ? T.strawberry : T.woodDark);
                ic.anchoredPosition = Vector2.zero;
                card.gameObject.SetActive(true);
                if (swing != null) swing.Kick(Random.value < 0.5f ? -60f : 60f);
                float t = 0f;
                while (t < 0.35f)
                {
                    t += FarmMotion.Delta;
                    float k = FarmMotion.OutBack(t / 0.35f, 1.8f);
                    card.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(180f, -40f, k));
                    group.alpha = Mathf.Clamp01(t / 0.15f);
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(2.2f);
                t = 0f;
                while (t < 0.22f)
                {
                    t += FarmMotion.Delta;
                    float k = FarmMotion.InCubic(t / 0.22f);
                    card.anchoredPosition = new Vector2(0f, Mathf.Lerp(-40f, 180f, k));
                    group.alpha = 1f - k;
                    yield return null;
                }
                card.gameObject.SetActive(false);
            }
            showing = false;
        }
    }
}
