using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using BH.SDK.Rules;

namespace BH.GamePlayer.Tests
{
    // WHAT THE RING PROMISES, asserted end to end rather than per job. ClearanceGridTests drives the
    // collapse over a slot table it fills itself, so it can only ever say that the arithmetic is
    // right for a table that is right; nothing until now asked whether the ring BUILDS one.
    //
    // The promise is one sentence, and ReflexRingKey and ReflexSlotMap each state a half of it: a
    // ring that has rolled onto a frame must see the same window as a ring freshly anchored on that
    // frame. Rolling is an optimisation - it exists so a tick costs one Build instead of K - and an
    // optimisation that changes the answer is a bug rather than a trade.
    //
    // Both cases are built so a wrong slot table cannot pass by luck: the obstacle crosses the frame,
    // so every slot holds a different grid, and in the second case the camera moves too, so a slot
    // read through a stale map lands somewhere else entirely rather than merely being coarse.

    /// <summary>
    /// <see cref="ReflexLookahead"/>: a rolled window and a freshly anchored one agree.
    /// </summary>
    public class ReflexRingRollTests
    {
        private const int Framerate = 60;
        private const int FrameDuration = 600;
        private const int RingSlots = 4;

        /// <summary> Chosen so <see cref="ReflexMath.ResolveStride"/> lands on exactly three frames
        /// at speed 1: round(0.2 * 60 / 4). A WHOLE stride is what lets the two rings share an
        /// anchor, which is what makes them comparable at all. </summary>
        private const float Horizon = 0.2f;

        private const int Stride = 3;
        private const int Rolls = 2;

        /// <summary> The last frame either window reaches: the anchor after every roll, plus the
        /// tail slot beyond it. Both animated tracks finish here, so the whole sweep happens inside
        /// what the bot can see. </summary>
        private const int Sweep = (Rolls + RingSlots - 1) * Stride;

        private static readonly int2 Resolution = new(9, 9);
        private static readonly FrameCapacities Capacities = new(32, 8, 8, 4, 4, 4);

        private sealed class Scope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private sealed class Fixture : IDisposable
        {
            private const int Capacity = 32;
            private const int Keys = 8;

            public LevelState State;
            public LevelFrameState Live;
            public readonly LevelPlayerSettings PlayerSettings;

            private readonly LevelStateBuilder _builder;
            private readonly LevelFrameStateBuilder _frameBuilder;

            public Fixture(bool movingCamera)
            {
                _builder = new LevelStateBuilder(null, null, null, null);
                PlayerSettings = ScriptableObject.CreateInstance<LevelPlayerSettings>();
                _frameBuilder = new LevelFrameStateBuilder(PlayerSettings);

                State = default;
                State.Settings = SettingsGroup.CreateDefault();
                State.Settings.Framerate = Framerate;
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

                // The rasterizer asks the soup for every collider id it meets, and the lookup THROWS
                // on an id nothing registered rather than answering empty - so a level whose shape
                // library was never built raises inside the job and the grid silently stays clear.
                // Two triangles spanning the unit box every baked shape lives in.
                State.CompositeShapes.Add(ShapeId.Square.Fill, new[]
                {
                    new TriangleShapeState(new float2(-0.5f, -0.5f), new float2(0.5f, -0.5f),
                        new float2(0.5f, 0.5f)),
                    new TriangleShapeState(new float2(-0.5f, -0.5f), new float2(0.5f, 0.5f),
                        new float2(-0.5f, 0.5f)),
                }, 2);

                // BOTH TRACKS END AT Sweep, NOT AT THE LEVEL'S LENGTH, and that is what makes the
                // fixture able to fail at all. The window here spans nine frames; spread over six
                // hundred, an obstacle moves a quarter of a world unit across the whole of it, every
                // slot holds the same grid, and a scrambled slot table is indistinguishable from a
                // correct one. Crossing the frame inside the window is what separates them.
                if (movingCamera)
                {
                    State.Camera.Positions.Add(F(0), Key(-4f, F(0)));
                    State.Camera.Positions.Add(F(Sweep), Key(4f, F(Sweep)));
                }

                // The default frame is 17.8 x 10 world units, so the sweep is sized to cross most of
                // it rather than to leave it - an obstacle outside the camera contributes nothing to
                // any slot, which is the second way this fixture has already managed to pass against
                // a scrambled ring.
                var obstacle = new ShapeObject
                {
                    ObjectId = new ObjectId(1),
                    Span = new FrameSpan(FrameRules.MinFrame, FrameDuration),
                    Active = true,
                    ColliderId = ShapeId.Square.Fill,
                };
                obstacle.Positions.Add(new PosKey(new Vector2Value(-8f, 0f), F(0)));
                obstacle.Positions.Add(new PosKey(new Vector2Value(8f, 0f), F(Sweep)));

                // THE SCOPE IS WHAT GIVES AN OBJECT A SPAN, and passing null here is silent: the
                // object is registered without one, so it is alive on no frame at all, the grid holds
                // nothing but the camera edge, and every window compares equal.
                var scope = new Scope();
                scope.Objects[obstacle.ObjectId] = obstacle;
                _builder.AddObject(obstacle, scope, ref State, Framerate);

                State.Ids.RebuildObjects();
                State.Ids.RebuildAudios();

                MarkInitialized(ref State);

                Live = new LevelFrameState(PlayerSettings.Resolve(Capacities));
            }

