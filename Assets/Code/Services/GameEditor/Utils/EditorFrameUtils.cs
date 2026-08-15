using BH.Services.GameEditor.Services;
using BH.Services.Root.Models;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // Which frame an edit lands on is one question with two answers, and the split is the Prefab
    // tab's alone: a prefab template stores its objects in frames LOCAL to the placement (see
    // PrefabMaterializer.ApplyPlacementFrameOffset), while every other timeline works in the level's
    // own global frames. Both "create an object here" and "paste here" need the same answer, so it
    // lives in one place rather than being re-derived per caller.
    public static class EditorFrameUtils
    {
        /// <summary>
        /// The playhead's frame in whatever coordinate system the active timeline authors in -
        /// local to the active placement while the Prefab tab is up, global otherwise.
        /// </summary>
        public static int GetActiveFrame(EditorPanelsService panels, PrefabModeService prefabMode, PlayData playData)
        {
            if (!panels.IsPrefabTimelineActive || prefabMode.ActivePlacement is not { } placement)
                return playData.frameLevel;

            return GetPrefabLocalFrame(prefabMode, playData);
        }

        /// <summary>
        /// The playhead converted into the active placement's own local frames, regardless of which
        /// tab is up - for callers writing into a template while looking elsewhere. Falls back to
        /// the global frame when Prefab Mode is not active.
        /// </summary>
        public static int GetPrefabLocalFrame(PrefabModeService prefabMode, PlayData playData)
        {
            if (prefabMode.ActivePlacement is not { } placement) return playData.frameLevel;

            var clampedGlobalFrame = math.max(playData.frameLevel, placement.Span.StartFrame);
            return math.clamp(placement.Span.ToLocalFrame(clampedGlobalFrame),
                0, placement.Span.FrameDuration - 1);
        }
    }
}
