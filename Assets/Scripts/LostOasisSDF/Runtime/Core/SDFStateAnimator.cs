using UnityEngine;
using UnityEngine.EventSystems;

namespace LostOasis.SDF
{
    /// <summary>
    /// Drops onto any SDF widget and drives its idle/active animation blend from
    /// pointer or selection events. No Animator, no coroutines, no per-frame CPU
    /// once the blend has settled.
    ///
    /// Put it on a button's graphic and the whole press/hover reaction is done.
    /// </summary>
    [AddComponentMenu("UI/Lost Oasis/SDF State Animator", 20)]
    [RequireComponent(typeof(SDFGraphic))]
    public class SDFStateAnimator : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler,
        ISelectHandler, IDeselectHandler
    {
        public enum Trigger { Hover, Press, Select, HoverOrSelect, Manual }

        [SerializeField] Trigger m_Trigger = Trigger.Press;

        [Tooltip("Extra targets driven by the same events - e.g. a star that spins while its ribbon pulses.")]
        [SerializeField] SDFGraphic[] m_AdditionalTargets;

        SDFGraphic m_Graphic;
        bool m_Hover, m_Pressed, m_Selected;

        void Awake() { m_Graphic = GetComponent<SDFGraphic>(); }

        void OnEnable() { Apply(false); }

        public void SetActive(bool active) => Apply(active, true);

        void Refresh()
        {
            bool on;
            switch (m_Trigger)
            {
                case Trigger.Hover:         on = m_Hover; break;
                case Trigger.Press:         on = m_Pressed; break;
                case Trigger.Select:        on = m_Selected; break;
                case Trigger.HoverOrSelect: on = m_Hover || m_Selected; break;
                default:                    return;   // Manual
            }
            Apply(on);
        }

        void Apply(bool on, bool force = false)
        {
            if (m_Graphic == null) m_Graphic = GetComponent<SDFGraphic>();
            if (m_Graphic != null) m_Graphic.SetAnimationActive(on);

            if (m_AdditionalTargets == null) return;
            for (int i = 0; i < m_AdditionalTargets.Length; i++)
                if (m_AdditionalTargets[i] != null)
                    m_AdditionalTargets[i].SetAnimationActive(on);
        }

        public void OnPointerEnter(PointerEventData e) { m_Hover = true;  Refresh(); }
        public void OnPointerExit (PointerEventData e) { m_Hover = false; m_Pressed = false; Refresh(); }
        public void OnPointerDown (PointerEventData e) { m_Pressed = true;  Refresh(); }
        public void OnPointerUp   (PointerEventData e) { m_Pressed = false; Refresh(); }
        public void OnSelect      (BaseEventData e)    { m_Selected = true;  Refresh(); }
        public void OnDeselect    (BaseEventData e)    { m_Selected = false; Refresh(); }
    }
}
