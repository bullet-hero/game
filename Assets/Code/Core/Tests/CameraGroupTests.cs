using System.Collections.Generic;
using BH.Core.Models.Groups;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Game;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.Core.Tests
{
    // THE LEVEL-TO-NATIVE CONVERSION for every camera track. A CameraGroup is what the simulation
    // actually reads - the authored CameraEvents are never touched again after this call - so
    // anything this loses is lost for the whole run, silently: a keyframe that fails to arrive
    // simply means the camera holds still through a move the author wrote.
    //
    // Two things are worth asserting beyond "it copied": every key gets a TIME derived from the
    // level's framerate (the whole interpolation is time-based, so a frame with no time is a
    // keyframe that never blends), and the store SORTS (the authored list is a list, the runtime
    // one is a NativeSortedList, and FindBoundIndexesSorted binary-searches it).

    public class CameraGroupTests
    {
        private const int Framerate = 60;
        private const int Capacity = 16;
        private const float Tolerance = 1e-5f;

        private static CameraEvents Camera() => new()
        {
            Positions = new List<PosKey>(),
            Rotations = new List<AngleKey>(),
            Zooms = new List<ZoomKey>(),
            Pivots = new List<AlignmentKey>(),
            Shakes = new List<ShakeKey>(),
        };

        private static GameEvents Game() => new()
        {
            Backgrounds = new List<Color3Key>(),
            ScreenLimits = new List<ScreenLimitKey>(),
        };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_CopiesEveryTrackIntoItsOwnStore()
        {
            var camera = Camera();
            camera.Positions.Add(new PosKey(new Vector2Value(1f, 2f), FrameRules.MinFrame));
            camera.Rotations.Add(new AngleKey(new FloatValue(0.5f), 10));
            camera.Zooms.Add(new ZoomKey(new FloatValue(12f), 20));
            camera.Pivots.Add(new AlignmentKey(new Vector2Value(0.25f, 0.75f), 30));
            camera.Shakes.Add(new ShakeKey(2f, 3f, 40));

            var game = Game();
            game.Backgrounds.Add(new Color3Key(new Color3Value(0.1f, 0.2f, 0.3f), 5));
            game.ScreenLimits.Add(new ScreenLimitKey(new ScreenLimitFixed(new ScreenAspect(16, 9)), 15));

            var group = new CameraGroup(Capacity);
            try
            {
                group.Add(camera, game, Framerate);

                Assert.AreEqual(1, group.Positions.Length);
                Assert.AreEqual(1, group.Rotations.Length);
                Assert.AreEqual(1, group.Zooms.Length);
                Assert.AreEqual(1, group.Pivots.Length);
                Assert.AreEqual(1, group.Shakes.Length);
                Assert.AreEqual(1, group.Backgrounds.Length);
                Assert.AreEqual(1, group.ScreenLimits.Length);

                Assert.AreEqual(12f, group.Zooms.GetValueAtIndex(0).value1, Tolerance);
                Assert.AreEqual(0.5f, group.Rotations.GetValueAtIndex(0).value1, Tolerance);

                var shake = group.Shakes.GetValueAtIndex(0);
                Assert.AreEqual(3f, shake.speed, Tolerance);

                // 16:9 authored as a pair of ints, stored as the one number the camera needs.
                Assert.AreEqual(16f / 9f, group.ScreenLimits.GetValueAtIndex(0).value1, Tolerance);
            }
            finally
            {
                group.Dispose();
            }
        }

        // Time is what every lerp between two keys runs on (FrameMath.GetLerpT), so a key that
        // arrives with a frame but no time blends instantly instead of over its interval.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_DerivesEachKeysTimeFromTheFramerate()
        {
            var camera = Camera();
            camera.Zooms.Add(new ZoomKey(new FloatValue(10f), FrameRules.MinFrame));
            camera.Zooms.Add(new ZoomKey(new FloatValue(20f), FrameRules.MinFrame + 90));

            var group = new CameraGroup(Capacity);
            try
            {
                group.Add(camera, Game(), Framerate);

                Assert.AreEqual(0f, group.Zooms.GetValueAtIndex(0).time, Tolerance);
                Assert.AreEqual(1.5f, group.Zooms.GetValueAtIndex(1).time, Tolerance);
            }
            finally
            {
                group.Dispose();
            }
        }

        /// <summary> The authored order is a list's; the runtime order is the timeline's. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_SortsKeysByFrameWhateverOrderTheyWereAuthoredIn()
        {
            var camera = Camera();
            camera.Zooms.Add(new ZoomKey(new FloatValue(30f), 30));
            camera.Zooms.Add(new ZoomKey(new FloatValue(10f), 10));
            camera.Zooms.Add(new ZoomKey(new FloatValue(20f), 20));

            var group = new CameraGroup(Capacity);
            try
            {
                group.Add(camera, Game(), Framerate);

                Assert.AreEqual(10, group.Zooms.GetKeyAtIndex(0));
                Assert.AreEqual(20, group.Zooms.GetKeyAtIndex(1));
                Assert.AreEqual(30, group.Zooms.GetKeyAtIndex(2));
            }
            finally
            {
                group.Dispose();
            }
        }

        // Clear is what a level UNLOAD runs, and it has to leave the group usable: the same
        // allocation is reused by the next level, so a Clear that disposed anything would take the
        // following load down with it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_EmptiesEveryTrackAndLeavesTheGroupReusable()
        {
            var camera = Camera();
            camera.Zooms.Add(new ZoomKey(new FloatValue(10f), FrameRules.MinFrame));
            camera.Positions.Add(new PosKey(new Vector2Value(1f, 1f), FrameRules.MinFrame));

            var group = new CameraGroup(Capacity);
            try
            {
                group.Add(camera, Game(), Framerate);
                group.Clear();

                Assert.AreEqual(0, group.Zooms.Length);
                Assert.AreEqual(0, group.Positions.Length);
                Assert.AreEqual(0, group.Rotations.Length);
                Assert.AreEqual(0, group.Pivots.Length);
                Assert.AreEqual(0, group.Shakes.Length);
                Assert.AreEqual(0, group.Backgrounds.Length);
                Assert.AreEqual(0, group.ScreenLimits.Length);

                group.Add(camera, Game(), Framerate);
                Assert.AreEqual(1, group.Zooms.Length);
            }
            finally
            {
                group.Dispose();
            }
        }

        /// <summary> A level with no camera events at all is ordinary data, not an error. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Add_WithNoKeysAtAll_LeavesEveryTrackEmpty()
        {
            var group = new CameraGroup(Capacity);
            try
            {
                group.Add(Camera(), Game(), Framerate);

                Assert.AreEqual(0, group.Positions.Length);
                Assert.AreEqual(0, group.Zooms.Length);
                Assert.AreEqual(0, group.ScreenLimits.Length);
            }
            finally
            {
                group.Dispose();
            }
        }

        // The keyframe's own ease travels with it: FrameMath takes the ease off the LATER key of a
        // pair, so losing it here would turn every authored curve into a straight line.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Add_KeepsEachKeysOwnEase()
        {
            var camera = Camera();
            camera.Zooms.Add(new ZoomKey(new FloatValue(10f), FrameRules.MinFrame, EaseType.InOutCubic));

            var group = new CameraGroup(Capacity);
            try
            {
                group.Add(camera, Game(), Framerate);

                Assert.AreEqual(EaseType.InOutCubic, group.Zooms.GetValueAtIndex(0).ease);
            }
            finally
            {
                group.Dispose();
            }
        }
    }
}
