using System.IO;

using QOL;

using UnityEngine;

namespace FruitBlast.Settings
{
    public class Settings : Singleton<Settings>
    {
        public UIElements UI;
        public SettingsData settings;

        string SavePath => Path.Combine(Application.persistentDataPath, "Save", "settings.dat");
        void Awake()
        {
            OnLoad();
        }
        void OnLoad()
        {
            settings = FileHandler.LoadObject<SettingsData>(SavePath, false);
            AudioManager.Instance.SetVolume(settings.sfx_volume);
        }
        public void OnSave()
        {
            FileHandler.SaveObject(settings, SavePath, false);
        }
        public void OnOpen()
        {
            UI.music_slider.slider.value = settings.music_volume;
            UI.sfx_slider.slider.value = settings.sfx_volume;
        }
        public void OnClose()
        {
            OnSave();
        }
        [System.Serializable]
        public class UIElements
        {
            public Transform src;
            public FancySlider sfx_slider;
            public FancySlider music_slider;
        }
        void Refresh()
        {
            settings.music_volume = UI.music_slider.slider.value;
            settings.sfx_volume = UI.sfx_slider.slider.value;
            AudioManager.Instance.SetVolume(settings.sfx_volume);
        }
        private void Update()
        {
            if(UI.src && UI.src.gameObject.activeInHierarchy)
            {
                Refresh();
            }
        }
    }

    [System.Serializable]
    public class SettingsData
    {
        public bool generated;
        public float sfx_volume = .5f;
        public float music_volume = .5f;
        public bool vibrate = true;

        public void OnLoaded()
        {
            if(!generated)
            {
                generated = true;
                sfx_volume = .5f;
                music_volume = .5f;
                vibrate = false;
            }
        }
    }
}