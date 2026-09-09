using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BH.Core.Utils;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // A TABLE OF SIXTY MIXER PARAMETERS, HAND-MAINTAINED IN THREE PLACES AT ONCE: a string constant
    // naming the parameter, an `Index_` constant giving its slot, and an entry in `Properties`
    // pairing the two. Nothing in the project reads all three together, so the three ways they can
    // fall out of step are all silent:
    //
    //   an index that does not match the entry's position   -> the wrong parameter is written
    //   a name declared with no entry, or the reverse       -> a parameter that is never applied
    //   two entries sharing an index                        -> one effect quietly overwrites another
    //
    // None of those throws, and none of them looks wrong in the source: the file is 250 lines of
    // aligned constants, which is precisely the shape a reader's eye slides over. The indices are
    // used to address a flat per-track array, so a wrong one is a plausible number.
    //
    // `Pitch` and `Volume` are declared beside the rest and are deliberately NOT in `Properties` -
    // they are the track's own two knobs rather than user-authored effect parameters, so "every
    // declared name has an entry" is false on purpose and is stated here rather than left as a
    // discrepancy the next reader has to rediscover.

    /// <summary> AudioGameStatic's parameter table: the indices are a dense permutation, every entry
    /// agrees with its own constants, and the allocation size still covers the count. </summary>
    public class AudioGameStaticTests
    {
        private const string IndexPrefix = "Index_";

        /// <summary> Declared beside the effect parameters but deliberately outside the table. </summary>
        private static readonly string[] NotUserProperties = { AudioGameStatic.Pitch, AudioGameStatic.Volume };

        private static IEnumerable<FieldInfo> Constants<T>() => typeof(AudioGameStatic)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(T));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Properties_HoldsExactlyUserPropertyCountEntries()
        {
            Assert.AreEqual(AudioGameStatic.UserPropertyCount, AudioGameStatic.Properties.Length);
        }

        // The whole point of the array is that a parameter's index IS its slot in it, so the two can
        // never be looked up separately - and an entry inserted in the middle without renumbering is
        // the way that stops being true.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryPropertysIndex_IsItsOwnPositionInTheArray()
        {
            for (var i = 0; i < AudioGameStatic.Properties.Length; i++)
            {
                var property = AudioGameStatic.Properties[i];
                Assert.AreEqual(i, property.Index,
                    $"'{property.Name}' sits at {i} but claims index {property.Index}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryPropertyName_IsPresentExactlyOnce()
        {
            var seen = new HashSet<string>();

            foreach (var property in AudioGameStatic.Properties)
            {
                Assert.IsFalse(string.IsNullOrEmpty(property.Name), "an entry has no name");
                Assert.IsTrue(seen.Add(property.Name), $"'{property.Name}' appears twice in the table");
            }
        }

        // The mixer is addressed by these strings, so a constant whose value is not its own name is
        // a parameter nothing on the mixer answers to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryNameConstant_SpellsItsOwnMemberName()
        {
            var checkedConstants = 0;

            foreach (var field in Constants<string>())
            {
                checkedConstants++;
                Assert.AreEqual(field.Name, (string)field.GetRawConstantValue(),
                    $"the constant {field.Name} does not name itself");
            }

            Assert.GreaterOrEqual(checkedConstants, AudioGameStatic.UserPropertyCount,
                "the reflection filter matched fewer names than the table has entries");
        }

        // The two halves of the pair: an Index_ constant with no matching name, or the reverse, is a
        // parameter half-declared.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryIndexConstant_MatchesTheEntryOfTheSameName()
        {
            var byName = AudioGameStatic.Properties.ToDictionary(property => property.Name);
            var checkedIndices = 0;

            foreach (var field in Constants<int>())
            {
                if (!field.Name.StartsWith(IndexPrefix, System.StringComparison.Ordinal)) continue;

                var name = field.Name[IndexPrefix.Length..];
                checkedIndices++;

                Assert.IsTrue(byName.TryGetValue(name, out var property),
                    $"{field.Name} names '{name}', which has no entry in Properties");
                Assert.AreEqual(property.Index, (int)field.GetRawConstantValue(),
                    $"{field.Name} disagrees with the entry it names");
            }

            Assert.AreEqual(AudioGameStatic.UserPropertyCount, checkedIndices,
                "there is not exactly one Index_ constant per table entry");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryTableEntry_HasBothOfItsConstants()
        {
            var names = Constants<string>().Select(field => field.Name).ToHashSet();
            var indices = Constants<int>().Select(field => field.Name).ToHashSet();

            foreach (var property in AudioGameStatic.Properties)
            {
                Assert.IsTrue(names.Contains(property.Name),
                    $"'{property.Name}' is in the table with no name constant");
                Assert.IsTrue(indices.Contains(IndexPrefix + property.Name),
                    $"'{property.Name}' is in the table with no {IndexPrefix}{property.Name} constant");
            }
        }

        // Stated rather than discovered: these two are the track's own knobs, not authored effect
        // parameters, so their absence from the table is the design and not a gap.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PitchAndVolume_AreDeclaredButDeliberatelyOutsideTheTable()
        {
            var names = AudioGameStatic.Properties.Select(property => property.Name).ToHashSet();

            foreach (var name in NotUserProperties)
            {
                Assert.IsFalse(string.IsNullOrEmpty(name));
                Assert.IsFalse(names.Contains(name),
                    $"'{name}' entered the user-property table - if that is intended, this test is " +
                    "the thing to update, along with UserPropertyCount");
            }
        }

        // The allocation is rounded up on purpose ("to prevent cache misses"), so what matters is
        // that it still covers the table after an entry is added - the number that gets forgotten.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheAllocationSize_StillCoversTheTableAndIsAPowerOfTwo()
        {
            var toAlloc = AudioGameStatic.UserPropertyCountToAlloc;

            Assert.GreaterOrEqual(toAlloc, AudioGameStatic.UserPropertyCount,
                "the table outgrew the buffer it is written into");
            Assert.AreEqual(0, toAlloc & (toAlloc - 1),
                $"{toAlloc} is not a power of two, which is the whole reason it is rounded up");
        }
    }
}
