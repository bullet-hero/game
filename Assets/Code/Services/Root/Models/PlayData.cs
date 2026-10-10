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

        // Loop range: set only by GameEditor's EditorPanelsService. PlayerService.ApplyLoop() no-ops while
        // loopRangeActive is false, and every InitLevel() resets it so a stale range never leaks into a new
        // level.
        [Space]
        [ReadOnly, AllowNesting] public bool loopRangeActive;
        [ReadOnly, AllowNesting] public bool loopWraps; // true = wrap back to loopStartFrame at loopEndFrame; false = pause at loopEndFrame
        [ReadOnly, AllowNesting] public int loopStartFrame;
        [ReadOnly, AllowNesting] public int loopEndFrame;

        // THE QUESTION EVERYTHING OUTSIDE PLAYBACK ASKS, in two fields: levelInitialized alone is true on a
        // paused level, when the display may sleep and an asset sweep is harmless. Lockstep:
        // ScreenWakeService, LowMemoryService.

        /// <summary> Whether a level is loaded AND advancing - "the player is mid-run", true in the
        /// Game screen, in the editor's preview and under a bot alike. </summary>
        public bool LevelPlaying => levelInitialized && playLevel;

        public void SetFrame(int frame, int framerate) => timeLevel = FrameUtils.ToTime(frame, framerate);
    }
}
