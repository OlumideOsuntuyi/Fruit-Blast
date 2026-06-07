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
        }
        public void OnSave()
        {
            FileHandler.SaveObject(settings, SavePath, false);
        }

        public void OnOpen()
        {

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
        public bool vibrate = true;

        public void OnLoaded()
        {
            if(!generated)
            {
                generated = true;
                vibrate = false;
            }
        }
    }
}