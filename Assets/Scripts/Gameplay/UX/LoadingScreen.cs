using System;
using System.Collections;

using TMPro;

using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Events;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace LostOasis
{
    [DefaultExecutionOrder(-10)]
    public class LoadingScreen : Singleton<LoadingScreen>
    {
        public bool IsOpen => _opened;

        [Header("Panel")]
        [Tooltip("Child GameObject holding all UI. This is what gets enabled/disabled. " +
                 "The LoadingScreen root stays perpetually active.")]
        public GameObject panel;

        [Header("Timing")]
        public float openTime = 0.5f;
        public float closeTime = 0.5f;

        [Header("UI")]
        public TMP_Text label;
        public AssetReference tipsAsset;
        public ProgressBar progressBar;

        [Header("Events")]
        public UnityEvent onOpen;
        public UnityEvent onClose;
        public UnityEvent<float> onProgress;

        // ── Private state ─────────────────────────────────────────────
        float _progress;
        bool _opened;
        string[] _tips;
        Coroutine _active;

        // ─────────────────────────────────────────────────────────────
        void Awake()
        {
            // Root stays alive forever; only the panel toggles.
            if (panel == null)
                Debug.LogError("[LoadingScreen] 'panel' is not assigned. " +
                               "Assign the child GameObject that holds the UI.", this);
            else
                panel.SetActive(false);
        }

        void OnDestroy()
        {
            if (_active != null) StopCoroutine(_active);
        }

        // ── Public API ────────────────────────────────────────────────

        public void Open() => Restart(OpenRoutine());
        public void OpenFor(float duration) => Restart(OpenForRoutine(duration));
        public void OpenAfter(float delay) => Restart(OpenAfterRoutine(delay));
        public void Close() => Restart(CloseRoutine());
        public void CloseAfter(float delay) => Restart(CloseAfterRoutine(delay));

        /// <summary>
        /// Open, hold for <paramref name="openedFor"/> seconds with progress
        /// ticking 0→1, then close. Both callbacks are optional.
        /// </summary>
        public void OpenThenCloseAfter(float openedFor,
                                       Action onOpenCallback = null,
                                       Action onCloseCallback = null)
            => Restart(OpenThenCloseAfterRoutine(openedFor, onOpenCallback, onCloseCallback));

        public void SetProgress(float value)
        {
            _progress = Mathf.Clamp01(value);
            progressBar?.Set(_progress);
            onProgress?.Invoke(_progress);
        }

        // ── Coroutine management ──────────────────────────────────────

        void Restart(IEnumerator routine)
        {
            if (_active != null) StopCoroutine(_active);
            _active = StartCoroutine(routine);
        }

        // ── Coroutines ────────────────────────────────────────────────

        IEnumerator OpenRoutine()
        {
            panel.SetActive(true);
            yield return TimedRoutine(openTime);
            _opened = true;
            onOpen?.Invoke();
            ShowRandomTip();
        }

        IEnumerator OpenForRoutine(float duration)
        {
            yield return OpenRoutine();
            yield return TimedRoutine(duration);
            yield return CloseRoutine();
        }

        IEnumerator OpenAfterRoutine(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            yield return OpenRoutine();
        }

        IEnumerator CloseRoutine()
        {
            if (panel == null || !panel.activeSelf) yield break;

            yield return TimedRoutine(closeTime);
            _opened = false;
            panel.SetActive(false);
            onClose?.Invoke();
        }

        IEnumerator CloseAfterRoutine(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            yield return CloseRoutine();
        }

        IEnumerator OpenThenCloseAfterRoutine(float openedFor,
                                              Action onOpenCallback,
                                              Action onCloseCallback)
        {
            yield return OpenRoutine();
            onOpenCallback?.Invoke();

            yield return TimedRoutine(openedFor);

            yield return CloseRoutine();
            onCloseCallback?.Invoke();
        }

        /// <summary>
        /// Counts <paramref name="duration"/> seconds in real time, firing
        /// <see cref="SetProgress"/> every frame from 0 → 1.
        /// </summary>
        IEnumerator TimedRoutine(float duration)
        {
            if (duration <= 0f)
            {
                SetProgress(1f);
                yield break;
            }

            float elapsed = 0f;
            SetProgress(0f);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                SetProgress(elapsed / duration);
                yield return null;
            }

            SetProgress(1f);
        }

        // ── Tips ──────────────────────────────────────────────────────

        void ShowRandomTip()
        {
            if (_tips != null) { ApplyTip(); return; }

            if (tipsAsset == null || !tipsAsset.RuntimeKeyIsValid())
            {
                Debug.LogWarning("[LoadingScreen] tipsAsset is null or has an invalid key.");
                return;
            }

            Addressables.LoadAssetAsync<TextAsset>(tipsAsset).Completed += handle =>
            {
                if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
                {
                    Debug.LogWarning("[LoadingScreen] Failed to load tips asset.");
                    return;
                }

                _tips = Array.FindAll(
                    handle.Result.text.Split(new[] { '\r', '\n' }),
                    s => !string.IsNullOrWhiteSpace(s)
                );

                ApplyTip();
            };
        }

        void ApplyTip()
        {
            if (label == null)
            {
                Debug.LogWarning("[LoadingScreen] label is not assigned.");
                return;
            }

            label.text = (_tips == null || _tips.Length == 0)
                ? string.Empty
                : _tips[UnityEngine.Random.Range(0, _tips.Length)].Trim();
        }
    }
}