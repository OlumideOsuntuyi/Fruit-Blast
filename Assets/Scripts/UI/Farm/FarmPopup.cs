using System;
using System.Collections;
using System.Collections.Generic;

using FruitBlast.Audio;

using UnityEngine;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>Marks an element that pops in after its popup's card, in <see cref="order"/>.</summary>
    [AddComponentMenu("")]
    public sealed class RevealItem : MonoBehaviour
    {
        public int order;
        [NonSerialized] public CanvasGroup group;
        [NonSerialized] public Vector3 baseScale = Vector3.one;
    }

    /// <summary>
    /// Base for modal popups: a warm scrim, a card that springs in (scale 0.86 → 1 with overshoot)
    /// and children marked with <see cref="RevealItem"/> that pop in one after another (header, body,
    /// footer, then per item). Closing is quicker and accelerates out. Everything runs on unscaled time.
    /// <para>
    /// In the Fruit Stand look the card is a sheet of paper that is slapped down: it drops in a little
    /// large and turned, thunks past its size and settles at a slight hand-placed tilt; closing lifts
    /// it off and away. Calm motion keeps a plain fade.
    /// </para>
    /// </summary>
    public abstract class FarmPopup : MonoBehaviour
    {
        protected FarmUiRoot Root { get; private set; }
        protected RectTransform Card { get; private set; }
        protected static FarmTheme T => FarmTheme.Active;

        CanvasGroup group;
        Image scrim;
        float restTilt;
        readonly List<RevealItem> reveals = new List<RevealItem>();
        Coroutine anim;

        public bool IsOpen { get; private set; }
        /// <summary>Tapping outside the card closes the popup.</summary>
        protected virtual bool ClosesOnScrim => true;
        /// <summary>Card size in canvas units.</summary>
        protected virtual Vector2 CardSize => new Vector2(900f, 1100f);
        protected virtual string OpenCue => Cue.UiOpen;

        public void Build(FarmUiRoot root)
        {
            Root = root;
            var rt = (RectTransform)transform;
            FarmUi.Stretch(rt);
            group = FarmUi.Group(this);

            var scrimRt = FarmUi.Rect(rt, "Scrim");
            FarmUi.Stretch(scrimRt, -200f, -400f, -200f, -400f);
            scrim = scrimRt.gameObject.AddComponent<Image>();
            scrim.color = T.scrim;
            scrim.raycastTarget = true;
            var scrimButton = scrimRt.gameObject.AddComponent<Button>();
            scrimButton.transition = Selectable.Transition.None;
            scrimButton.onClick.AddListener(() => { if (ClosesOnScrim && IsOpen) Back(); });

            Card = FarmUi.Rect(rt, "Card");
            FarmUi.Place(Card, new Vector2(0.5f, 0.5f), Vector2.zero, CardSize);
            if (T.IsStand && ClosesOnScrim)
            {
                // grab the sheet anywhere that isn't a control and pull it down to put it away
                var grab = FarmUi.Rect(Card, "Drag");
                FarmUi.Stretch(grab);
                grab.gameObject.AddComponent<UiHitArea>();
                var drag = grab.gameObject.AddComponent<UiDragDismiss>();
                drag.card = Card;
                drag.onDismiss = Back;
            }
            BuildContent(Card);

            reveals.Clear();
            GetComponentsInChildren(true, reveals);
            reveals.Sort((a, b) => a.order.CompareTo(b.order));
            foreach (var r in reveals)
            {
                r.group = FarmUi.Group(r);
                r.baseScale = r.transform.localScale;
            }
            gameObject.SetActive(false);
        }

        protected abstract void BuildContent(RectTransform card);

        /// <summary>Marks a piece to pop in with the popup. Order 0 = header, 10 = body, 20 = footer.</summary>
        protected static TC Reveal<TC>(TC c, int order) where TC : Component
        {
            var r = c.GetComponent<RevealItem>();
            if (r == null) r = c.gameObject.AddComponent<RevealItem>();
            r.order = order;
            return c;
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            OnOpening();
            if (!string.IsNullOrEmpty(OpenCue)) Sfx.Play(T.IsStand && OpenCue == Cue.UiOpen ? Cue.UiPaperIn : OpenCue);
            if (anim != null) StopCoroutine(anim);
            anim = StartCoroutine(AnimateIn());
        }

        public void Close(Action done = null)
        {
            if (!IsOpen)
            {
                done?.Invoke();
                return;
            }
            IsOpen = false;
            OnClosing();
            Sfx.Play(T.IsStand ? Cue.UiPaperOut : Cue.UiClose);
            if (anim != null) StopCoroutine(anim);
            if (!gameObject.activeInHierarchy)
            {
                gameObject.SetActive(false);
                done?.Invoke();
                return;
            }
            anim = StartCoroutine(AnimateOut(done));
        }

        /// <summary>Back button / scrim tap. Override to confirm or to redirect.</summary>
        public virtual void Back() => Close();

        protected virtual void OnOpening() { }
        protected virtual void OnClosing() { }

        IEnumerator AnimateIn()
        {
            bool calm = T.MotionReduced;
            group.interactable = true;
            group.blocksRaycasts = true;
            foreach (var r in reveals)
            {
                r.group.alpha = 0f;
                r.transform.localScale = r.baseScale * 0.7f;
            }
            float enter = T.enter;
            float total = enter + 0.1f + reveals.Count * T.stagger + 0.35f;
            float t = 0f;
            bool slap = T.IsStand && !calm;
            restTilt = T.IsStand ? UnityEngine.Random.Range(-T.maxTilt, T.maxTilt) * (calm ? 0.5f : 1f) : 0f;
            float startTilt = restTilt + (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(4f, 7f);
            bool thunked = false;
            while (t < total)
            {
                t += FarmMotion.Delta;
                float k = Mathf.Clamp01(t / enter);
                group.alpha = Mathf.Clamp01(t / 0.18f);
                float s;
                if (slap)
                {
                    // dropped from a little above: 1.14 -> 0.97 (the slap) -> 1
                    s = k < 0.5f ? Mathf.Lerp(1.14f, 0.97f, FarmMotion.InCubic(k / 0.5f))
                                 : Mathf.Lerp(0.97f, 1f, FarmMotion.OutBack((k - 0.5f) / 0.5f, 2.4f));
                    Card.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(startTilt, restTilt, FarmMotion.OutCubic(k)));
                    if (!thunked && k >= 0.5f) { thunked = true; UiSwing.KickAll(40f); }
                }
                else
                {
                    s = calm ? 1f : Mathf.LerpUnclamped(0.86f, 1f, FarmMotion.OutBack(k, 2.2f));
                    Card.localRotation = Quaternion.Euler(0f, 0f, restTilt);
                }
                Card.localScale = new Vector3(s, s, 1f);
                for (int i = 0; i < reveals.Count; i++)
                {
                    var r = reveals[i];
                    float delay = enter * 0.55f + Tier(r.order) + i * T.stagger;
                    float rk = Mathf.Clamp01((t - delay) / 0.3f);
                    r.group.alpha = Mathf.Clamp01(rk * 2.2f);
                    float rs = calm ? 1f : Mathf.LerpUnclamped(0.7f, 1f, FarmMotion.OutBack(rk, 2.6f));
                    r.transform.localScale = r.baseScale * rs;
                }
                yield return null;
            }
            Card.localScale = Vector3.one;
            foreach (var r in reveals)
            {
                r.group.alpha = 1f;
                r.transform.localScale = r.baseScale;
            }
            anim = null;
            OnOpened();
        }

        /// <summary>Called once the popup has finished arriving (start sequences such as star stamps here).</summary>
        protected virtual void OnOpened() { }

        static float Tier(int order) => order >= 20 ? 0.12f : order >= 10 ? 0.06f : 0f;

        IEnumerator AnimateOut(Action done)
        {
            group.interactable = false;
            group.blocksRaycasts = false;
            float exit = T.exit, t = 0f;
            float startAlpha = group.alpha;
            while (t < exit)
            {
                t += FarmMotion.Delta;
                float k = FarmMotion.InCubic(t / exit);
                group.alpha = Mathf.Lerp(startAlpha, 0f, k);
                float s;
                if (T.IsStand && !T.MotionReduced)
                {
                    // lifted off the table and slid away
                    s = Mathf.Lerp(1f, 1.06f, k);
                    Card.localRotation = Quaternion.Euler(0f, 0f, restTilt + k * 5f);
                    Card.anchoredPosition = new Vector2(k * 60f, k * 90f);
                }
                else s = T.MotionReduced ? 1f : Mathf.Lerp(1f, 0.9f, k);
                Card.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            anim = null;
            Card.anchoredPosition = Vector2.zero;
            gameObject.SetActive(false);
            done?.Invoke();
        }

        // ── Shared building blocks ───────────────────────────────────────────

        /// <summary>The standard popup body: cream card with a title ribbon across the top edge.</summary>
        protected FarmLabel BuildFrame(RectTransform card, string title, Color ribbon, bool closeButton = true)
        {
            var body = FarmUi.Card(card, "Panel");
            FarmUi.Stretch(body.rectTransform);
            var label = FarmUi.Ribbon(card, "Ribbon", title, ribbon, Mathf.Min(card.sizeDelta.x * 0.82f, 760f));
            FarmUi.Place((RectTransform)label.transform.parent, new Vector2(0.5f, 1f), new Vector2(0f, 6f), ((RectTransform)label.transform.parent).sizeDelta);
            Reveal(label.transform.parent, 0);
            if (T.IsStand)
            {
                // taped down at the top corners
                Reveal(FarmUi.Tape(card, new Vector2(0.07f, 1f), 38f, 120f), 1);
                Reveal(FarmUi.Tape(card, new Vector2(0.93f, 0f), 34f, 120f), 1);
            }
            if (closeButton)
            {
                // one loud thing per screen: in the Fruit Stand the close is a quiet felt patch
                var close = T.IsStand
                    ? FarmUi.IconButton(card, "Close", FarmIcon.Close, ButtonStyle.Cream, 104f, T.inkDark)
                    : FarmUi.IconButton(card, "Close", FarmIcon.Close, ButtonStyle.Primary, 104f, Color.white);
                FarmUi.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(104f, 104f));
                close.cue = Cue.UiBack;
                close.onClick.AddListener(Back);
                Reveal(close, 1);
            }
            return label;
        }
    }
}
