using System.Collections;
using System.IO;

using TMPro;

using UnityEngine;
using UnityEngine.UI;

public class Settings : Singleton<Settings>
{
    public static SettingsData Data => Instance.settings;
    public SettingsData settings;
    [SerializeField] private UIElements UI;
    public string SavePath => Path.Combine(Application.dataPath, "config", "settings.dat");
    private void Awake()
    {
        settings = FileHandler.LoadObject<SettingsData>(SavePath, false);
        InvokeRepeating(nameof(SaveSettings), 1, 10);
    }
    bool opened_ = false;
    internal void Open()
    {
        UI.slider.value = settings.volume;
        opened_ = true;
    }
    private void Update()
    {
        if (opened_)
        {

        }
    }
    internal void Close()
    {
        opened_ = false;
        settings.volume = UI.slider.value;
        settings.sound = settings.volume > 0;
        settings.music = settings.volume > 0;
    }
    public void OnChangeVolumeSlider(Slider slider)
    {
        UI.sliderLabel.text = $"{Mathf.RoundToInt(slider.value * 100)}%";
        settings.volume = UI.slider.value;
    }
    void SaveSettings()
    {
        FileHandler.SaveObject(settings, SavePath, false);
    }
    [System.Serializable]
    public class SettingsData
    {
        public float volume = 1f;

        public int boardColorIndex = 1;

        public bool music = true;
        public bool sound = true;
        public bool vibration = true;

        public bool doEffects = false;
    }
    [System.Serializable]
    public class UIElements
    {
        public Slider slider;
        public TMP_Text sliderLabel;
    }
}