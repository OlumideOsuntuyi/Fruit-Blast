using System.Collections;

using TMPro;

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FruitBlast.Background
{
    public class PhasingScreen : MonoBehaviour
    {
        public bool IsOpen => target.activeSelf;
        public GameObject target, content;
        public GridLayoutGroup gridLayout;
        public float openTime;
        public float closeTime;
        public float nearDistance;
        public float farDistance;
        public TMP_Text[] texts;
        public string[] tips;
        public UnityEvent onOpen, onClose;
        public void OnOpen()
        {
            StopAllCoroutines();
            StartCoroutine(LerpGrid(openTime, farDistance, nearDistance, true));
        }
        public void OnClose()
        {
            StopAllCoroutines();
            StartCoroutine(LerpGrid(closeTime, gridLayout.spacing.x, farDistance, false));
        }
        IEnumerator LerpGrid(float length, float start, float target, bool state)
        {
            float time = 0;
            if (state)
            {
                this.target.SetActive(state);
                content.SetActive(false);
            }
            else
            {
                content.SetActive(false);
                onClose?.Invoke();
            }
            while (time < length)
            {
                time += Time.deltaTime;
                float range = time / length;
                gridLayout.spacing = new Vector2(1, 0) * Mathf.Lerp(start, target, range);
                yield return new WaitForEndOfFrame();
            }
            yield return new WaitForEndOfFrame();
            if (!state)
            {
                this.target.SetActive(state);
                
            }
            else
            {
                content.SetActive(true);
                onOpen?.Invoke();
            }
            yield break;
        }
    }
}