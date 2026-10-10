using System;
using System.IO;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
// A WORLD-MARKED slot in the LOCAL graph breaks replay: ConvertSpace multiplies by the component's LIVE
// worldToLocal, resampled once per update, but a replay issues many steps under one transform. Both slots
// must be space-less (EFFECTS_HISTORY.md). The world graph is not checked.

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

        // An effect the camera cannot see must still simulate: the default CullDefault drops the simulation
        // and bounds update of an unseen instance. Both graphs hold CullNone; the cost is off-screen GPU
        // work, bounded by FrameStepBudget (EFFECTS_HISTORY.md).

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