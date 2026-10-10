using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;
using BH.Services.Root.Models;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Utils
{
    // Which frame an edit lands on has two answers, split by the Prefab tab alone: a template stores frames
    // LOCAL to the placement (PrefabMaterializer.ApplyPlacementFrameOffset), every other timeline is global.
    // "Create here" and "paste here" share the answer, so it lives in one place.
    public static class EditorFrameUtils
    {
        /// <summary>
        /// The playhead's frame in whatever coordinate system the active timeline authors in -
        /// local to the active placement while the Prefab tab is up, global otherwise.
        /// </summary>
        public static int GetActiveFrame(EditorPanelsService panels, PrefabModeService prefabMode, PlayData playData)
        {
            if (!panels.IsPrefabTimelineActive || !prefabMode.IsActive)
                return playData.frameLevel;

            return GetPrefabLocalFrame(prefabMode, playData);
        }

        // A session opened from the resource list has no placement, so nothing maps the level clock onto the
        // template's: its playhead would land past the template's FrameDuration. The template's own start is
        // the one answer always inside it.

        /// <summary> The playhead as the active placement's local frame, whatever tab is up (for writing into
        /// a template while looking elsewhere). Global when Prefab Mode is off, the template's first frame
        /// when it is on without a placement. </summary>
        public static int GetPrefabLocalFrame(PrefabModeService prefabMode, PlayData playData)
        {
            if (!prefabMode.IsActive) return playData.frameLevel;
            if (prefabMode.ActivePlacement is not { } placement) return FrameRules.MinFrame;

            return ToLocalFrame(placement.Span, playData.frameLevel);
        }

        // The arithmetic is its own method because the two above need the whole editor graph and a live
        // panel; a wrong conversion is silent (an object past FrameDuration or on a negative frame never
        // plays).

        /// <summary> A level-global frame converted into a placement's own local frames, clamped
        /// into the span at both ends. </summary>
        public static int ToLocalFrame(FrameSpan span, int globalFrame)
        {
            var clampedGlobalFrame = math.max(globalFrame, span.StartFrame);
            return math.clamp(span.ToLocalFrame(clampedGlobalFrame), FrameRules.MinFrame,
                FrameRules.LastFrameOf(span.FrameDuration));
        }
    }
}