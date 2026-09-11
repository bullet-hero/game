using BH.Core.Models;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Text;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;

namespace BH.GamePlayer.Tests
{
    /// <summary>
    /// TextComposeJob against real paged buffers. Execute is called directly rather than scheduled -
    /// what needs pinning is the slot arithmetic and the two per-character operations, not Unity's
    /// scheduler.
    /// </summary>
    public class TextComposeJobTests
    {
        private const int SlotLength = 32;
        private const int SlotsPerPage = 4;
        private const int MaskSlotLength = 8;

        // Both helpers take the NativeArray by value on purpose. A copy aliases the same memory -
        // that is the whole basis of handing one to a job - and it is also what lets a test write
        // through it at all: `using var` makes the local readonly, so an indexer assignment straight
        // onto it is CS1654.
        private static void Fill(PagedBufferManaged<char> buffer, NativeArray<int> lengths,
            int slotIndex, string text)
        {
            text.CopyTo(0, buffer.GetPage(slotIndex), buffer.GetOffsetInPage(slotIndex), text.Length);
            SetLength(lengths, slotIndex, text.Length);
        }

        private static void SetLength(NativeArray<int> lengths, int slotIndex, int length)
            => lengths[slotIndex] = length;

        private static void SetData(NativeArray<TextFrameData> data, int slotIndex, TextFrameData value)
            => data[slotIndex] = value;

        private static string Read(PagedBufferManaged<char> buffer, NativeArray<int> lengths, int slotIndex)
            => new(buffer.GetPage(slotIndex), buffer.GetOffsetInPage(slotIndex), lengths[slotIndex]);

        /// <summary> Both effects off - fully written, nothing hidden - which is what an object with
        /// no keyframes on either track resolves to. </summary>
        private static TextFrameData Off => new()
        {
            Fillment = 1f,
            Appearing = 0f,
            FillDirection = TextFillDirection.Forward,
            AppearingMode = TextAppearingMode.Random,
            Random = new RandomSource(12345u, 7, 30),
        };

        /// <summary> One-slot fixture: source, mask, frame data and both length arrays. </summary>
        private sealed class Fixture : System.IDisposable
        {
            public readonly PagedBufferManaged<char> Source = new(SlotLength, SlotsPerPage, 4);
            public readonly PagedBufferManaged<char> Masks = new(MaskSlotLength, SlotsPerPage, 4);
            public readonly PagedBufferManaged<char> Output = new(SlotLength, SlotsPerPage, 4);

            public readonly NativeArray<int> SourceLengths = new(4, Allocator.Temp);
            public readonly NativeArray<int> MaskLengths = new(4, Allocator.Temp);
            public readonly NativeArray<int> OutputLengths = new(4, Allocator.Temp);
            public readonly NativeArray<TextFrameData> Data = new(4, Allocator.Temp);

            public TextComposeJob Job => new()
            {
                Source = Source.View,
                SourceLengths = SourceLengths,
                Masks = Masks.View,
                MaskLengths = MaskLengths,
                FrameTextData = Data,
                Output = Output.View,
                OutputLengths = OutputLengths,
            };

            public string Run(int slotIndex = 0)
            {
                Job.Execute(slotIndex);
                return Read(Output, OutputLengths, slotIndex);
            }

            public void Dispose()
            {
                Source.Dispose();
                Masks.Dispose();
                Output.Dispose();
                SourceLengths.Dispose();
                MaskLengths.Dispose();
                OutputLengths.Dispose();
                Data.Dispose();
            }
        }

        private static Fixture Create(string text, TextFrameData data, string mask = "X")
        {
            var fixture = new Fixture();
            Fill(fixture.Source, fixture.SourceLengths, 0, text);
            Fill(fixture.Masks, fixture.MaskLengths, 0, mask);
            SetData(fixture.Data, 0, data);
            return fixture;
        }

