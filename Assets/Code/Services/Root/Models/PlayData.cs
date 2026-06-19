using System;
using BH.Shared.Utils;
using NaughtyAttributes;
using UnityEngine;

namespace BH.Services.Root.Models
{
    [Serializable]
    public class PlayData
    {
        public bool playLevel;
        public float timeLevel;
        public bool playInframe = true;
        public float timeInframe;
        public float speedModifier = 1f;
        [Space]
        [ReadOnly, AllowNesting] public int frameLevel;
        [ReadOnly, AllowNesting] public bool levelInitialized;
        [ReadOnly, AllowNesting] public bool initialized;
        
        public void SetFrame(int frame, int framerate) => timeLevel = FrameUtils.ToTime(frame, framerate);
    }
}
