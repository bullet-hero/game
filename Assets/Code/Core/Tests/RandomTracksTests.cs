using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BH.Core.Utils;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The regression these exist for: the player band was declared at 0x0401-0x0403, which the audio
    // band already occupied. Nothing reported it - a collision in the track id is invisible unless
    // two families also share a RandomSource, and today they do not (Global's layer 0 / frame 0
    // against ForTrack's layer and span start). So the defect was latent, would have become live the
    // day any level-global feature drew from an audio-shaped source, and the fix was frozen forever
    // at release. Reflection rather than a hand-written list because a hand-written list is exactly
    // what failed to notice the first time.

    [TestFixture]
    public class RandomTracksTests
    {
        private static IEnumerable<FieldInfo> Constants(System.Type type, string prefix) =>
            type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
                .Where(field => field.IsLiteral && field.FieldType == typeof(int))
                .Where(field => field.Name.StartsWith(prefix));

        private static Dictionary<string, int> DeclaredTracks() =>
            Constants(typeof(RandomTracks), string.Empty)
                .ToDictionary(field => field.Name, field => (int)field.GetRawConstantValue());

        private static Dictionary<string, int> EffectTracks() =>
            Constants(typeof(EffectGameStatic), "Index_")
                .ToDictionary(field => field.Name,
                    field => RandomTracks.Effect((int)field.GetRawConstantValue()));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryTrack_IsUnique()
        {
            var tracks = DeclaredTracks();
            foreach (var effect in EffectTracks())
                tracks.Add(effect.Key, effect.Value);

            var collisions = tracks
                .GroupBy(track => track.Value)
                .Where(group => group.Count() > 1)
                .Select(group => $"0x{group.Key:X4}: {string.Join(", ", group.Select(t => t.Key))}")
                .ToArray();

            Assert.IsEmpty(collisions, "Tracks sharing an id draw identical random values whenever " +
                                       "their sources agree:\n" + string.Join("\n", collisions));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        // The effect band is the only computed one, so its headroom is a property of how many
        // EffectGameStatic properties exist rather than of anything written in RandomTracks - which
        // is what makes it the band that can grow into its neighbour without anyone editing a line.
        public void EffectBand_DoesNotReachTheNextBand()
        {
            var highest = EffectTracks().Values.Max();

            Assert.Less(highest, RandomTracks.Effect_Graph,
                "The computed effect band has grown into the VFX graph seed's own band.");
        }
    }
}
