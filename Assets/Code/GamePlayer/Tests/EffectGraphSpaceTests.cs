using System;
using System.IO;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // A WORLD-MARKED SLOT INSIDE THE LOCAL GRAPH BREAKS REPLAY, and nothing in the graph, the
    // console or the level format says so. VFX Graph converts a spaceable input whose space differs
    // from the system's (VFXModel.ConvertSpace), and for a Local system that conversion is a
    // multiplication by the COMPONENT'S LIVE worldToLocal - folded on the CPU into one uniform,
    // resampled once per VisualEffect update rather than per Simulate step. The pool writes a
    // slot's transform once per frame and then issues every step of a replay window under it
    // (RenderEffectTransformsJob, EffectCommandBuffer.Playback), so the same 2 seconds of history
    // come out differently depending only on how the steps were spread over frames: continuous
    // playback bakes a different rotation into every cohort, a backward scrub bakes one rotation
    // into all of them. Measured on 2026-09-22 with two identical single-particle probes, one step
    // each: emitted at rot 0 the particle landed at world (2, 0), emitted at rot 90 it landed at
    // world (2, 0) as well - the jet ignored the object's rotation entirely and the difference
    // showed up as a curved trail in playback against a straight one after a scrub.
    //
    // With both slots space-less the same pair of probes agrees to the digit ((5.000, 0.000) /
    // (6.173, 0.173) either way), because a `None` slot is used as-is in the system's own space and
    // no transform enters the simulation at all.
    //
    // THE WORLD GRAPH IS DELIBERATELY NOT CHECKED. It carries Local-marked slots of its own, which
    // is the same conversion mirrored, and that is allowed: UniversalVFX_World.vfx is the game's
    // own asset (debug work and in-world effects), it is unreachable from authored content
    // (EffectObjectCore has no world/local field, EffectCoreState.isLocal never leaves its default)
    // and nothing replays it. This test guards the asset every level draws through.
    //
    // It reads the AUTHORED file rather than the compiled artifact for the same reason
    // EffectGraphCapacityTests does: the failure it exists to catch is an edit in the VFX Graph
    // window, where the space of an input is one small dropdown on a port and flipping it is
    // invisible in every other artifact.

    /// <summary> The graph every level's effects run on keeps its simulation independent of the
    /// component transform AND of where the camera is looking, so a replay produces what playback
    /// produced and a level plays the same wherever it is watched from. </summary>
    public class EffectGraphSpaceTests
    {
        private const string LocalGraph = "Assets/Art/VisualEffects/UniversalVFX_Local.vfx";
        private const string WorldGraph = "Assets/Art/VisualEffects/UniversalVFX_World.vfx";

        /// <summary> Serialized VFXSpace.World on a slot - the value this graph may not contain. </summary>
        private const string WorldSpaceLine = "m_Space: 1";

        /// <summary> The asset's culling field, and the only value it may hold: VFXCullingFlags
        /// .CullNone. CullSimulation is 1, CullBoundsUpdate is 2, CullDefault is 3. </summary>
        private const string CullingKey = "m_CullingFlags: ";

        private const int CullNone = 0;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LocalGraph_CarriesNoWorldSpacedSlot()
        {
            Assert.That(File.Exists(LocalGraph), Is.True, $"No effect graph at {LocalGraph}");

            var worldSlots = 0;
            var lineNumber = 0;
            var firstAt = -1;

            foreach (var line in File.ReadLines(LocalGraph))
            {
                lineNumber++;
                if (!line.Trim().Equals(WorldSpaceLine, StringComparison.Ordinal)) continue;

                worldSlots++;
                if (firstAt < 0) firstAt = lineNumber;
            }

            Assert.That(worldSlots, Is.Zero,
                $"'{LocalGraph}' has {worldSlots} slot(s) marked World (first at line {firstAt}) " +
                "inside a Local system. That input is multiplied by the component's live " +
                "worldToLocal, which is sampled once per effect update and not once per Simulate " +
                "step - so a replayed window stops matching ordinary playback. Set the port's space " +
                "to None in the VFX Graph window; the value is then read in the system's own space.");
        }

        // AN EFFECT THE CAMERA CANNOT SEE MUST STILL SIMULATE, and VFX Graph's default says the
        // opposite: CullDefault skips both the simulation and the bounds update of an instance no
        // camera sees, and since the bounds come FROM the particles, an emitter that spawned nothing
        // yet stays a point that stays off screen. The pool drives every instance by hand
        // (EffectsProvider.Simulate), so those calls are simply dropped and the effect never exists.
        // Measured 2026-09-22 in the game on a level whose emitter sits below the visible band
        // (camera y 39.95, orthographic size 10, emitter y 23.55, viewport y -0.32): 50 steps issued
        // while culled left aliveParticleCount at 0, and moving the same instance into view turned
        // culled off and the particles appeared. The editor did not show it, because the editor's own
        // viewport camera was looking straight at the emitter - hence "works in the editor, absent in
        // the game", with nothing in the level to blame.
        //
        // The cost of CullNone is that an in-frame effect keeps simulating off screen. The pool
        // already hides every slot the FRAME does not carry, so what is bought is determinism
        // (particles authored to fly into view exist before they get there) against GPU work for
        // effects that are alive on the timeline and off screen. A device that cannot afford it
        // lowers FrameStepBudget, which is a setting; this is not.
        //
        // THE WORLD GRAPH HOLDS THE SAME VALUE, for a different reason: visibility is already decided
        // upstream (the frame's own culling and SetEffectsActive hide every slot that should not
        // draw), so VFX Graph's camera cull on top of it is a second, uncoordinated cull that can only
        // drop simulation the pool asked for.

        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        [TestCase(LocalGraph)]
        [TestCase(WorldGraph)]
        public void Graph_NeverCullsItsSimulation(string graph)
        {
            Assert.That(File.Exists(graph), Is.True, $"No effect graph at {graph}");

            var found = -1;
            var matches = 0;

            foreach (var line in File.ReadLines(graph))
            {
                var trimmed = line.TrimStart();
                if (!trimmed.StartsWith(CullingKey, StringComparison.Ordinal)) continue;

                matches++;
                Assert.That(int.TryParse(trimmed[CullingKey.Length..], out found), Is.True,
                    $"'{graph}' has a culling line that is not a number: '{line}'");
            }

            Assert.That(matches, Is.EqualTo(1),
                $"'{graph}' carries {matches} culling lines, expected exactly one - the asset's " +
                "shape changed and this test no longer reads what it thinks it does.");

            Assert.That(found, Is.EqualTo(CullNone),
                $"'{graph}' has m_CullingFlags {found}, expected {CullNone} (CullNone). Anything " +
                "else lets Unity skip the simulation of an effect no camera sees, so a level effect " +
                "off screen emits nothing and plays differently from how it plays in the editor.");
        }
    }
}