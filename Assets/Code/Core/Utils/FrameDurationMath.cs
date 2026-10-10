using System;
using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Rules;

namespace BH.Core.Utils
{
    // FrameDuration is a COUNT: a level of N frames holds 1..N, so everything derives from ONE scan for
    // the last occupied frame (FrameRules.CountOf), never three functions each doing a +1 or -1.
    // Per-object keyframes are not scanned: their Frame is LOCAL, the object's span already bounds them.

    /// <summary>
    /// Level-timeline length math: clamping an authored FrameDuration into the format's range, and the
    /// shortest length that still holds all level content. Used by the editor's "Match Content" action.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class FrameDurationMath
    {
        /// <summary> Clamps into [FrameRules.MinFrameDuration, FrameRules.MaxFrameDuration]. </summary>
        public static int ClampFrameDuration(int frameDuration) =>
            Math.Clamp(frameDuration, FrameRules.MinFrameDuration, FrameRules.MaxFrameDuration);

        /// <summary> Shortest legal FrameDuration that still contains every piece of level content. An
        /// empty level still needs a legal timeline, so the floor is FrameRules.MinFrameDuration. </summary>
        public static int GetContentFrameDuration(Level level) =>
            ClampFrameDuration(FrameRules.CountOf(GetLastContentFrame(level)));

        /// <summary> Boundary just past the last frame any content occupies - i.e. the exclusive end
        /// of the shortest timeline that still contains everything. </summary>
        public static int GetContentEndFrame(Level level) => GetLastContentFrame(level) + 1;

        /// <summary> Last frame any content occupies, or <see cref="FrameRules.NoFrame"/> when the
        /// level holds no content at all. </summary>
        public static int GetLastContentFrame(Level level)
        {
            var last = FrameRules.NoFrame;
            if (level == null) return last;

            if (level.Game?.Objects != null)
            {
                foreach (var pair in level.Game.Objects)
                {
                    if (pair.Value == null) continue;

                    var end = pair.Value.Span.LastFrame;
                    if (end > last) last = end;
                }
            }

            if (level.Audio?.Tracks != null)
            {
                foreach (var pair in level.Audio.Tracks)
                {
                    if (pair.Value == null) continue;

                    var end = pair.Value.Span.LastFrame;
                    if (end > last) last = end;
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
                last = MaxFrame(post.ColorCurves, last);
                last = MaxFrame(post.LiftGammaGains, last);
                last = MaxFrame(post.ShadowsMidtonesHighlights, last);
                last = MaxFrame(post.WhiteBalances, last);
                last = MaxFrame(post.AnalogGlitches, last);
                last = MaxFrame(post.DigitalGlitches, last);
            }

            if (game.PlayerEvents is { } player)
            {
                last = MaxFrame(player.Visibilities, last);
                last = MaxFrame(player.Controls, last);
                last = MaxFrame(player.Collisions, last);
                last = MaxFrame(player.Sizes, last);
                last = MaxFrame(player.Speeds, last);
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
