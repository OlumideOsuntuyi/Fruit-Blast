using Core.Audio;

using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Binds a UI <see cref="Slider"/> to an <see cref="AudioChannel"/>'s volume —
/// fully bidirectional and event-driven (no Update loop, no polling overhead).
///
/// • Slider → Channel : slider's <c>onValueChanged</c> calls
///   <see cref="AudioSystem.SetChannelVolume"/>.
///
/// • Channel → Slider : <see cref="AudioChannel.OnVolumeChanged"/> drives the
///   slider so every linked slider on the same channel stays in sync automatically.
///
/// Multiple components targeting the same channel all stay in sync because they
/// all subscribe to the same channel event.
/// </summary>
[RequireComponent(typeof(Slider))]
[AddComponentMenu("Audio/Channel Volume Slider Linkage")]
public class ChannelVolumeSliderLinkage : MonoBehaviour
{
    // ── Inspector ────────────────────────────────────────────────────────────

    [Tooltip("Which audio channel this slider controls.")]
    [SerializeField] private AudioChannelType channelType = AudioChannelType.Music;

    // ── Private state ─────────────────────────────────────────────────────────

    private Slider       _slider;
    private AudioChannel _channel;

    /// <summary>
    /// Re-entrancy guard: prevents an event from the channel writing back to
    /// the slider from triggering a second <c>SetChannelVolume</c> call.
    /// </summary>
    private bool _isSyncing;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        _slider = GetComponent<Slider>();
    }

    /// <summary>
    /// Subscribe when the component (or GameObject) is enabled.
    /// Handles the scene-load case where AudioSystem is ready but the slider
    /// starts disabled, and the re-enable case after toggling a settings panel.
    /// </summary>
    private void OnEnable()
    {
        _channel = AudioSystem.GetChannel(channelType);

        if (_channel == null)
        {
            Debug.LogWarning($"[ChannelVolumeSliderLinkage] Channel '{channelType}' not found. " +
                             "Is AudioSystem in the scene and initialised?", this);
            return;
        }

        // Sync slider to the current channel volume before wiring events,
        // so the slider never shows a stale value on first display.
        SyncSliderToChannel();

        // Channel → Slider (event-driven, no polling)
        _channel.OnVolumeChanged += HandleChannelVolumeChanged;

        // Slider → Channel
        _slider.onValueChanged.AddListener(HandleSliderValueChanged);
    }

    /// <summary>
    /// Unsubscribe when disabled to avoid dangling delegates and null-ref
    /// callbacks if the channel outlives the slider GameObject.
    /// </summary>
    private void OnDisable()
    {
        _slider.onValueChanged.RemoveListener(HandleSliderValueChanged);

        if (_channel != null)
            _channel.OnVolumeChanged -= HandleChannelVolumeChanged;
    }

    // ── Event handlers ────────────────────────────────────────────────────────

    /// <summary>
    /// Called by the Slider's <c>onValueChanged</c> when the user drags it.
    /// Skipped while a channel-initiated sync is in progress.
    /// </summary>
    private void HandleSliderValueChanged(float value)
    {
        if (_isSyncing) return;
        AudioSystem.SetChannelVolume(channelType, value);
    }

    /// <summary>
    /// Called by <see cref="AudioChannel.OnVolumeChanged"/> when code (or another
    /// slider on the same channel) changes the volume.
    /// </summary>
    private void HandleChannelVolumeChanged(float newVolume)
    {
        // Guard prevents the slider write from echoing back as a SetChannelVolume call.
        _isSyncing = true;
        _slider.value = newVolume;
        _isSyncing = false;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void SyncSliderToChannel()
    {
        _isSyncing    = true;
        _slider.value = _channel.RawVolume;
        _isSyncing    = false;
    }

    // ── Editor utility ────────────────────────────────────────────────────────

#if UNITY_EDITOR
    /// <summary>
    /// Exposes the target channel type for the custom editor to read without
    /// reflection.
    /// </summary>
    public  AudioChannelType ChannelType => channelType;
#endif
}
