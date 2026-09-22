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

        // THE ONE QUESTION EVERYTHING OUTSIDE PLAYBACK ACTUALLY ASKS, and it is two fields rather
        // than one: `levelInitialized` alone is true on a paused level and on a level sitting still
        // in the editor, which is exactly when the display may sleep and when a several-hundred-
        // millisecond asset sweep is harmless. Written here rather than repeated at each caller so
        // the two services that gate on it (ScreenWakeService, LowMemoryService) cannot drift apart.

        /// <summary> Whether a level is loaded AND advancing - "the player is mid-run", true in the
        /// Game screen, in the editor's preview and under a bot alike. </summary>
        public bool LevelPlaying => levelInitialized && playLevel;

        public void SetFrame(int frame, int framerate) => timeLevel = FrameUtils.ToTime(frame, framerate);
    }
}
