using System;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Rules;

namespace BH.Core.Utils
{
    // FrameLength is a COUNT, so the last legal frame is FrameLength - 1 (RuleLevelFrame's upper
    // bound is exclusive) - "fit the content" is therefore lastFrame + 1, never lastFrame. Per-object
    // keyframes are deliberately not scanned: their Frame is LOCAL to the owning object (the runtime
    // reads obj.StartFrame + Frame), so an object's own EndFrame already bounds them - scanning them
    // as if they were global would inflate the answer for every object that doesn't start at 0.

    /// <summary>
    /// Level-timeline length math: clamping an authored FrameLength into what the format allows, and
    /// computing the shortest length that still contains every piece of level content (objects, audio
    /// tracks, level-global event keyframes). Used by the editor's "Match Content" action.
    /// </summary>
    public static class FrameLengthMath
    {
        /// <summary> Clamps into [FrameRules.MinFrameLength, FrameRules.MaxFrameLength]. </summary>
        public static int ClampFrameLength(int frameLength) =>
            Math.Clamp(frameLength, FrameRules.MinFrameLength, FrameRules.MaxFrameLength);

        /// <summary> Shortest legal FrameLength that still contains every piece of level content. An
        /// empty level still needs a legal timeline, so the floor is FrameRules.MinFrameLength. </summary>
        public static int GetContentFrameLength(Level level) =>
            ClampFrameLength(GetLastContentFrame(level) + 1);

        /// <summary> Last frame any content occupies, or -1 when the level holds no content at all. </summary>
        public static int GetLastContentFrame(Level level)
        {
            var last = -1;
            if (level == null) return last;

            if (level.Game?.Objects != null)
            {
                foreach (var pair in level.Game.Objects)
                {
                    if (pair.Value == null) continue;
                    if (pair.Value.EndFrame > last) last = pair.Value.EndFrame;
                }
            }

            if (level.Audio?.Tracks != null)
            {
                foreach (var pair in level.Audio.Tracks)
                {
                    if (pair.Value == null) continue;
                    if (pair.Value.EndFrame > last) last = pair.Value.EndFrame;
                }
            }

            var game = level.Game;
            if (game == null) return last;

            if (game.Events is { } events)
            {
                last = MaxFrame(events.Markers, last);
                last = MaxFrame(events.Checkpoints, last);
                last = MaxFrame(events.ScreenLimits, last);
                last = MaxFrame(events.Backgrounds, last);
                last = MaxFrame(events.Themes, last);
            }

            if (game.CameraEvents is { } camera)
            {
                last = MaxFrame(camera.Positions, last);
                last = MaxFrame(camera.Rotations, last);
                last = MaxFrame(camera.Zooms, last);
                last = MaxFrame(camera.Pivots, last);
                last = MaxFrame(camera.Shakes, last);
            }

            if (game.PostProcessingEvents is { } post)
            {
                last = MaxFrame(post.Blooms, last);
                last = MaxFrame(post.Chromatics, last);
                last = MaxFrame(post.Vignettes, last);
                last = MaxFrame(post.Lenses, last);
                last = MaxFrame(post.Grains, last);
                last = MaxFrame(post.MotionBlurs, last);
                last = MaxFrame(post.ColorCurveses, last);
                last = MaxFrame(post.LiftGammaGains, last);
                last = MaxFrame(post.ShadowsMidtonesHighlightses, last);
                last = MaxFrame(post.WhiteBalances, last);
                last = MaxFrame(post.AnalogGlitches, last);
                last = MaxFrame(post.DigitalGlitches, last);
            }

            if (game.PlayerEvents is { } player)
            {
                last = MaxFrame(player.Visibles, last);
                last = MaxFrame(player.Controls, last);
                last = MaxFrame(player.Collisions, last);
            }

            return last;
        }

        private static int MaxFrame<TFrame>(List<TFrame> keys, int last) where TFrame : class, IFrame
        {
            if (keys == null) return last;

            foreach (var key in keys)
            {
                if (key == null) continue;
                if (key.Frame > last) last = key.Frame;
            }
            return last;
        }
    }
}
