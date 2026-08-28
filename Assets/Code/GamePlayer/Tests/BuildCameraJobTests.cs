using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.KeyStates;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models.Groups;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Rules;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // THE CAMERA IS AN OBJECT LIKE ANY OTHER - it just lives in the reserved frame slot rather than
    // in the id map, and this job is what fills that slot. Everything about a level's framing comes
    // out of here: where the shot is, how much of the world fits in it, and what shape that window
    // has on a screen it was not authored for.
    //
    // The one arithmetic decision worth pinning is the SIZE: zoom is the camera's HEIGHT in world
    // units and the width is the aspect times it, so a level authored at 16:9 and played at 4:3
    // keeps its vertical framing and loses width - not the other way round. Getting that backwards
    // is not a crash, it is every level being framed wrongly on every device but the author's.
    //
    // Shake is added to the position rather than blended into it, so a shaking camera is still
    // wherever its position track put it. It is also the engine's one deliberately frame-dependent
    // random draw (see StateValuesExtensionsTests), which is why the tests that are not about shake
    // keep it out of the group entirely.

    public class BuildCameraJobTests
    {
        private const float Tolerance = 1e-4f;
        private const int Capacity = 8;

        private static SettingsGroup Settings()
        {
            var settings = SettingsGroup.CreateDefault();
            settings.Framerate = 60;
            settings.Seed = 1u;
            return settings;
        }

        private static FrameData Data(int frame) => new(frame / 60f, frame, true, 1f, default);

        private static ScreenLimitKeyState FixedAspect(float aspect, int frame) => new()
        {
            value1 = aspect, frame = frame, time = frame / 60f,
            ease = EaseType.Linear, type = ScreenLimitType.Fixed,
        };

        private static void Run(CameraGroup camera, InstancesFrameGroup instances, int frame)
        {
            var settings = Settings();
            var job = new BuildCameraJob
            {
                Data = Data(frame),
                Camera = camera,
                Settings = settings,
                FrameInstances = instances,
            };
            job.Execute();
        }

        // A level with no camera events at all still has to be framed, and the numbers it is framed
        // with are the engine's own defaults - not zero, which would collapse the shot to nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_WithNoKeysAtAll_FramesTheLevelOnTheDefaultZoom()
        {
            var camera = new CameraGroup(Capacity);
            var instances = new InstancesFrameGroup(Capacity);
            try
            {
                // A fixed aspect keeps the assert off the real screen, which an EditMode run has
                // no business depending on - only the aspect comes from the device.
                camera.ScreenLimits.Add(0, FixedAspect(2f, 0));

                Run(camera, instances, 0);

                var transform = instances.CameraTransform;
                Assert.AreEqual(ValueRules.DefaultZoom, transform.size.y, Tolerance);
                Assert.AreEqual(ValueRules.DefaultZoom * 2f, transform.size.x, Tolerance);
                Assert.AreEqual(0f, transform.position.x, Tolerance);
                Assert.AreEqual(0f, transform.position.y, Tolerance);
                Assert.IsTrue(instances.CameraActive);
            }
            finally
            {
                camera.Dispose();
                instances.Dispose();
            }
        }

        /// <summary> Zoom is the camera's HEIGHT; the aspect only ever decides its width. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_TakesZoomAsTheHeightAndTheAspectAsTheWidth()
        {
            var camera = new CameraGroup(Capacity);
            var instances = new InstancesFrameGroup(Capacity);
            try
            {
                camera.Zooms.Add(0, new FloatKeyState(20f, 0, 0f, EaseType.Linear));
                camera.ScreenLimits.Add(0, FixedAspect(16f / 9f, 0));

                Run(camera, instances, 0);

                var transform = instances.CameraTransform;
                Assert.AreEqual(20f, transform.size.y, Tolerance);
                Assert.AreEqual(20f * 16f / 9f, transform.size.x, Tolerance);
            }
            finally
            {
                camera.Dispose();
                instances.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_BlendsThePositionTrackBetweenItsKeys()
        {
            var camera = new CameraGroup(Capacity);
            var instances = new InstancesFrameGroup(Capacity);
            try
            {
                camera.ScreenLimits.Add(0, FixedAspect(1f, 0));
                camera.Positions.Add(0, new Float2KeyState(float2.zero, 0, 0f, EaseType.Linear));
                camera.Positions.Add(60, new Float2KeyState(new float2(10f, 20f), 60, 1f, EaseType.Linear));

                Run(camera, instances, 30);

                var transform = instances.CameraTransform;
                Assert.AreEqual(5f, transform.position.x, Tolerance);
                Assert.AreEqual(10f, transform.position.y, Tolerance);
            }
            finally
            {
                camera.Dispose();
                instances.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_CarriesRotationAndPivotStraightThrough()
        {
            var camera = new CameraGroup(Capacity);
            var instances = new InstancesFrameGroup(Capacity);
            try
            {
                camera.ScreenLimits.Add(0, FixedAspect(1f, 0));
                camera.Rotations.Add(0, new FloatKeyState(0.75f, 0, 0f, EaseType.Linear));
                camera.Pivots.Add(0, new Float2KeyState(new float2(0.25f, 0.75f), 0, 0f, EaseType.Linear));

                Run(camera, instances, 0);

                var transform = instances.CameraTransform;
                Assert.AreEqual(0.75f, transform.rotation, Tolerance);
                Assert.AreEqual(0.25f, transform.pivot.x, Tolerance);
                Assert.AreEqual(0.75f, transform.pivot.y, Tolerance);
            }
            finally
            {
                camera.Dispose();
                instances.Dispose();
            }
        }

        // Shake OFFSETS the position track rather than replacing it - a camera that is both moving
        // and shaking has to keep doing both.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_AddsTheShakeOnTopOfThePosition()
        {
            var camera = new CameraGroup(Capacity);
            var instances = new InstancesFrameGroup(Capacity);
            try
            {
                camera.ScreenLimits.Add(0, FixedAspect(1f, 0));
                camera.Positions.Add(0, new Float2KeyState(new float2(100f, 100f), 0, 0f, EaseType.Linear));
                camera.Shakes.Add(0, new ShakeState
                {
                    intensity = new float2(1f, 1f), speed = 1f, frame = 0, time = 0f, ease = EaseType.Linear,
                });

                Run(camera, instances, 10);
                var shaken = instances.CameraTransform.position;

                // The offset is bounded by the intensity, and the shot is still at its own position.
                Assert.LessOrEqual(math.abs(shaken.x - 100f), 1f + Tolerance);
                Assert.LessOrEqual(math.abs(shaken.y - 100f), 1f + Tolerance);
                Assert.AreNotEqual(100f, shaken.x);
            }
            finally
            {
                camera.Dispose();
                instances.Dispose();
            }
        }

        /// <summary> The camera occupies the reserved slot, never an id-mapped one. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Execute_WritesIntoTheReservedCameraSlotAndNothingElse()
        {
            var camera = new CameraGroup(Capacity);
            var instances = new InstancesFrameGroup(Capacity);
            try
            {
                camera.ScreenLimits.Add(0, FixedAspect(1f, 0));
                camera.Zooms.Add(0, new FloatKeyState(42f, 0, 0f, EaseType.Linear));

                Run(camera, instances, 0);

                Assert.AreEqual(42f, instances.LocalTransforms[BH.Core.Models.Primitives.FrameIndex.Camera].size.y,
                    Tolerance);
                for (var index = BH.Core.Models.Primitives.FrameIndex.Reserved; index < Capacity; index++)
                    Assert.AreEqual(0f, instances.LocalTransforms[index].size.y, Tolerance,
                        "index " + index + " was written by the camera job");
            }
            finally
            {
                camera.Dispose();
                instances.Dispose();
            }
        }
    }
}
