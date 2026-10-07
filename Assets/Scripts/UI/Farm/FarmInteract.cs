using System;

using FruitBlast.Audio;
using FruitBlast.Characters;
using FruitBlast.Quality;
using FruitBlast.UI.Liquid;

using UnityEngine;
using UnityEngine.EventSystems;

namespace FruitBlast.UI.Farm
{
    // Things you can poke. Each one reacts to touch, not just to game events, and each has a still
    // fallback: with physics off (Saver tier) or Calm motion they do the same job without motion.

    /// <summary>
    /// Peel a label sideways: it narrows after the finger as if turning over, and past halfway it
    /// commits (<see cref="onPeeled"/> gets -1 for a drag to the left, +1 to the right); short of
    /// that it springs back.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class UiPeel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<int> onPeeled;
        public RectTransform target;
        float startX;
        bool dragging, recovering;
        UiSpring back = new UiSpring(1f);

        public void OnBeginDrag(PointerEventData e)
        {
            dragging = true;
            startX = e.position.x;
            Sfx.Play(Cue.UiStickerPeel);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragging || target == null) return;
            float w = Mathf.Max(1f, target.rect.width * target.lossyScale.x);
            float k = Mathf.Clamp01(Mathf.Abs(e.position.x - startX) / w * 1.6f);
            target.localScale = new Vector3(Mathf.Max(0.05f, 1f - k), 1f + 0.05f * k, 1f);
            target.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sign(e.position.x - startX) * -6f * k);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!dragging || target == null) return;
            dragging = false;
            float w = Mathf.Max(1f, target.rect.width * target.lossyScale.x);
            float dx = e.position.x - startX;
            float k = Mathf.Abs(dx) / w * 1.6f;
            back.value = target.localScale.x;
            back.velocity = 0f;
            if (k > 0.5f)
            {
                recovering = false;   // the owner's own transition takes it from here
                target.localRotation = Quaternion.identity;
                onPeeled?.Invoke(dx < 0f ? 1 : -1);   // drag left to see the next area
            }
            else recovering = true;
        }

        void Update()
        {
            if (dragging || !recovering || target == null) return;
            if (back.Settled(1f)) { recovering = false; target.localScale = Vector3.one; return; }
            back.Step(1f, 3.5f, 0.5f, FarmMotion.Delta);
            target.localScale = new Vector3(back.value, 1f, 1f);
            target.localRotation = Quaternion.Slerp(target.localRotation, Quaternion.identity, FarmMotion.Delta * 10f);
        }
    }

    /// <summary>Press and hold for <see cref="seconds"/> to raise <see cref="onHold"/> (a tap still clicks).</summary>
    [AddComponentMenu("")]
    public sealed class UiLongPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float seconds = 0.5f;
        public Action onHold;
        float downAt = -1f;
        bool fired;

        public void OnPointerDown(PointerEventData e) { downAt = Time.unscaledTime; fired = false; }
        public void OnPointerUp(PointerEventData e) => downAt = -1f;
        public void OnPointerExit(PointerEventData e) => downAt = -1f;

        void Update()
        {
            if (downAt < 0f || fired) return;
            if (Time.unscaledTime - downAt < seconds) return;
            fired = true;
            onHold?.Invoke();
        }
    }

    /// <summary>
    /// Pet a farm friend: a tap makes it happy, rubbing back and forth makes it love you. Put it on
    /// the <see cref="CharacterView"/> (which then needs to catch raycasts).
    /// </summary>
    [AddComponentMenu("")]
    public sealed class UiPet : MonoBehaviour, IPointerClickHandler, IDragHandler, IEndDragHandler
    {
        public CharacterView view;
        float rubbed, lastDir, cooldown;

        public void OnPointerClick(PointerEventData e)
        {
            if (e.dragging || view == null || Time.unscaledTime < cooldown) return;
            view.React(CharacterMood.Happy);
            Sfx.Play(Cue.CharPopIn);
            cooldown = Time.unscaledTime + 0.6f;
        }

        public void OnDrag(PointerEventData e)
        {
            if (view == null) return;
            float dir = Mathf.Sign(e.delta.x);
            if (dir != 0f && dir != lastDir) { rubbed += 1f; lastDir = dir; }
            if (rubbed >= 4f && Time.unscaledTime >= cooldown)
            {
                view.React(CharacterMood.Love);
                Sfx.Play(Cue.CharCheer);
                cooldown = Time.unscaledTime + 1.5f;
                rubbed = 0f;
            }
        }

        public void OnEndDrag(PointerEventData e) => rubbed = 0f;
    }

    /// <summary>Tap a jar (or anything with a <see cref="LiquidGraphic"/>) to slosh it.</summary>
    [AddComponentMenu("")]
    public sealed class UiPokeLiquid : MonoBehaviour, IPointerClickHandler
    {
        public LiquidGraphic liquid;

        public void OnPointerClick(PointerEventData e)
        {
            if (liquid == null) return;
            float side = 0f;
            var rt = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local))
                side = Mathf.Clamp(local.x / Mathf.Max(1f, rt.rect.width * 0.5f), -1f, 1f);
            liquid.Poke(1.2f, -side);
            Sfx.Play(Cue.FxSlosh);
        }
    }

    /// <summary>
    /// Drag a popup's sheet down to dismiss it: the paper follows the finger and tilts with the drag
    /// speed; let go past the threshold and it is thrown away (<see cref="onDismiss"/>), otherwise it
    /// slaps back into place.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class UiDragDismiss : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public RectTransform card;
        public Action onDismiss;
        public float threshold = 260f;
        Vector2 start;
        Quaternion rest;
        bool dragging;
        UiSpring y = new UiSpring(0f);

        public void OnBeginDrag(PointerEventData e)
        {
            if (card == null) return;
            dragging = true;
            start = e.position;
            rest = card.localRotation;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragging) return;
            float scale = card.lossyScale.y > 0f ? 1f / card.lossyScale.y : 1f;
            float dy = Mathf.Min(0f, (e.position.y - start.y) * scale);
            card.anchoredPosition = new Vector2(0f, dy);
            float tilt = FarmQuality.CalmMotion ? 0f : Mathf.Clamp(e.delta.x * 0.4f, -8f, 8f);
            card.localRotation = rest * Quaternion.Euler(0f, 0f, tilt);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!dragging) return;
            dragging = false;
            if (-card.anchoredPosition.y > threshold) { onDismiss?.Invoke(); return; }
            y.value = card.anchoredPosition.y;
            y.velocity = 0f;
            Sfx.Play(Cue.UiPaperIn);
        }

        void Update()
        {
            if (dragging || card == null || Mathf.Abs(card.anchoredPosition.y) < 0.5f) return;
            y.Step(0f, 3.2f, 0.45f, FarmMotion.Delta);
            card.anchoredPosition = new Vector2(0f, y.value);
            card.localRotation = Quaternion.Slerp(card.localRotation, rest, FarmMotion.Delta * 8f);
        }
    }
}
