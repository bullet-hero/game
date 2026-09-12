using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Events;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Core.Tests
{
    public class CheckpointMathTests
    {
        private const uint Seed = 12345u;

        private static Checkpoint At(int frame, bool active = true) =>
            new(string.Empty, active, Color4Value.white, frame);

        private static Checkpoint At(int frame, float2 position, CheckpointSpace space) =>
            new(string.Empty, true, Color4Value.white, frame,
                new Vector2Value(position.x, position.y), space);

        private static RectTransform2D Camera(float2 position, float rotation)
        {
            var camera = RectTransform2D.Default;
            camera.position = position;
            camera.rotation = rotation;
            return camera;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGetReached_OnEmptyList_FindsNothing()
        {
            Assert.IsFalse(CheckpointMath.TryGetReached(new List<Checkpoint>(), 100, out var reached));
            Assert.IsNull(reached);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGetReached_OnNullList_FindsNothing()
        {
            Assert.IsFalse(CheckpointMath.TryGetReached(null, 100, out var reached));
            Assert.IsNull(reached);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGetReached_BeforeTheFirstOne_FindsNothing()
        {
            var checkpoints = new List<Checkpoint> { At(100), At(200) };
            Assert.IsFalse(CheckpointMath.TryGetReached(checkpoints, 99, out _));
        }

        // The frame a checkpoint sits on is INSIDE it: a run whose playhead is exactly there has
        // reached it, the same way frame f covers [f/fps, (f+1)/fps).
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGetReached_OnTheCheckpointsOwnFrame_FindsIt()
        {
            var checkpoints = new List<Checkpoint> { At(100) };
            Assert.IsTrue(CheckpointMath.TryGetReached(checkpoints, 100, out var reached));
            Assert.AreEqual(100, reached.Frame);
        }

        // Authored order is not frame order - only the frames are unique.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryGetReached_OnAnUnsortedList_FindsTheLatestPassedOne()
        {
            var checkpoints = new List<Checkpoint> { At(300), At(100), At(200) };
            Assert.IsTrue(CheckpointMath.TryGetReached(checkpoints, 250, out var reached));
            Assert.AreEqual(200, reached.Frame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryGetReached_SkipsInactiveOnes()
        {
            var checkpoints = new List<Checkpoint> { At(100), At(200, active: false) };
            Assert.IsTrue(CheckpointMath.TryGetReached(checkpoints, 250, out var reached));
            Assert.AreEqual(100, reached.Frame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveFrame_OnNull_IsTheLevelStart()
        {
            Assert.AreEqual(FrameRules.MinFrame, CheckpointMath.ResolveFrame(null, 100));
        }

        // A checkpoint can outlive the content authored around it - trimming a level does not move
        // the checkpoints in it, and playback has no cell for FrameDuration itself.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveFrame_PastTheLevelEnd_ClampsToTheLastFrame()
        {
            Assert.AreEqual(FrameRules.LastFrameOf(90), CheckpointMath.ResolveFrame(At(500), 90));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveFrame_OnAnEmptyLevel_IsTheLevelStart()
        {
            Assert.AreEqual(FrameRules.MinFrame, CheckpointMath.ResolveFrame(At(5), 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveSpawn_InWorldSpace_IgnoresTheCamera()
        {
            var checkpoint = At(10, new float2(3f, -4f), CheckpointSpace.World);
            var spawn = CheckpointMath.ResolveSpawn(checkpoint, Camera(new float2(50f, 60f), 1.2f), Seed);

            Assert.AreEqual(3f, spawn.x, 1e-4f);
            Assert.AreEqual(-4f, spawn.y, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveSpawn_InCameraPositionSpace_IgnoresTheCameraRotation()
        {
            var checkpoint = At(10, new float2(3f, -4f), CheckpointSpace.CameraPosition);
            var spawn = CheckpointMath.ResolveSpawn(checkpoint,
                Camera(new float2(50f, 60f), math.PI * 0.5f), Seed);

            Assert.AreEqual(53f, spawn.x, 1e-4f);
            Assert.AreEqual(56f, spawn.y, 1e-4f);
        }

        // A quarter turn takes (1, 0) to (0, 1) - the offset rides the camera, which is the whole
        // difference between the two camera spaces.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveSpawn_InCameraSpace_RidesTheCameraRotation()
        {
            var checkpoint = At(10, new float2(1f, 0f), CheckpointSpace.Camera);
            var spawn = CheckpointMath.ResolveSpawn(checkpoint,
                Camera(new float2(10f, 20f), math.PI * 0.5f), Seed);

            Assert.AreEqual(10f, spawn.x, 1e-4f);
            Assert.AreEqual(21f, spawn.y, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSpawn_OnNull_IsTheDefaultPosition()
        {
            var spawn = CheckpointMath.ResolveSpawn(null, RectTransform2D.Default, Seed);
            Assert.AreEqual(defaults.position.x, spawn.x, 1e-4f);
            Assert.AreEqual(defaults.position.y, spawn.y, 1e-4f);
        }

        // A scattering checkpoint has to scatter the SAME way on every retry, or a retry is a
        // different level. It is addressed, not drawn - see Core's CLAUDE.md, "Determinism".
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOffset_OnARandomPosition_IsStableAcrossCalls()
        {
            var checkpoint = new Checkpoint(string.Empty, true, Color4Value.white, 42,
                new Vector2Rect(-10f, -10f, 10f, 10f), CheckpointSpace.World);

            var first = CheckpointMath.ResolveOffset(checkpoint, Seed);
            var second = CheckpointMath.ResolveOffset(checkpoint, Seed);

            Assert.AreEqual(first.x, second.x);
            Assert.AreEqual(first.y, second.y);
            Assert.IsTrue(first.x >= -10f && first.x <= 10f, "x fell outside the authored rect");
            Assert.IsTrue(first.y >= -10f && first.y <= 10f, "y fell outside the authored rect");
        }

        // Two checkpoints in one level must not share a draw, which is exactly what the frame in the
        // key buys - they have nothing else to tell them apart.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOffset_OnTwoCheckpoints_DiffersByFrame()
        {
            var rect = new Vector2Rect(-10f, -10f, 10f, 10f);
            var first = new Checkpoint(string.Empty, true, Color4Value.white, 42,
                rect, CheckpointSpace.World);
            var second = new Checkpoint(string.Empty, true, Color4Value.white, 43,
                rect, CheckpointSpace.World);

            var a = CheckpointMath.ResolveOffset(first, Seed);
            var b = CheckpointMath.ResolveOffset(second, Seed);

            Assert.AreNotEqual(a, b);
        }
    }
}
