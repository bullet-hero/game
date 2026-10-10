using System.IO;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // EffectRules.Core.ParticleCount_Max (the FORMAT) and `capacity` in each of the two graphs must agree;
    // drift is silent both ways. Reads the authored text (the compiled value needs
    // Unity.VisualEffectGraph.Runtime) and parses exactly one line.

    /// <summary> The two effect graphs hold exactly what the format lets an author ask for. </summary>
    public class EffectGraphCapacityTests
    {
        private const string LocalGraph = "Assets/Art/VisualEffects/UniversalVFX_Local.vfx";
        private const string WorldGraph = "Assets/Art/VisualEffects/UniversalVFX_World.vfx";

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
