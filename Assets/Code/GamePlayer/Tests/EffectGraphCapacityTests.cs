using System.IO;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // ONE NUMBER LIVING IN THREE FILES, which is exactly the shape this project pins with a test
    // rather than with a comment - the same reasoning AvatarRulesTests applies to the balance
    // constants. EffectRules.Core.ParticleCount_Max is what the FORMAT permits an author to ask for;
    // `capacity` in each of the two graphs is what a particle system can actually hold. A count above
    // capacity is clamped by the graph and nothing is reported, so the two drifting apart is silent
    // in both directions: raise the rule alone and the format promises particles the runtime drops,
    // lower the graphs alone and legal content stops working.
    //
    // IT READS THE AUTHORED VALUE, not the compiled one, and that is the right half to check here:
    // the compiled capacity is produced from this line by the importer, and the failure this exists
    // to catch is an edit to one file without the other. Checking the compiled value would need
    // GamePlayer.Tests to reference Unity.VisualEffectGraph.Runtime, which it does not.
    //
    // The parse refuses rather than degrades: a file that no longer carries exactly one `capacity:`
    // line fails as a changed asset shape instead of quietly finding nothing to compare.

    /// <summary> The two effect graphs hold exactly what the format lets an author ask for. </summary>
    public class EffectGraphCapacityTests
    {
        private const string LocalGraph = "Assets/Art/VisualEffects/UniversalVFX_Local.vfx";
        private const string WorldGraph = "Assets/Art/VisualEffects/UniversalVFX_World.vfx";

        [Test]
        [TestCase(LocalGraph)]
        [TestCase(WorldGraph)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GraphCapacity_IsTheFormatsParticleCountMax(string path)
        {
            Assert.That(File.Exists(path), Is.True, $"No effect graph at {path}");

            var capacity = ReadCapacity(path);
            Assert.That(capacity, Is.EqualTo((int)EffectRules.Core.ParticleCount_Max),
                $"'{path}' holds {capacity} particles while the format permits " +
                $"{EffectRules.Core.ParticleCount_Max}. Move both or neither - a count above the " +
                "graph's capacity is clamped with nothing reported.");
        }

        // Line-oriented on purpose: the file is ~0.9 MB and the key sits about a third of the way in,
        // so this reads a fraction of it. `stripCapacity`/`m_InstancingCapacity` are different keys
        // and a capital C keeps them out without a stricter pattern.
        private static int ReadCapacity(string path)
        {
            const string key = "  capacity: ";

            var found = -1;
            var matches = 0;

            foreach (var line in File.ReadLines(path))
            {
                if (!line.StartsWith(key, System.StringComparison.Ordinal)) continue;

                matches++;
                Assert.That(int.TryParse(line[key.Length..], out found), Is.True,
                    $"'{path}' has a capacity line that is not a number: '{line}'");
            }

            Assert.That(matches, Is.EqualTo(1),
                $"'{path}' carries {matches} capacity lines, expected exactly one - the asset's " +
                "shape changed and this test no longer reads what it thinks it does.");

            return found;
        }
    }
}
