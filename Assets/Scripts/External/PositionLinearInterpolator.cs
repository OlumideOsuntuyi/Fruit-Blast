using System.Collections;

using UnityEngine;
using UnityEngine.Events;

namespace Game.Shooter.Dart
{
    [ExecuteInEditMode]
    public class PositionLinearInterpolator : MonoBehaviour
    {
        public RectTransform rect;

        public Vector2[] positions;
        public Vector2[] minOffsets;
        public Vector2[] maxOffsets;
        public Vector2[] minAnchors;
        public Vector2[] maxAnchors;
        public Vector2[] pivots;
        public Vector3[] scale;
        public Vector3[] sizeDeltas;
        public bool update;
        public bool useOffsets;
        public bool useSizeDelta;
        public bool scaleAlongside;
        public AnimationCurve curve = AnimationCurve.Linear(0, 0, 1, 1);
        [Range(0, 1)] public float range;

        [SerializeField] private float lastCurrent;
        [SerializeField, Tooltip("Disable to record rect values")] private bool rectLastFrame;

        public float transitionDuration = 0.3f;
        public UnityEvent<float> OnValueUpdated;
        private void Awake()
        {
            lastCurrent = -1;
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (!rectLastFrame && !Application.isPlaying)
            {
                if (rect)
                {
                    rectLastFrame = true;
                    minOffsets = new Vector2[2]
                    {
                        rect.offsetMin, rect.offsetMax
                    };
                    maxOffsets = new Vector2[2]
                    {
                        rect.offsetMax, rect.offsetMax
                    };
                    minAnchors = new Vector2[2]
                    {
                        rect.anchorMin, rect.anchorMin
                    };
                    maxAnchors = new Vector2[2]
                    {
                        rect.anchorMax, rect.anchorMax
                    };
                    pivots = new Vector2[2]
                    {
                        rect.pivot, rect.pivot
                    };
                    positions = new Vector2[2]
                    {
                        rect.anchoredPosition, rect.anchoredPosition
                    };

                    scale = new Vector3[2]
                    {
                        rect.localScale, rect.localScale
                    };

                    sizeDeltas = new Vector3[2]
                    {
                        rect.sizeDelta, rect.sizeDelta
                    };

                    rectLastFrame = true;
                }
            }
#endif

            if (!update || lastCurrent == this.range)
            {
                if (!update && lastCurrent != -1)
                {
                    lastCurrent = -1;
                }
                return;
            }

            float range = curve.Evaluate(this.range);

            if(scaleAlongside)
            {
                rect.localScale = Vector3.Lerp(scale[0], scale[1], range);
            }


            if (!useOffsets)
            {
                rect.anchoredPosition = Vector2.Lerp(positions[0], positions[1], range);
                rect.anchorMin = Vector2.Lerp(minAnchors[0], minAnchors[1], range);
                rect.anchorMax = Vector2.Lerp(maxAnchors[0], maxAnchors[1], range);
                rect.pivot = Vector2.Lerp(pivots[0], pivots[1], range);
            }
            else
            {
                rect.offsetMin = Vector2.Lerp(minOffsets[0], minOffsets[1], range);
                rect.offsetMax = Vector2.Lerp(maxOffsets[0], maxOffsets[1], range);
                rect.anchorMin = Vector2.Lerp(minAnchors[0], minAnchors[1], range);
                rect.anchorMax = Vector2.Lerp(maxAnchors[0], maxAnchors[1], range);
                rect.pivot = Vector2.Lerp(pivots[0], pivots[1], range);
            }

            if(useSizeDelta)
            {
                rect.sizeDelta = Vector2.Lerp(sizeDeltas[0], sizeDeltas[1], range);
            }

            lastCurrent = range;
            OnValueUpdated.Invoke(this.range);
        }

        public void SetRange(float range)
        {
            lastCurrent = float.NegativeInfinity;
            this.range = range;
            range = curve.Evaluate(this.range);


            if (!useOffsets)
            {
                rect.anchoredPosition = Vector2.Lerp(positions[0], positions[1], range);
            }
            else
            {
                rect.offsetMin = Vector2.Lerp(minOffsets[0], minOffsets[1], range);
                rect.offsetMax = Vector2.Lerp(maxOffsets[0], maxOffsets[1], range);
                rect.anchorMin = Vector2.Lerp(minAnchors[0], minAnchors[1], range);
                rect.anchorMax = Vector2.Lerp(maxAnchors[0], maxAnchors[1], range);
                rect.pivot = Vector2.Lerp(pivots[0], pivots[1], range);
            }

            if (useSizeDelta)
            {
                rect.sizeDelta = Vector2.Lerp(sizeDeltas[0], sizeDeltas[1], range);
            }

            OnValueUpdated.Invoke(this.range);
            lastCurrent = range;
        }

        public void SetOneMinusRange(float range)
        {
            this.range = 1f - range;
        }

        public void Open() => Open(transitionDuration);
        public void Close() => Close(transitionDuration);
        public void Toggle() => Toggle(transitionDuration);
        public bool opening;
        public bool closing;
        public void Open(float duration)
        {
            if (opening) return;
            opening = true;
            StopAllCoroutines();
            _ = StartCoroutine(OnTransition(range, 0, duration));
        }

        public void Close(float duration)
        {
            if (closing) return;
            closing = true;
            StopAllCoroutines();
            _ = StartCoroutine(OnTransition(range, 1, duration));
        }

        public void Toggle(float duration)
        {
            StopAllCoroutines();
            _ = StartCoroutine(MegaUtils.OnTransition(range, range > 0.5f ? 0f : 1f, duration, r =>
            {
                SetRange(r);
            }));
        }

        public void Return()
        {
            bool isOpen = range < 0.5f;
            if (isOpen) Close();
            else Open();
        }


        IEnumerator OnTransition(float start, float end, float duration)
        {
            float time = 0;
            while(time < duration)
            {
                time += Time.deltaTime;
                SetRange(Mathf.Lerp(start, end, time / duration));
                yield return new WaitForEndOfFrame();
            }
            opening = false; closing = false;
            yield break;
        }
    }
}