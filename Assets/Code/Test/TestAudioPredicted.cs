using System;
using UnityEngine;

namespace Test
{
    public class TestAudioPredicted : MonoBehaviour
    {
        public AudioClip Clip;
        public AudioSource Source;
        
        public bool IsPlaying = true;
        private bool LastIsPlaying;
        public float SettedTime;
        private float LastSettedTime;
        public float ActualTime;
        
        public void OnEnable()
        {
            LastIsPlaying = IsPlaying;
            LastSettedTime = SettedTime;
            
            Source.playOnAwake = false;
            Source.clip = Clip;
            Source.time = SettedTime;
            
            Source.Play();
            if (IsPlaying) Source.UnPause();
            else Source.Pause();
        }
        private void OnDisable()
        {
            Source.Stop();
            Source.clip = null;
        }

        private void Update()
        {
            ActualTime = Source.time;
            
            // Replace with just SetPause(bool)
            if (LastIsPlaying != IsPlaying)
            {
                LastIsPlaying = IsPlaying;
                if (IsPlaying) Source.UnPause();
                else Source.Pause();
            }
            
            // Replace with just SetTime(time) (don't forget about limit in clip itself)
            if (!Mathf.Approximately(SettedTime, LastSettedTime))
            {
                LastSettedTime = SettedTime;
                Source.time = SettedTime;
            }
            
            // Mixer.SetFloat()
        }
    }
}