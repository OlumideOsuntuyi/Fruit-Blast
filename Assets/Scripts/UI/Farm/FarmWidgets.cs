using System;

using FruitBlast.Audio;

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FruitBlast.UI.Farm
{
    /// <summary>
    /// A button with jelly feel: pressing squashes and sinks the face into its lip, releasing springs
    /// it back with a bounce, hovering (mouse) swells it slightly. Plays <see cref="cue"/> on click.
    /// A <see cref="locked"/> button still takes the tap but shakes, plays the locked cue and raises
    /// <see cref="onLocked"/> instead of <see cref="Button.onClick"/> - so players learn why.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class FarmButton : Button
    {
        public RectTransform face;
        public RectTransform icon;
        public LostOasis.SDF.SDFRectangle body;
        public FarmLabel label;
        [Tooltip("Jam inside a jam-drop button: it tips toward the finger on press and sloshes back.")]
        public FruitBlast.UI.Liquid.LiquidGraphic jam;
        public string cue = Cue.UiTap;
        public bool locked;
        [Tooltip("Slow scale breath: marks the one main action on a screen.")]
        public float idleBreath;
        public UnityEvent onLocked = new UnityEvent();

        UiSpring sx = new UiSpring(1f), sy = new UiSpring(1f), sink = new UiSpring(0f), shake = new UiSpring(0f), lean = new UiSpring(0f);
        bool pressed, hovered;
        float pressSide;   // -1 left edge .. 1 right edge of where the finger went down
        float breathPhase;

        protected override void Awake()
        {
            base.Awake();
            transition = Transition.None;
            breathPhase = UnityEngine.Random.value * 6f;
        }

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (eventData.button != PointerEventData.InputButton.Left) return;
            pressed = true;
            // the squash follows the finger: pressing near one end leans the button that way
            pressSide = 0f;
            if (face != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(face, eventData.position, eventData.pressEventCamera, out var local))
                pressSide = Mathf.Clamp(local.x / Mathf.Max(1f, face.rect.width * 0.5f), -1f, 1f);
            if (jam != null && IsInteractable())
            {
                jam.Poke(0.9f, pressSide);
                Sfx.Play(Cue.FxSlosh);
            }
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            pressed = false;
            // a little extra kick on release so the bounce reads
            sx.velocity += 1.2f;
            sy.velocity += 2.2f;
            if (jam != null) jam.Poke(0.5f, -pressSide);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            hovered = true;
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);
            hovered = false;
            pressed = false;
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !IsActive()) return;
            Press();
        }

        public override void OnSubmit(BaseEventData eventData)
        {
            if (!IsActive()) return;
            sy.velocity -= 3f;
            Press();
        }

        void Press()
        {
            if (!IsInteractable()) return;
            if (locked)
            {
                shake.velocity = 600f;
                Sfx.Play(Cue.UiLocked);
                onLocked.Invoke();
                return;
            }
            if (!string.IsNullOrEmpty(cue)) Sfx.Play(cue);
            onClick.Invoke();
        }

        /// <summary>Plays the press bounce without a click (keyboard shortcuts, scripted taps).</summary>
        public void Pulse()
        {
            sx.velocity += 2f;
            sy.velocity -= 3f;
        }

        void Update()
        {
            if (face == null) return;
            var theme = FarmTheme.Active;
            float dt = FarmMotion.Delta;
            float tx = 1f, ty = 1f, tSink = 0f;
            if (pressed && IsInteractable()) { tx = 1.05f; ty = 0.9f; tSink = theme.lip * 0.7f; }
            else if (hovered && IsInteractable()) { tx = ty = 1.04f; }
            if (idleBreath > 0f && !pressed && !theme.MotionReduced)
            {
                float b = Mathf.Sin((FarmMotion.Now + breathPhase) * 2.1f) * idleBreath;
                tx += b;
                ty += b;
            }
            sx.Step(tx, theme.springFrequency, theme.springDamping, dt);
            sy.Step(ty, theme.springFrequency, theme.springDamping, dt);
            sink.Step(tSink, theme.springFrequency * 1.6f, 0.8f, dt);
            shake.Step(0f, 7f, 0.25f, dt);
            float leanTarget = pressed && IsInteractable() && !theme.MotionReduced ? -pressSide * 3f : 0f;
            lean.Step(leanTarget, theme.springFrequency, theme.springDamping, dt);
            face.localScale = new Vector3(sx.value, sy.value, 1f);
            face.anchoredPosition = new Vector2(shake.value + pressSide * (sx.value - 1f) * 40f, -sink.value);
            face.localRotation = Quaternion.Euler(0f, 0f, lean.value);
        }

        /// <summary>Changes the label text (uppercased like every button).</summary>
        public void SetText(string text)
        {
            if (label != null) label.text = text?.ToUpperInvariant();
        }
    }

    /// <summary>A progress bar whose fill springs toward <see cref="value"/> (0..1).</summary>
    [AddComponentMenu("")]
    public sealed class FarmMeter : MonoBehaviour
    {
        public RectTransform fill;
        [Tooltip("Fruit Stand: a juice tube instead of a pill fill. The liquid runs its own spring.")]
        public FruitBlast.UI.Liquid.LiquidGraphic liquid;
        [Range(0f, 1f)] public float value;
        UiSpring shown;
        bool snapped;

        public void Set(float v, bool instant = false)
        {
            value = Mathf.Clamp01(v);
            if (liquid != null)
            {
                if (instant || !snapped) liquid.Snap(value);
                else liquid.Fill = value;
                snapped = true;
                return;
            }
            if (instant || !snapped)
            {
                shown.Snap(value);
                snapped = true;
                Apply();
            }
        }

        void Update()
        {
            if (fill == null) return;
            if (shown.Settled(value)) return;
            shown.Step(value, 2.4f, 0.75f, FarmMotion.Delta);
            Apply();
        }

        void Apply()
        {
            if (fill == null) return;
            var parent = (RectTransform)fill.parent;
            float w = parent.rect.width - 6f;
            float min = parent.rect.height - 6f;   // never thinner than a circle
            float v = Mathf.Clamp01(shown.value);
            fill.sizeDelta = new Vector2(v <= 0.001f ? 0f : Mathf.Lerp(min, w, v), fill.sizeDelta.y);
            fill.gameObject.SetActive(v > 0.001f);
        }
    }

    /// <summary>An on/off switch: a pill track and a knob that slides with a spring.</summary>
    [AddComponentMenu("")]
    public sealed class FarmToggle : MonoBehaviour, IPointerClickHandler
    {
        public LostOasis.SDF.SDFRectangle track;
        public RectTransform knob;
        public bool isOn;
        public Action<bool> onChanged;
        UiSpring pos;

        public static FarmToggle Create(Transform parent, string name, bool on)
        {
            var theme = FarmTheme.Active;
            var track = FarmUi.Round(parent, name, theme.IsStand ? theme.leafInk : theme.meadow, FarmUi.Pill);
            track.rectTransform.sizeDelta = new Vector2(150f, 72f);
            track.raycastTarget = true;
            RectTransform knobRt;
            if (theme.IsStand)
            {
                // a felt strip with a sewing button for the knob
                FarmUi.Grain(track, theme.feltTexture, theme.feltGrain);
                FarmUi.Stitch(track, FarmTheme.Alpha(theme.feltCream, 0.8f), 2.5f, 7f, 8f, 6f);
                FarmUi.InnerShadow(track, FarmTheme.Alpha(theme.inkDark, 0.3f), new Vector2(0f, -3f), 5f);
                knobRt = SewingButton(track.transform, 58f).rectTransform;
            }
            else
            {
                FarmUi.Outline(track, theme.outline, 5f);
                FarmUi.InnerShadow(track, FarmTheme.Alpha(theme.woodDark, 0.35f), new Vector2(0f, -4f), 6f);
                var knob = FarmUi.Circle(track.transform, "Knob", theme.cream, 56f);
                FarmUi.Outline(knob, theme.outline, 5f);
                FarmUi.Pillow(knob, 10f, 0.4f);
                FarmUi.Shadow(knob, FarmTheme.Alpha(theme.woodDark, 0.35f), new Vector2(0f, -4f), 0f);
                knobRt = knob.rectTransform;
            }
            var t = track.gameObject.AddComponent<FarmToggle>();
            t.track = track;
            t.knob = knobRt;
            t.isOn = on;
            t.pos.Snap(on ? 1f : 0f);
            t.Apply();
            return t;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            isOn = !isOn;
            Sfx.Play(Cue.UiToggle);
            onChanged?.Invoke(isOn);
        }

        public void SetWithoutNotify(bool on)
        {
            isOn = on;
            pos.Snap(on ? 1f : 0f);
            Apply();
        }

        void Update()
        {
            float target = isOn ? 1f : 0f;
            if (pos.Settled(target)) return;
            pos.Step(target, 5f, 0.55f, FarmMotion.Delta);
            Apply();
        }

        void Apply()
        {
            if (knob == null || track == null) return;
            knob.anchorMin = knob.anchorMax = new Vector2(0.5f, 0.5f);
            knob.anchoredPosition = new Vector2(Mathf.Lerp(-38f, 38f, pos.value), 0f);
            // vertex colour tint: no new material per state
            track.color = Color.Lerp(FarmTheme.Active.IsStand ? new Color(0.62f, 0.52f, 0.42f, 1f) : new Color(0.78f, 0.62f, 0.5f, 1f), Color.white, Mathf.Clamp01(pos.value));
        }

        /// <summary>A four-hole sewing button (Fruit Stand knobs).</summary>
        public static LostOasis.SDF.SDFRectangle SewingButton(Transform parent, float size)
        {
            var theme = FarmTheme.Active;
            var b = FarmUi.Circle(parent, "Knob", theme.labelPaper, size);
            FarmUi.Outline(b, FarmTheme.Alpha(theme.inkDark, 0.55f), 3f);
            FarmUi.Print(b, new Vector2(1.5f, -1.5f));
            FarmUi.Shadow(b, FarmTheme.Alpha(theme.inkDark, 0.35f), new Vector2(0f, -4f), 2f);
            var rim = FarmUi.Circle(b.transform, "Rim", new Color(1f, 1f, 1f, 0f), size * 0.74f);
            FarmUi.Place(rim.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.74f, size * 0.74f));
            FarmUi.Outline(rim, FarmTheme.Alpha(theme.inkDark, 0.25f), 2f);
            for (int i = 0; i < 4; i++)
            {
                var hole = FarmUi.Circle(b.transform, "Hole", FarmTheme.Alpha(theme.inkDark, 0.55f), size * 0.12f);
                FarmUi.Place(hole.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i % 2 == 0 ? -1f : 1f) * size * 0.12f, (i < 2 ? -1f : 1f) * size * 0.12f), new Vector2(size * 0.12f, size * 0.12f));
            }
            return b;
        }
    }

    /// <summary>A horizontal slider (volumes): drag or tap anywhere on the track.</summary>
    [AddComponentMenu("")]
    public sealed class FarmSlider : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob;
        public FarmMeter meter;
        public float value;
        public Action<float> onChanged;
        public Action onReleased;

        public static FarmSlider Create(Transform parent, string name, float width, float value)
        {
            var theme = FarmTheme.Active;
            var meter = FarmUi.Meter(parent, name, theme.meadow, 40f);
            var rt = (RectTransform)meter.transform;
            rt.sizeDelta = new Vector2(width, 40f);
            var hit = FarmUi.Rect(rt, "Hit");
            FarmUi.Stretch(hit, -20f, -30f, -20f, -30f);
            hit.gameObject.AddComponent<UiHitArea>();
            LostOasis.SDF.SDFRectangle knob;
            if (theme.IsStand) knob = FarmToggle.SewingButton(rt, 70f);
            else
            {
                knob = FarmUi.Circle(rt, "Knob", theme.cream, 70f);
                FarmUi.Outline(knob, theme.outline, 5f);
                FarmUi.Pillow(knob, 12f, 0.4f);
                FarmUi.Shadow(knob, FarmTheme.Alpha(theme.woodDark, 0.35f), new Vector2(0f, -5f), 0f);
            }
            var s = meter.gameObject.AddComponent<FarmSlider>();
            s.meter = meter;
            s.knob = knob.rectTransform;
            s.SetWithoutNotify(value);
            return s;
        }

        public void SetWithoutNotify(float v)
        {
            value = Mathf.Clamp01(v);
            if (meter != null) meter.Set(value, true);
            PlaceKnob();
        }

        void PlaceKnob()
        {
            if (knob == null) return;
            var rt = (RectTransform)transform;
            knob.anchorMin = knob.anchorMax = new Vector2(0f, 0.5f);
            knob.anchoredPosition = new Vector2(value * rt.rect.width, 0f);
        }

        void LateUpdate() => PlaceKnob();

        public void OnPointerDown(PointerEventData e) => DragTo(e);
        public void OnDrag(PointerEventData e) => DragTo(e);

        public void OnPointerUp(PointerEventData e)
        {
            Sfx.Play(Cue.UiToggle);
            onReleased?.Invoke();
        }

        void DragTo(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local)) return;
            float v = Mathf.Clamp01((local.x - rt.rect.xMin) / Mathf.Max(1f, rt.rect.width));
            if (Mathf.Approximately(v, value)) return;
            value = v;
            if (meter != null) meter.Set(value, true);
            PlaceKnob();
            onChanged?.Invoke(value);
        }
    }

    /// <summary>Kicks a scale spring: counters swell when their number changes.</summary>
    [AddComponentMenu("")]
    public sealed class UiPunch : MonoBehaviour
    {
        UiSpring s = new UiSpring(1f);
        Vector3 baseScale = Vector3.one;
        bool active;

        void Awake() => baseScale = transform.localScale;

        public void Punch(float amount = 0.18f)
        {
            if (!active) baseScale = transform.localScale;
            active = true;
            s.velocity += amount * 18f;
        }

        void Update()
        {
            if (!active) return;
            s.Step(1f, 4f, 0.35f, FarmMotion.Delta);
            transform.localScale = baseScale * s.value;
            if (s.Settled(1f))
            {
                active = false;
                transform.localScale = baseScale;
            }
        }
    }

    /// <summary>Idle life: a gentle bob and sway (characters, the current map node, badges).</summary>
    [AddComponentMenu("")]
    public sealed class UiFloat : MonoBehaviour
    {
        public float bob = 10f, period = 2.4f, sway = 0f, squash = 0f;
        Vector2 basePos;
        Vector3 baseScale;
        float phase;
        bool captured;

        void OnEnable()
        {
            var rt = (RectTransform)transform;
            if (!captured)
            {
                basePos = rt.anchoredPosition;
                baseScale = rt.localScale;
                captured = true;
            }
            phase = UnityEngine.Random.value * 10f;
        }

        /// <summary>Call after moving the element so the bob is centred on the new spot.</summary>
        public void Rebase()
        {
            var rt = (RectTransform)transform;
            basePos = rt.anchoredPosition;
            baseScale = rt.localScale;
            captured = true;
        }

        void Update()
        {
            if (FarmTheme.Active.MotionReduced) return;
            float t = (FarmMotion.Now + phase) * Mathf.PI * 2f / Mathf.Max(0.1f, period);
            var rt = (RectTransform)transform;
            rt.anchoredPosition = basePos + new Vector2(0f, Mathf.Sin(t) * bob);
            if (sway != 0f) rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(t * 0.5f) * sway);
            if (squash != 0f)
            {
                float q = Mathf.Sin(t * 2f) * squash;
                rt.localScale = new Vector3(baseScale.x * (1f + q), baseScale.y * (1f - q), 1f);
            }
        }
    }
}