            // Every guard in the lookahead reads LevelState.Initialized, and the only thing that
            // sets it is a constructor wanting GameResources plus two registries - i.e. the whole
            // Addressable graph, for a flag. Setting it directly is the same shortcut this folder
            // already takes with a null LevelStateBuilder, and for the same reason.
            private static void MarkInitialized(ref LevelState state)
            {
                var box = (object)state;
                typeof(LevelState).GetProperty(nameof(LevelState.Initialized))
                    .SetValue(box, true);
                state = (LevelState)box;
            }

            private static Float2KeyState Key(float x, int frame)
                => new(new PosKey(new Vector2Value(x, 0f), frame), Framerate);

            /// <summary> The live frame the head slot is rasterized from - the same geometry-only
            /// build the lookahead's own scratch takes. </summary>
            public void BuildLive(int frame)
                => _frameBuilder.BuildGeometry(ref Live, ref State,
                    new FrameData(frame / (float)Framerate, frame, false, 1f, default));

            public void Dispose()
            {
                Live.Dispose();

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

                if (PlayerSettings != null) UnityEngine.Object.DestroyImmediate(PlayerSettings);
            }
        }

        // Everything the two rings must not differ by is pinned here, and three of these matter: the
        // ring size, the stride the horizon resolves to, and a build budget large enough to fill a
        // cold ring in one tick - without which the FRESH ring would be the short one.
        private static ReflexRuntimeSettings Settings()
            => new(Horizon, RingSlots, Resolution,
                influenceRadius: 6f, decaySeconds: 0.75f, edgeWeight: 0.6f, switchMargin: 0.1f,
                targetDeadband: 0.05f, dashGainThreshold: 0.5f, maxBuildsPerTick: 8,
                maxAdvanceSlotsPerTick: 4, useTriangleDistance: false, comfortRadii: 9f,
                wanderWeight: 0.05f, wanderPeriod: 2.5f, wanderSpeed: 0.35f, cameraBiasWeight: 0.08f,
                cameraSweetSpot: 0.5f, samplingMarginRadii: 0f,
                probeDirections: 0, probeSteps: 3, probeSeconds: 0.12f, probeHoldTicks: 8,
                alarmRadius: 0, minReachCells: 0f, minHoldCells: 0f, erodeCells: 1,
                recoverySeconds: 1f, holdRadius: 1.5f, arriveRadius: 1.2f, steeringResponse: 0.04f,
                dashSteeringResponse: 0.01f, dashUrgency: 0.75f, diagnosticsInterval: 0f);

        // Frames are given as OFFSETS from the timeline's first frame - F puts one on the
        // timeline - which is the space the reflex bot's slot lattice is anchored in.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static ReflexTickContext Tick(int frame)
            => new(F(frame), 1f, Framerate, FrameDuration, 1u, 0, default);

