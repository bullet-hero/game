using System;
using BH.Core;
using BH.Core.Models.Groups;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Generators.Performance;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Primitives;
using BH.SDK.Transforms;
using BH.Services.Shared.Performance;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // A stress level built into a hand-made LevelState, as GamePlayer's FrameBuildIntegrationTests does, with
    // the square's mesh registered so it draws. Spec check 5, the client half.

    /// <summary> The area dimensions the analyzer samples: exact for a known stress level, and still while
    /// a count dimension is swept. </summary>
    public class LevelDemandAnalyzerTests
    {
        private const float AreaTolerance = 0.05f;
        private const int Pool = 8;

        private sealed class Fixture : IDisposable
        {
            private const int Capacity = 256;
            private const int Keys = 64;

            public LevelState State;
            public readonly LevelDemandAnalyzer Analyzer;
            private readonly LevelPlayerSettings _playerSettings;

            public Fixture(Level level)
            {
                _playerSettings = ScriptableObject.CreateInstance<LevelPlayerSettings>();
                Analyzer = new LevelDemandAnalyzer(_playerSettings,
                    new FrameCapacities(Capacity, Capacity, Capacity, 8, 8, 4));

                State = default;
                State.Settings = SettingsGroup.CreateDefault();
                State.Settings.Framerate = level.Settings.Fps;
                State.Settings.Seed = 1u;

                State.Ids = new IdsGroup(Capacity, Capacity, Capacity);
                State.Themes = new ThemesGroup(Keys, Keys);
                State.Camera = new CameraGroup(Keys);
                State.Player = new PlayerGroup(Keys);
                State.Instances = new RectInstancesGroup(Capacity, Keys);
                State.ShapeInstances = new ShapeInstancesGroup(Capacity, Keys, Keys, Keys);
                State.EffectInstances = new EffectInstancesGroup(Capacity);
                State.TextInstances = new TextInstancesGroup(Capacity, Keys);
                State.Curves = new CurvesGroup(Capacity);
                State.Audio = new AudioGroup(Capacity, Keys);
                State.PostProcessing = new PostProcessingGroup(Keys);
                State.CompositeShapes = new CompositeShapeGroup(Keys, Keys);

                // Registered with no triangles of its own, the square draws as the unit quad it is.
                State.ShapeInstances.ShapeId2MeshId[ShapeId.Square.Fill] = 1;

                var builder = new LevelStateBuilder(null, null, null, null);
                foreach (var obj in level.Game.Objects.Values)
                    builder.AddObject(obj, level.Game, ref State, level.Settings.Fps);
                State.Ids.RebuildObjects();
                State.Ids.RebuildAudios();
            }

            public void Dispose()
            {
                Analyzer.Dispose();
                State.Ids.Dispose();
                State.Themes.Dispose();
                State.Camera.Dispose();
                State.Player.Dispose();
                State.Instances.Dispose();
                State.ShapeInstances.Dispose();
                State.EffectInstances.Dispose();
                State.TextInstances.Dispose();
                State.Curves.Dispose();
                State.Audio.Dispose();
                State.PostProcessing.Dispose();
                State.CompositeShapes.Dispose();
                UnityEngine.Object.DestroyImmediate(_playerSettings);
            }
        }

        private static float[] Measure(DemandDimension dimension, int units, out RectTransform2D camera)
        {
            var level = StressLevelGenerator.Create(dimension, units, StressBaseline.Of(Pool));
            using var fixture = new Fixture(level);

            var windows = fixture.Analyzer.MeasureWindows(level, ref fixture.State);
            camera = fixture.Analyzer.LastCamera;
            return windows[1];
        }

        // A unit is sized for the pinned 16:9 screen; the camera this Editor builds may have another aspect.
        private static float UnitShare(in RectTransform2D camera)
        {
            var side = StressLevelGenerator.SquareSideFor(StressLevelGenerator.UnitArea);
            var size = math.abs(camera.FullSize);
            return side * side / (size.x * size.y);
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(Pool)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MeasureWindows_TransparentStressLevel_ReadsItsUnitsTimesTheUnitArea(int units)
        {
            var window = Measure(DemandDimension.TransparentArea, units, out var camera);

            var expected = units * Math.Min(1f, UnitShare(camera));
            Assert.AreEqual(expected, window[(int)DemandDimension.TransparentArea], expected * AreaTolerance);
            Assert.AreEqual(0f, window[(int)DemandDimension.OpaqueArea], 1e-4f);
        }

        [TestCase(DemandDimension.Instances)]
        [TestCase(DemandDimension.Keyframes)]
        [TestCase(DemandDimension.ParentLinks)]
        [TestCase(DemandDimension.Colliders)]
        [TestCase(DemandDimension.TransparentShapes)]
        [TestCase(DemandDimension.OpaqueBatches)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MeasureWindows_SweepingACountDimension_LeavesTheAreaStill(DemandDimension dimension)
        {
            var none = Measure(dimension, 0, out _);
            var all = Measure(dimension, Math.Min(Pool, StressLevelGenerator.MaxUnits(dimension,
                StressBaseline.Of(Pool))), out _);

            foreach (var area in new[] { DemandDimension.TransparentArea, DemandDimension.OpaqueArea })
                Assert.AreEqual(none[(int)area], all[(int)area], 1e-4f, $"{area} moved while sweeping {dimension}");
        }

        // The editor measures after a save a slice per frame; the slices must add up to the one-go answer.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_ASampleAtATime_EqualsMeasuringInOneGo()
        {
            var level = StressLevelGenerator.CreateMix(new[]
            {
                new StressPart(DemandDimension.TransparentArea, 3), new StressPart(DemandDimension.OpaqueArea, 2),
            });
            using var fixture = new Fixture(level);

            var whole = fixture.Analyzer.MeasureWindows(level, ref fixture.State);
            var measurement = fixture.Analyzer.BeginUnchecked(level, ref fixture.State, default);
            var steps = 1;
            while (!fixture.Analyzer.Step(measurement, ref fixture.State, 0d)) steps++;

            Assert.Greater(measurement.SampleCount, 1);
            Assert.AreEqual(measurement.SampleCount, steps, "a zero budget still takes one sample per step");
            Assert.AreEqual(whole.Count, measurement.Windows.Count);
            for (var w = 0; w < whole.Count; w++)
                CollectionAssert.AreEqual(whole[w], measurement.Windows[w], $"window {w}");
        }
    }
}