        // ==================== Both effects off ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_BothEffectsOff_ReproducesTheSourceExactly()
        {
            using var fixture = Create("hello world", Off);

            Assert.AreEqual("hello world", fixture.Run());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Execute_EmptySlot_WritesZeroLength()
        {
            using var fixture = new Fixture();
            SetData(fixture.Data, 0, Off);

            fixture.Job.Execute(0);

            Assert.AreEqual(0, fixture.OutputLengths[0]);
        }

        // A pool slot outlives the text in it: an object leaves the frame and the slot is reused for
        // one with nothing to draw. The stale length has to be cleared, or the provider hands UniText
        // the previous text's character count over the new slot's contents.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_SlotThatBecameEmpty_ClearsTheStaleLength()
        {
            using var fixture = Create("was here", Off);

            fixture.Job.Execute(0);
            Assert.AreEqual(8, fixture.OutputLengths[0]);

            SetLength(fixture.SourceLengths, 0, 0);
            fixture.Job.Execute(0);

            Assert.AreEqual(0, fixture.OutputLengths[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_EverySlotAcrossSeveralPages_StaysInItsOwnSlot()
        {
            using var fixture = new Fixture();

            for (var slotIndex = 0; slotIndex < 4; slotIndex++)
            {
                Fill(fixture.Source, fixture.SourceLengths, slotIndex, $"slot-{slotIndex}");
                Fill(fixture.Masks, fixture.MaskLengths, slotIndex, "X");
                SetData(fixture.Data, slotIndex, Off);
            }

            var job = fixture.Job;
            for (var slotIndex = 0; slotIndex < 4; slotIndex++) job.Execute(slotIndex);

            for (var slotIndex = 0; slotIndex < 4; slotIndex++)
                Assert.AreEqual($"slot-{slotIndex}", Read(fixture.Output, fixture.OutputLengths, slotIndex),
                    $"Slot {slotIndex} did not compose its own text");
        }

        // ==================== Fillment ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_FillForward_KeepsThePrefix()
        {
            var data = Off;
            data.Fillment = 0.5f;
            data.FillDirection = TextFillDirection.Forward;

            using var fixture = Create("abcdefgh", data);

            Assert.AreEqual("abcd", fixture.Run());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_FillBackward_KeepsTheSuffix()
        {
            var data = Off;
            data.Fillment = 0.5f;
            data.FillDirection = TextFillDirection.Backward;

            using var fixture = Create("abcdefgh", data);

            Assert.AreEqual("efgh", fixture.Run());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_FillFromCenter_KeepsTheMiddle()
        {
            var data = Off;
            data.Fillment = 0.5f;
            data.FillDirection = TextFillDirection.FromCenter;

            using var fixture = Create("abcdefgh", data);

            Assert.AreEqual("cdef", fixture.Run());
        }

        // The one direction whose kept characters are not contiguous: the middle is what is missing,
        // and the two ends are written packed rather than padded.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_FillToCenter_KeepsBothEndsAndDropsTheMiddle()
        {
            var data = Off;
            data.Fillment = 0.5f;
            data.FillDirection = TextFillDirection.ToCenter;

            using var fixture = Create("abcdefgh", data);

            Assert.AreEqual("abgh", fixture.Run());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Execute_FillZero_WritesNothing()
        {
            var data = Off;
            data.Fillment = 0f;

            using var fixture = Create("abcdefgh", data);

            Assert.AreEqual(string.Empty, fixture.Run());
            Assert.AreEqual(0, fixture.OutputLengths[0]);
        }

        // Both fractions scale by the length and round, and a half falls out of ordinary authored
        // values - 0.5 of an odd length is the commonest of them. Rounding half to even (which is
        // what math.round does) makes that case depend on the parity of the product: 5 characters
        // would keep 2 and 7 would keep 4, so "half" is on the short side of one string and the long
        // side of the next. The tests above cannot see it - an 8-character string only lands on a
        // half at 0.0625 and its odd multiples.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_FillHalfOfAnOddLength_RoundsUp()
        {
            var data = Off;
            data.Fillment = 0.5f;
            data.FillDirection = TextFillDirection.Forward;

            using var fixture = Create("abcde", data);

            Assert.AreEqual("abc", fixture.Run());
        }

        // ==================== Appearing ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_AppearingHalfOfAnOddLength_RoundsUp()
        {
            var data = Off;
            data.Appearing = 0.5f;
            data.AppearingMode = TextAppearingMode.Forward;

            using var fixture = Create("abcde", data);

            Assert.AreEqual("abXXX", fixture.Run());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_AppearingForward_HidesTheTail()
        {
            var data = Off;
            data.Appearing = 0.5f;
            data.AppearingMode = TextAppearingMode.Forward;

            using var fixture = Create("abcdefgh", data);

            Assert.AreEqual("abcdXXXX", fixture.Run());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_AppearingBackward_HidesTheHead()
        {
            var data = Off;
            data.Appearing = 0.5f;
            data.AppearingMode = TextAppearingMode.Backward;

            using var fixture = Create("abcdefgh", data);

            Assert.AreEqual("XXXXefgh", fixture.Run());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Execute_AppearingFull_HidesEverything()
        {
            var data = Off;
            data.Appearing = 1f;
            data.AppearingMode = TextAppearingMode.Random;

            using var fixture = Create("abcdefgh", data);

            Assert.AreEqual("XXXXXXXX", fixture.Run());
        }

        // The property that separates "text resolving" from "text flickering", and the whole reason
        // the per-character draw is keyed at frame 0 rather than at the playhead: raising the
        // fraction may only ADD hidden characters, never swap which ones are hidden.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Execute_AppearingRandom_IsMonotoneInTheFraction()
        {
            const string source = "the quick brown fox jumps";
            var previous = string.Empty;

            for (var step = 0; step <= 10; step++)
            {
                var data = Off;
                data.Appearing = step / 10f;
                data.AppearingMode = TextAppearingMode.Random;

                using var fixture = Create(source, data);
                var current = fixture.Run();

                if (step > 0)
                {
                    for (var i = 0; i < source.Length; i++)
                        if (previous[i] == 'X' && source[i] != 'X')
                            Assert.AreEqual('X', current[i],
                                $"Character {i} was hidden at a lower fraction and came back at {data.Appearing}");
                }

                previous = current;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_AppearingRandom_SameSourceTwice_ProducesTheSameMask()
        {
            var data = Off;
            data.Appearing = 0.5f;

            using var first = Create("the quick brown fox", data);
            using var second = Create("the quick brown fox", data);

            Assert.AreEqual(first.Run(), second.Run());
        }

        // Two objects differing only in their random source must not mask identically - otherwise the
        // key is not actually reaching the job.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_AppearingRandom_DifferentRandomSource_ProducesADifferentMask()
        {
            var first = Off;
            first.Appearing = 0.5f;

            var second = first;
            second.Random = new RandomSource(999u, 3, 12);

            using var a = Create("the quick brown fox jumps over", first);
            using var b = Create("the quick brown fox jumps over", second);

            Assert.AreNotEqual(a.Run(), b.Run());
        }

        // ==================== Mask ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_MultiCharacterMask_UsesOnlyItsOwnCharacters()
        {
            var data = Off;
            data.Appearing = 1f;

            using var fixture = Create("abcdefghij", data, "#@%");

            foreach (var character in fixture.Run())
                Assert.IsTrue(character is '#' or '@' or '%', $"'{character}' is not one of the mask characters");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_EmptyMask_LeavesHiddenCharactersShowing()
        {
            var data = Off;
            data.Appearing = 1f;

            using var fixture = Create("abcdefgh", data, string.Empty);

            Assert.AreEqual("abcdefgh", fixture.Run());
        }

        // ==================== Both together ====================

        // Which characters are hidden is decided over the ORIGINAL string, so moving the fill cannot
        // reshuffle the mask - only reveal more of what was already decided.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Execute_FillDoesNotRecomputeTheMask()
        {
            const string source = "the quick brown fox";

            var full = Off;
            full.Appearing = 0.5f;
            using var fullFixture = Create(source, full);
            var fullResult = fullFixture.Run();

            var half = full;
            half.Fillment = 0.5f;
            using var halfFixture = Create(source, half);
            var halfResult = halfFixture.Run();

            Assert.AreEqual(fullResult[..halfResult.Length], halfResult,
                "The fill changed which characters the mask covers");
        }

        // ==================== Surrogate pairs ====================

        // Both effects index CODE UNITS, and an astral character is two of them, so the only thing
        // standing between an emoji and a lone half is that both halves are decided by the LEAD's
        // index and written together. Nothing downstream reports a violation: UniText answers a lone
        // surrogate with U+FFFD (UnicodeData), so the failure is a replacement box in a screenshot
        // nobody takes. These fixtures are where it is caught instead.
        //
        // What they do NOT claim is grapheme correctness - a combining mark is still its own index,
        // and the counts are still code-unit counts. See Docs/Issues/PRE_RELEASE_STRUCTURAL_ANALYSIS
        // section 7 for why that quantization was left where it is.

        /// <summary> U+1F44D THUMBS UP: one character to a reader, two code units to this job.
        /// Written escaped so the fixture cannot depend on this file's own encoding. </summary>
        private const string Thumb = "👍";

        /// <summary> Fails on any surrogate not sitting next to its own other half. </summary>
        private static void AssertNoLoneSurrogate(string value, string because)
        {
            for (var index = 0; index < value.Length; index++)
            {
                var character = value[index];
                if (char.IsHighSurrogate(character))
                {
                    Assert.IsTrue(index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]),
                        $"{because}: a high surrogate at {index} has no low half");
                    index++;
                    continue;
                }

                Assert.IsFalse(char.IsLowSurrogate(character),
                    $"{because}: a low surrogate at {index} has no high half");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_FillStoppingInsideAPair_KeepsThePairWhole()
        {
            var data = Off;
            data.Fillment = 0.5f; // six code units, so the fill stops at three - inside the second pair

            using var fixture = Create(Thumb + Thumb + Thumb, data);
            var result = fixture.Run();

            AssertNoLoneSurrogate(result, "The fill split a surrogate pair");
            Assert.AreEqual(Thumb + Thumb, result);
        }

        // The replacement is per CHARACTER, not per code unit: a hidden pair costs one mask
        // character, so the drawn text shortens rather than doubling the mask up.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_HiddenPair_IsReplacedByOneMaskCharacter()
        {
            var data = Off;
            data.Appearing = 1f;

            using var fixture = Create(Thumb + Thumb, data);

            Assert.AreEqual("XX", fixture.Run());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_MaskCarryingAPair_NeverEmitsHalfOfIt()
        {
            var data = Off;
            data.Appearing = 1f;

            using var fixture = Create("abc", data, Thumb);
            var result = fixture.Run();

            AssertNoLoneSurrogate(result, "The mask emitted half of its own character");
            Assert.AreEqual(Thumb + Thumb + Thumb, result);
        }

        // ToCenter is the direction with the most to lose: its two kept ends are written PACKED, so
        // a half left behind by one end lands against whatever the other end starts with.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Execute_ToCenterFillOnPairs_KeepsBothEndsWhole()
        {
            var data = Off;
            data.Fillment = 0.5f;
            data.FillDirection = TextFillDirection.ToCenter;

            using var fixture = Create(Thumb + "ab" + Thumb, data);
            var result = fixture.Run();

            AssertNoLoneSurrogate(result, "ToCenter split a surrogate pair");
            Assert.AreEqual(Thumb + Thumb, result);
        }

        // Enumerated rather than listed, and that is the point: a new TextFillDirection or
        // TextAppearingMode is covered the day it is declared, without this fixture being touched.
        // The predicates are asked about the lead index only, so the property holds for a direction
        // this test has never seen.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Execute_EveryDirectionAndMode_NeverSplitsAPair()
        {
            const string source = "a" + Thumb + "b" + Thumb + Thumb + "c";
            var masks = new[] { "X", Thumb, "#" + Thumb };

            foreach (TextFillDirection direction in System.Enum.GetValues(typeof(TextFillDirection)))
            foreach (TextAppearingMode mode in System.Enum.GetValues(typeof(TextAppearingMode)))
            foreach (var mask in masks)
                for (var fill = 0; fill <= 10; fill++)
                for (var appearing = 0; appearing <= 10; appearing++)
                {
                    var data = Off;
                    data.FillDirection = direction;
                    data.AppearingMode = mode;
                    data.Fillment = fill / 10f;
                    data.Appearing = appearing / 10f;

                    using var fixture = Create(source, data, mask);

                    AssertNoLoneSurrogate(fixture.Run(),
                        $"{direction}/{mode} at fill {fill / 10f} appearing {appearing / 10f} " +
                        $"with mask \"{mask}\" split a surrogate pair");
                }
        }
    }
}
