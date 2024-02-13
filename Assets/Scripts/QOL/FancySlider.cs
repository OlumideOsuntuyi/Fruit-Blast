using TMPro;

using UnityEngine;
using UnityEngine.UI;

namespace QOL
{
    [ExecuteAlways]
    public class FancySlider : MonoBehaviour
    {
        public Slider slider;
        public ProgressBar progressBar;
        public TMP_Text text;

        private float prev;
        private void Start()
        {
            Refresh();
        }
        private void Update()
        {
            if(prev != slider.value)
            {
                Refresh();
            }
        }
        void Refresh()
        {
            prev = slider.value;
            if(progressBar)
            {
                progressBar.currentValue = prev;
            }
            if(text)
            {
                text.text = $"{Mathf.Round(prev * 100)}%";
            }
        }
    }
}