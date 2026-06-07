using UnityEngine;
using UnityEngine.UI;

namespace Game.QOL
{
    public class ImageUtility : MonoBehaviour
    {
        public Graphic graphic;
        public float maxAlpha = 1f;

        public void FloatAlpha(float value)
        {
            var c = graphic.color;
            c.a = Mathf.Lerp(0, maxAlpha, value);
            graphic.color = c;
        }
        public void OneMinusFloatAlpha(float value)
        {
            var c = graphic.color;
            c.a = Mathf.Lerp(0, maxAlpha, 1.0f - value);
            graphic.color = c;
        }
    }
}