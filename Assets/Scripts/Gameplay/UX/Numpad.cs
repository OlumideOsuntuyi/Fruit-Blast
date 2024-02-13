using System.Collections;

using TMPro;

using UnityEngine;
using UnityEngine.Events;

namespace FruitBlast
{
    public class Numpad : MonoBehaviour
    {
        [SerializeField] private int _number = 0;
        public int maximum = 999999;
        public int number
        {
            get
            {
                return _number;
            }
            set
            {
                value = Mathf.Clamp(value, 0, maximum);
                if(value != _number)
                {
                    OnValueChanged(value);
                }
            }
        }
        public TMP_Text number_display;
        public UnityEvent onEnter;
        public UnityEvent onValueChanged;
        private void OnEnable()
        {
            number = 0;
        }
        public void OnNumberClick(int  number)
        {

        }
        public void OnBackspace()
        {

        }
        public void OnEnter()
        {
            onEnter?.Invoke();
        }
        void OnValueChanged(int post)
        {
            _number = post;
            onValueChanged?.Invoke();
            number_display.text = StaticShortcuts.AddCommasToNumber(_number);
        }
    }
}