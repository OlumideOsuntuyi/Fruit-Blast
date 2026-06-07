using System;
using System.Collections;
using System.Collections.Generic;

using Core;

using TLab.UI.SDF;

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LostOasis
{
    /// <summary>
    /// Manages a group of UI buttons with active/inactive color states,
    /// optional smooth cross-fade transitions, per-slot callbacks, and
    /// "on-element" visibility toggling.
    ///
    /// Auto-populate mode fills slot lists automatically from child
    /// GameObjects so you never have to wire them up by hand.
    ///
    /// Prefer driving selection through <see cref="Select"/> or the
    /// <see cref="Current"/> property rather than writing directly to the
    /// serialized backing field — doing so fires events and transitions.
    /// </summary>
    [ExecuteAlways]
    public class UIButtonGroup : MonoBehaviour
    {
        // ── Auto Populate ────────────────────────────────────────────────────

        /// <summary>How children are mapped into slots when auto-populate is used.</summary>
        public enum AutoPopulateMode
        {
            /// <summary>
            /// Each direct child that has a <see cref="Graphic"/> component
            /// becomes one entry in the flat <c>_buttons</c> list.
            /// </summary>
            DirectGraphics,

            /// <summary>
            /// Each direct child becomes one <see cref="GraphicGroup"/> in
            /// <c>_graphicGroups</c>, containing every <see cref="Graphic"/>
            /// found anywhere in that child's subtree.
            /// </summary>
            ChildGraphicGroups,

            /// <summary>
            /// Same as <see cref="ChildGraphicGroups"/> but also fills
            /// <c>_onGraphicElements</c> by looking for a child named
            /// <c>"On"</c> (case-insensitive) inside each slot child.
            /// </summary>
            ChildGraphicGroupsWithOnElements,
        }

        [Header("Auto Populate")]
        [Tooltip("Re-run RefreshFromChildren() every time OnValidate fires (Inspector changes or recompile).")]
        [SerializeField] private bool _autoPopulate;

        [Tooltip("How child GameObjects are mapped to slots when auto-populating.")]
        [SerializeField] private AutoPopulateMode _autoPopulateMode = AutoPopulateMode.DirectGraphics;

        // ── Button Sources ────────────────────────────────────────────────────

        [Header("Button Sources")]
        [Tooltip("Flat list of individual Graphic buttons (one per slot).")]
        [SerializeField] private List<Graphic> _buttons;

        [Tooltip("Groups of graphics treated as a single logical button slot.")]
        [SerializeField] private List<GraphicGroup> _graphicGroups;

        [Tooltip("Graphics shown only when their corresponding slot is selected.")]
        [SerializeField] private List<GraphicGroup> _onGraphicElements;

        // ── Colors ────────────────────────────────────────────────────────────

        [Header("Colors")]
        [SerializeField] private Color _activeColor = Color.white;
        [SerializeField] private Color _inactiveColor = new Color(1f, 1f, 1f, 0.35f);

        [Tooltip("Optional per-button multiplicative tint applied on top of the active color. " +
                 "Length must match the button / group list to take effect.")]
        [SerializeField] private Color[] _activeColorsTint;

        // ── State ─────────────────────────────────────────────────────────────

        [Header("State")]
        [SerializeField] private int _current;

        // ── Transition ────────────────────────────────────────────────────────

        [Header("Transition")]
        [Tooltip("Duration in seconds for color cross-fades. Set to 0 for instant snap.")]
        [SerializeField, Range(0f, 1f)] private float _transitionDuration = 0.15f;

        // ── Events ────────────────────────────────────────────────────────────

        [Header("Events")]
        [SerializeField] private UnityEvent _onValueChanged;
        [SerializeField] private UnityEvent<int> _onSelected;

        [Tooltip("Per-slot callbacks invoked with true for the active slot, false for all others.")]
        [SerializeField] private UnityEvent<bool>[] _callbacks;

        // ── Options ───────────────────────────────────────────────────────────

        [Header("Options")]
        [Tooltip("When true, the flat _buttons list is not recolored (useful when groups handle visuals).")]
        [SerializeField] private bool _skipButtonColorUpdate;

        // ── Runtime State ─────────────────────────────────────────────────────

        private int _prev = -1;
        private Coroutine[] _transitionSlots;

        // ── Public API ────────────────────────────────────────────────────────

        /// <summary>
        /// Index of the currently selected slot. Setting this fires all
        /// events, transitions, and callbacks exactly as <see cref="Select"/> does.
        /// </summary>
        public int Current
        {
            get => _current;
            set => Select(value);
        }

        /// <summary>Highest valid slot index across all registered button sources. -1 when empty.</summary>
        public int Max
        {
            get
            {
                int bc = _buttons?.Count ?? 0;
                int gc = _graphicGroups?.Count ?? 0;
                int count = Mathf.Max(bc, gc);
                return count > 0 ? count - 1 : -1;
            }
        }

        /// <summary>Number of registered slots (0 when empty).</summary>
        public int SlotCount => Max + 1;

        // Legacy uppercase alias kept for backward compatibility.
        public int MAX => Max;

        // ── Unity Messages ────────────────────────────────────────────────────

        private void OnEnable()
        {
            _prev = -1;
            ApplyImmediate(Mathf.Clamp(_current, 0, Mathf.Max(0, Max)));
        }

        private void OnDisable()
        {
            StopAllTransitions();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_autoPopulate)
                RefreshFromChildren();

            _current = Mathf.Clamp(_current, 0, Mathf.Max(0, Max));
            ApplyImmediate(_current);
        }
#endif

        // ── Auto Populate ─────────────────────────────────────────────────────

        /// <summary>
        /// Scans direct children and fills the appropriate slot list(s)
        /// according to <see cref="_autoPopulateMode"/>.
        /// Safe to call at runtime — lists are rebuilt from scratch each time.
        /// </summary>
        public void RefreshFromChildren()
        {
            switch (_autoPopulateMode)
            {
                case AutoPopulateMode.DirectGraphics:
                    RefreshDirectGraphics();
                    break;

                case AutoPopulateMode.ChildGraphicGroups:
                    RefreshChildGroups(fillOnElements: false);
                    break;

                case AutoPopulateMode.ChildGraphicGroupsWithOnElements:
                    RefreshChildGroups(fillOnElements: true);
                    break;
            }
        }

        private void RefreshDirectGraphics()
        {
            _buttons ??= new List<Graphic>();
            _buttons.Clear();

            foreach (Transform child in transform)
            {
                // Skip inactive children so hidden template objects are ignored.
                if (!child.gameObject.activeSelf) continue;

                var g = child.GetComponent<Graphic>();
                if (g != null) _buttons.Add(g);
            }
        }

        private void RefreshChildGroups(bool fillOnElements)
        {
            _graphicGroups ??= new List<GraphicGroup>();
            _graphicGroups.Clear();

            if (fillOnElements)
            {
                _onGraphicElements ??= new List<GraphicGroup>();
                _onGraphicElements.Clear();
            }

            foreach (Transform child in transform)
            {
                if (!child.gameObject.activeSelf) continue;

                var mainGraphics = new List<Graphic>();
                var onGraphics = new List<Graphic>();

                // Graphic directly on the slot root.
                var direct = child.GetComponent<Graphic>();
                if (direct != null) mainGraphics.Add(direct);

                // Walk sub-children — split off any named "On" as on-elements.
                foreach (Transform sub in child)
                {
                    bool isOnChild = fillOnElements &&
                                     sub.name.Equals("On", StringComparison.OrdinalIgnoreCase);

                    var subGraphics = sub.GetComponentsInChildren<Graphic>(true);
                    if (isOnChild) onGraphics.AddRange(subGraphics);
                    else mainGraphics.AddRange(subGraphics);
                }

                if (mainGraphics.Count > 0)
                    _graphicGroups.Add(new GraphicGroup
                    {
                        label = child.name,
                        graphics = mainGraphics.ToArray(),
                    });

                if (fillOnElements)
                    _onGraphicElements.Add(new GraphicGroup
                    {
                        label = child.name + " [On]",
                        graphics = onGraphics.ToArray(),
                    });
            }
        }

        // ── Selection ─────────────────────────────────────────────────────────

        /// <summary>Select a slot by index, clamped to the valid range.</summary>
        public void Select(int index)
        {
            if (Max < 0) return;

            index = Mathf.Clamp(index, 0, Max);
            _current = index;

            if (_prev == _current) return;
            _prev = _current;

            if (Application.isPlaying && _transitionDuration > 0f)
                ApplyWithTransition(_current);
            else
                ApplyImmediate(_current);

            FireCallbacks(_current);
            _onValueChanged?.Invoke();
            _onSelected?.Invoke(_current);
        }

        /// <summary>Select a slot by Graphic reference.</summary>
        public void Click(Graphic graphic)
        {
            if (_buttons == null) return;
            int idx = _buttons.IndexOf(graphic);
            if (idx >= 0) Select(idx);
        }

        /// <summary>Convenience overload for Image references.</summary>
        public void Click(Image image) => Click(image as Graphic);

        /// <summary>Select a slot by index (alias for <see cref="Select"/>).</summary>
        public void Click(int index) => Select(index);

        /// <summary>Advance to the next slot, wrapping around to 0.</summary>
        public void Next()
        {
            if (Max < 0) return;
            Select((_current + 1) % (Max + 1));
        }

        /// <summary>Go back to the previous slot, wrapping around to Max.</summary>
        public void Prev()
        {
            if (Max < 0) return;
            Select((_current - 1 + Max + 1) % (Max + 1));
        }

        /// <summary>Sync selection from a <see cref="ScreenControl"/>.</summary>
        public void SetToScreenControl(ScreenControl ctrl) => Select(ctrl.active_box);

        // ── Color Application — Immediate ─────────────────────────────────────

        private void ApplyImmediate(int selected)
        {
            ApplyButtonsImmediate(selected);
            ApplyGroupsImmediate(selected);
            ApplyOnElements(selected);
        }

        private void ApplyButtonsImmediate(int selected)
        {
            if (_skipButtonColorUpdate || _buttons == null) return;

            for (int i = 0; i < _buttons.Count; i++)
            {
                Color target = (i == selected) ? GetActiveColor(i, _buttons.Count) : _inactiveColor;
                SetGraphicColor(_buttons[i], target);
            }
        }

        private void ApplyGroupsImmediate(int selected)
        {
            if (_graphicGroups == null) return;

            for (int i = 0; i < _graphicGroups.Count; i++)
            {
                Color target = (i == selected) ? _activeColor : _inactiveColor;
                SetGroupColor(_graphicGroups[i], target);
            }
        }

        // ── Color Application — Animated ──────────────────────────────────────

        private void ApplyWithTransition(int selected)
        {
            RebuildTransitionArray();

            if (!_skipButtonColorUpdate && _buttons != null)
            {
                for (int i = 0; i < _buttons.Count; i++)
                {
                    Color target = (i == selected) ? GetActiveColor(i, _buttons.Count) : _inactiveColor;
                    RestartRoutine(i, TransitionGraphic(_buttons[i], target));
                }
            }

            if (_graphicGroups != null)
            {
                int offset = _buttons?.Count ?? 0;
                for (int i = 0; i < _graphicGroups.Count; i++)
                {
                    Color target = (i == selected) ? _activeColor : _inactiveColor;
                    RestartRoutine(offset + i, TransitionGroup(_graphicGroups[i], target));
                }
            }

            ApplyOnElements(selected);
        }

        private IEnumerator TransitionGraphic(Graphic g, Color target)
        {
            if (g == null) yield break;

            Color start = GetCurrentColor(g);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / _transitionDuration)
            {
                SetGraphicColor(g, Color.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
            SetGraphicColor(g, target);
        }

        private IEnumerator TransitionGroup(GraphicGroup group, Color target)
        {
            if (group?.graphics == null) yield break;

            var starts = new Color[group.graphics.Length];
            for (int i = 0; i < group.graphics.Length; i++)
                starts[i] = GetCurrentColor(group.graphics[i]);

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / _transitionDuration)
            {
                float ease = Mathf.SmoothStep(0f, 1f, t);
                for (int i = 0; i < group.graphics.Length; i++)
                    SetGraphicColor(group.graphics[i], Color.Lerp(starts[i], target, ease));
                yield return null;
            }
            SetGroupColor(group, target);
        }

        // ── On-Element Visibility ─────────────────────────────────────────────

        private void ApplyOnElements(int selected)
        {
            if (_onGraphicElements == null) return;

            for (int i = 0; i < _onGraphicElements.Count; i++)
            {
                var group = _onGraphicElements[i];
                if (group?.graphics == null) continue;

                bool active = (i == selected);
                foreach (var g in group.graphics)
                    g?.gameObject.SetActive(active);
            }
        }

        // ── Callbacks ─────────────────────────────────────────────────────────

        private void FireCallbacks(int selected)
        {
            if (_callbacks == null) return;

            int slotCount = Mathf.Max(_buttons?.Count ?? 0, _graphicGroups?.Count ?? 0);
            int count = Mathf.Min(_callbacks.Length, slotCount);

            for (int i = 0; i < count; i++)
                _callbacks[i]?.Invoke(i == selected);
        }

        // ── Coroutine Bookkeeping ─────────────────────────────────────────────

        private void RebuildTransitionArray()
        {
            int total = (_buttons?.Count ?? 0) + (_graphicGroups?.Count ?? 0);
            if (_transitionSlots == null || _transitionSlots.Length != total)
                _transitionSlots = new Coroutine[total];
        }

        private void RestartRoutine(int slot, IEnumerator routine)
        {
            if (_transitionSlots[slot] != null)
                StopCoroutine(_transitionSlots[slot]);

            if (!gameObject.activeInHierarchy) return;

            _transitionSlots[slot] = StartCoroutine(routine);
        }

        private void StopAllTransitions()
        {
            if (_transitionSlots == null) return;
            foreach (var c in _transitionSlots)
                if (c != null) StopCoroutine(c);
        }

        // ── Static Graphic Helpers ────────────────────────────────────────────

        private Color GetActiveColor(int index, int total)
        {
            Color c = _activeColor;
            if (_activeColorsTint != null && _activeColorsTint.Length == total)
                c *= _activeColorsTint[index];
            return c;
        }

        private static void SetGraphicColor(Graphic g, Color c)
        {
            if (g == null) return;
            if (g is SDFQuad quad)
            {
                if(quad.shadow || quad.outline)
                {
                    quad.color = c;
                }
                else
                {
                    quad.fillColor = c;
                }
            }
            else g.color = c;
        }

        private static Color GetCurrentColor(Graphic g)
        {
            if (g is SDFQuad quad && !(quad.shadow || quad.outline)) return quad.fillColor;
            return g != null ? g.color : Color.clear;
        }

        private static void SetGroupColor(GraphicGroup group, Color c)
        {
            if (group?.graphics == null) return;
            foreach (var g in group.graphics)
                SetGraphicColor(g, c);
        }

        // ── Nested Types ──────────────────────────────────────────────────────

        [Serializable]
        public class GraphicGroup
        {
            [Tooltip("Display label shown in the Inspector (does not affect runtime behaviour).")]
            public string label;

            [Tooltip("All graphics belonging to this logical slot.")]
            public Graphic[] graphics;
        }
    }
}