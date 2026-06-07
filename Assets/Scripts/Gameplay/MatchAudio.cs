using System.Collections.Generic;

using Core.Audio;

using UnityEngine;

public class MatchAudio : MonoBehaviour
{
    public AudioSource levelLoop, levelSingular;
    public AudioSource playerAction, playerResult;
    public List<SoundGroup> groups = new();
    public AudioClip switchCorrect, switchFail;
    public void OnStart()
    {

    }
    public void PlayCombo()
    {
        if (groups[0].isPlaying)
        {
            Invoke(nameof(OnPlayCombo), groups[0].TimeLeft);
        }
        else
        {
            OnPlayCombo();
        }
    }
    void OnPlayCombo()
    {
        groups[0].Play();
    }

    public void Switch(bool success)
    {
        playerAction.clip = success ? switchCorrect : switchFail;
        playerAction.Play();
    }
    [System.Serializable]
    public class Sound
    {
        public string name;
        public AudioClip clip;
        public float length => clip.length;
    }
    [System.Serializable]
    public class SoundGroup
    {
        public string name;
        public AudioSource src;
        public PlayMode playMode;
        public List<Sound> sounds = new();
        float endTime;
        public bool isPlaying => src.isPlaying;
        public float TimeLeft => Mathf.Max(Time.deltaTime, endTime - Time.time);

        private int current;
        public enum PlayMode { Normal, ForceStop, DisposeOnPlay };
        public void Play()
        {
            switch(playMode)
            {
                case PlayMode.ForceStop:
                    {
                        if(src.isPlaying)
                        {
                            src.Stop();
                        }
                    }break;
                case PlayMode.DisposeOnPlay:
                    {
                        if (src.isPlaying)
                        {
                            return;
                        }
                    }
                    break;
            }
            if (current > sounds.Count - 1)
            {
                current = 0;
            }
            endTime = Time.time + sounds[current].length;
            src.clip = sounds[current].clip;
            src.volume = AudioSystem.GetChannel(AudioChannelType.SFX).Volume;
            src.Play();
            current++;
        }
        public void Play(int current)
        {
            switch (playMode)
            {
                case PlayMode.ForceStop:
                    {
                        if (src.isPlaying)
                        {
                            src.Stop();
                        }
                    }
                    break;
                case PlayMode.DisposeOnPlay:
                    {
                        if (src.isPlaying)
                        {
                            return;
                        }
                    }
                    break;
            }
            if (current >= sounds.Count)
            {
                current %= sounds.Count;
            }
            this.current = current;
            Play();
        }
    }
}