using System.Collections;

using UnityEngine;

namespace LostOasis
{
    public class MultiPageScroller : MonoBehaviour
    {
        public RectTransform childRect;
        public RectTransform[] pages;
        private int[] indices;


        public float speed = 2;
        public float elasticity = 0.3f;
        public float threshold = 300;
        public float pageWidth;
        public float min = -720;
        public float max = 720;

        public int startIndex = 0;
        public int minIndex = 0;
        public int maxIndex = 3;

        private void Awake()
        {
            indices = new int[pages.Length];
            for (int i = 0; i < pages.Length; i++)
            {
                indices[i] = i;
                pages[i].localPosition = Vector3.right * GetIndexTargetPosition(i); 
            }
        }

        public int LoopIndex(int index, int dir)
        {
            index += dir;
            return index < minIndex ? maxIndex : index > maxIndex ? minIndex : index;
        }

        public float GetIndexTargetPosition(int index)
        {
            return pageWidth * (index - startIndex);
        }


        public float MakeMultiple(float a)
        {
            float b = pageWidth;
            return Mathf.Round(a / b) * b;
        }

        private void SlackCheck()
        {

            float xDiff = childRect.localPosition.x;
            Shift(xDiff);
        }

        public void GoTo(int index)
        {
            StopAllCoroutines();
            _ = StartCoroutine(Slack(childRect, -GetIndexTargetPosition(index)));
        }

        private void Shift(float xDiff)
        {
            float xDir = Mathf.Sign(xDiff);
            if (xDir == 0) return;

            StopAllCoroutines();
            //int i = 0;
            //foreach (var item in pages)
            //{
            //    float position = item.localPosition.x;
            //    float target = position;

            //    // if moved greater than threshold, cycle week pages and shift week accordingly
            //    if (Mathf.Abs(xDiff) >= threshold)
            //    {
            //        indices[i] = LoopIndex(indices[i], (int)xDir);
            //        target = GetIndexTargetPosition(indices[i]);
            //        _ = StartCoroutine(Slack(item, target));
            //    }

            //    i++;
            //}

        }

        IEnumerator Slack(RectTransform rect, float target)
        {
            float elasticity = this.elasticity;

            if (elasticity <= 0)
            {
                rect.localPosition = new Vector3()
                {
                    x = target,
                    y = rect.localPosition.y,
                    z = rect.localPosition.z
                };
                yield break;
            }

            float time = 0;
            var targetVector = rect.localPosition;
            float start = targetVector.x;
            while (time < elasticity)
            {
                time += Time.deltaTime;
                rect.localPosition = new Vector3()
                {
                    x = Mathf.Lerp(start, target, time / elasticity),
                    y = targetVector.y,
                    z = targetVector.z
                };

                yield return new WaitForEndOfFrame();
            }
            yield break;
        }
    }
}