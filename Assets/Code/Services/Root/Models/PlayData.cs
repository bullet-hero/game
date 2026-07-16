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

        // Loop range - only ever populated while the GameEditor scope is active (see
        // BH.Services.GameEditor.Services.EditorPanelsService); Menu/Game leave loopRangeActive
        // false, so PlayerService.ApplyLoop() no-ops for them and playback behaves exactly as
        // before this field existed. Reset on every PlayerService.InitLevel() so a stale range
        // from a previous Editor session can never leak into a freshly loaded level.
        [Space]
        [ReadOnly, AllowNesting] public bool loopRangeActive;
        [ReadOnly, AllowNesting] public bool loopWraps; // true = wrap back to loopStartFrame at loopEndFrame; false = pause at loopEndFrame
        [ReadOnly, AllowNesting] public int loopStartFrame;
        [ReadOnly, AllowNesting] public int loopEndFrame;

        public void SetFrame(int frame, int framerate) => timeLevel = FrameUtils.ToTime(frame, framerate);
    }
}
