using System.Collections;
using System.Collections.Generic;

using FruitBlast.Audio;
using FruitBlast.Quality;

using UnityEngine;
using UnityEngine.EventSystems;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// A hanging thing (a tag on twine, a bunting flag) that swings about its pivot like a damped
    /// pendulum. It swings when its value changes (<see cref="KickOnChange"/>), when the board
    /// celebrates (<see cref="KickAll"/>), when flicked with a finger, and drifts in a light breeze.
    /// With physics off (Saver tier, Calm motion) it hangs still.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class UiSwing : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        static readonly List<UiSwing> All = new List<UiSwing>();

        [Tooltip("Scales every swing and the breeze.")]
        public float amplitude = 1f;
        [Tooltip("Natural swing frequency (Hz) and damping ratio.")]
        public float frequency = 0.9f, damping = 0.12f;
        [Tooltip("Largest angle either way, in degrees.")]
        public float maxAngle = 22f;

        float angle, velocity, breezePhase, restAngle;
        FarmLabel watch;
        string lastText;
        bool dragging;
        Vector2 dragStart;

        /// <summary>Swings every visible hanging thing (big combos, stamps landing).</summary>
        public static void KickAll(float degreesPerSecond)
        {
            foreach (var s in All) s.Kick(degreesPerSecond * Random.Range(0.6f, 1.2f) * (Random.value < 0.5f ? -1f : 1f));
        }

        /// <summary>Swings when this label's text changes.</summary>
        public void KickOnChange(FarmLabel label)
        {
            watch = label;
            lastText = null;
        }

        public void Kick(float degreesPerSecond) => velocity += degreesPerSecond * amplitude;

        void OnEnable()
        {
            All.Add(this);
            breezePhase = Random.value * 10f;
        }

        void OnDisable()
        {
            All.Remove(this);
            angle = velocity = 0f;
            transform.localRotation = Quaternion.Euler(0f, 0f, restAngle);
        }

        void Update()
        {
            if (watch != null && !ReferenceEquals(watch.text, lastText))
            {
                if (lastText != null) Kick((Random.value < 0.5f ? -1f : 1f) * 80f);
                lastText = watch.text;
            }

            if (!FarmQuality.Physics)
            {
                angle = velocity = 0f;
                transform.localRotation = Quaternion.Euler(0f, 0f, restAngle);
                return;
            }
            if (dragging) return;

            float dt = FarmMotion.Delta;
            float w = frequency * Mathf.PI * 2f;
            float breeze = Mathf.Sin((FarmMotion.Now + breezePhase) * 0.9f) * 1.2f * amplitude;
            float accel = -w * w * (angle - breeze) - 2f * damping * w * velocity;
            if (FarmQuality.Tilt) accel += Input.acceleration.x * 120f;
            velocity += accel * dt;
            angle = Mathf.Clamp(angle + velocity * dt, -maxAngle, maxAngle);
            transform.localRotation = Quaternion.Euler(0f, 0f, restAngle + angle);
        }

        // ── Flicking ──────────────────────────────────────────────────────────

        public void OnBeginDrag(PointerEventData e)
        {
            if (!FarmQuality.Physics) return;
            dragging = true;
            dragStart = e.position;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragging) return;
            float dx = (e.position.x - dragStart.x) / Mathf.Max(1f, Screen.width) * 180f;
            angle = Mathf.Clamp(-dx, -maxAngle, maxAngle);
            transform.localRotation = Quaternion.Euler(0f, 0f, restAngle + angle);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!dragging) return;
            dragging = false;
            velocity = -e.delta.x / Mathf.Max(1f, Screen.width) * 9000f;
            Sfx.Play(Cue.UiTagSwing);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!e.dragging) Kick(Random.value < 0.5f ? -120f : 120f);
            // let the click bubble to a parent button as well
            ExecuteEvents.ExecuteHierarchy(transform.parent != null ? transform.parent.gameObject : null, e, ExecuteEvents.pointerClickHandler);
        }
    }

    /// <summary>
    /// An ink stamp landing: it drops in large and tilted, thunks down past its size, settles at a
    /// random slant and throws a few ink specks. Call <see cref="Play"/> when the moment comes.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class UiStamp : MonoBehaviour
    {
        public float duration = 0.34f;
        [Tooltip("Resting slant range in degrees.")]
        public float slant = 7f;

        CanvasGroup group;
        Coroutine routine;

        void Awake() => group = FarmUi.Group(this);

        /// <summary>Hides the stamp until <see cref="Play"/>.</summary>
        public void Hide()
        {
            if (group == null) group = FarmUi.Group(this);
            group.alpha = 0f;
        }

        public void Play(float delay = 0f)
        {
            if (!isActiveAndEnabled) return;
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Land(delay));
        }

        IEnumerator Land(float delay)
        {
            if (group == null) group = FarmUi.Group(this);
            group.alpha = 0f;
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            float rest = Random.Range(-slant, slant);
            float start = rest + Random.Range(-10f, 10f);
            bool calm = FarmTheme.Active.MotionReduced;
            float t = 0f;
            Sfx.Play(Cue.UiStamp);
            while (t < duration)
            {
                t += FarmMotion.Delta;
                float k = Mathf.Clamp01(t / duration);
                group.alpha = Mathf.Clamp01(k * 4f);
                // 1.45 -> 0.94 (the thunk) -> 1
                float s = calm ? 1f : (k < 0.55f ? Mathf.Lerp(1.45f, 0.94f, FarmMotion.InCubic(k / 0.55f)) : Mathf.Lerp(0.94f, 1f, FarmMotion.OutBack((k - 0.55f) / 0.45f, 2f)));
                transform.localScale = new Vector3(s, s, 1f);
                transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(start, rest, FarmMotion.OutCubic(k)));
                if (k >= 0.55f && t - FarmMotion.Delta < duration * 0.55f && !calm) Specks();
                yield return null;
            }
            transform.localScale = Vector3.one;
            group.alpha = 1f;
            if (!calm) UiSwing.KickAll(60f);
            routine = null;
        }

        void Specks()
        {
            var label = GetComponentInChildren<TMPro.TextMeshProUGUI>();
            Color ink = label != null ? label.color : FarmTheme.Active.inkDark;
            var rt = (RectTransform)transform;
            for (int i = 0; i < 6; i++)
            {
                var dot = FarmUi.Circle(rt.parent, "Speck", ink, Random.Range(6f, 12f));
                dot.rectTransform.anchoredPosition = rt.anchoredPosition;
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = rt.anchorMin;
                StartCoroutine(Fly(dot.rectTransform, Random.insideUnitCircle.normalized * Random.Range(rt.rect.width * 0.45f, rt.rect.width * 0.8f)));
            }
        }

        static IEnumerator Fly(RectTransform dot, Vector2 to)
        {
            var from = dot.anchoredPosition;
            var g = FarmUi.Group(dot);
            float t = 0f;
            while (t < 0.35f && dot != null)
            {
                t += FarmMotion.Delta;
                float k = t / 0.35f;
                dot.anchoredPosition = from + to * FarmMotion.OutCubic(k);
                g.alpha = 1f - k;
                yield return null;
            }
            if (dot != null) Destroy(dot.gameObject);
        }
    }
}