        private static ReflexFrameContext Frame()
            => new(float2.zero, 0.2f, 10f, 50f, 0.15f, 0.2f, true, 10f, false, float2.zero);

        /// <summary> Fills a window by walking the playhead one whole stride at a time. </summary>
        private static float[] Rolled(Fixture fixture, in ReflexRuntimeSettings settings)
        {
            using var lookahead = new ReflexLookahead(fixture.PlayerSettings, settings, Capacities);

            for (var roll = 0; roll <= Rolls; roll++)
            {
                var frame = roll * Stride;
                fixture.BuildLive(frame);
                lookahead.Advance(ref fixture.State, ref fixture.Live, Tick(frame));
            }

            return Decide(fixture, lookahead);
        }

        /// <summary> Fills the same window from cold, on the frame the rolled one ended on. </summary>
        private static float[] Fresh(Fixture fixture, in ReflexRuntimeSettings settings)
        {
            using var lookahead = new ReflexLookahead(fixture.PlayerSettings, settings, Capacities);

            var frame = Rolls * Stride;
            fixture.BuildLive(frame);
            lookahead.Advance(ref fixture.State, ref fixture.Live, Tick(frame));

            return Decide(fixture, lookahead);
        }

        private static float[] Decide(Fixture fixture, ReflexLookahead lookahead)
        {
            Assert.AreEqual(RingSlots, lookahead.ValidSlots,
                "the window has to be full before it can be compared");
            Assert.IsTrue(
                lookahead.TryDecide(ref fixture.State, ref fixture.Live, Frame(), out _),
                "a full window on a usable camera always decides");

            return lookahead.CollapsedGrid.ToArray();
        }

        // THE FIXTURE IS ASSERTED BEFORE THE PROMISE IS, because this comparison passes trivially on
        // a level that does not move: with every slot holding the same grid, a slot table pointing
        // anywhere at all folds to the same answer. The first attempt at this fixture spread its
        // motion over the level rather than over the window and passed against a scrambled ring.
        private static void AssertSameWindow(float[] rolled, float[] fresh)
        {
            var lowest = float.MaxValue;
            var highest = float.MinValue;
            foreach (var cell in fresh)
            {
                lowest = math.min(lowest, cell);
                highest = math.max(highest, cell);
            }

            Assert.Greater(highest - lowest, 1f,
                "the window is flat, so it cannot tell a right slot table from a wrong one");

            var differing = 0;
            for (var i = 0; i < rolled.Length; i++)
                if (math.abs(rolled[i] - fresh[i]) > 1e-3f)
                    differing++;

            Assert.AreEqual(0, differing,
                differing + " of " + rolled.Length + " cells differ: a rolled ring is reading slots "
                + "the fresh one does not, so the horizon it acts on is not the horizon it built");
        }

        // The obstacle moves and the camera does not, so every slot holds a different grid and
        // nothing about the sampling changes. What survives here is only whether a logical slot still
        // points at the physical grid holding it once the ring has rotated under it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Advance_AfterRolling_ReadsTheSameSlotsAsAFreshRing()
        {
            var settings = Settings();

            using var rolling = new Fixture(false);
            var rolled = Rolled(rolling, settings);

            using var cold = new Fixture(false);
            var fresh = Fresh(cold, settings);

            AssertSameWindow(rolled, fresh);
        }

        // The camera moves as well, so each slot is addressed in a different space and the affine map
        // from the head's uv into it is what has to be right. A map composed against a head camera
        // that has since moved reads the slot in the wrong place rather than merely coarsely.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Advance_AfterRollingUnderAMovingCamera_MapsEverySlotThroughTheLiveHead()
        {
            var settings = Settings();

            using var rolling = new Fixture(true);
            var rolled = Rolled(rolling, settings);

            using var cold = new Fixture(true);
            var fresh = Fresh(cold, settings);

            AssertSameWindow(rolled, fresh);
        }
    }
}