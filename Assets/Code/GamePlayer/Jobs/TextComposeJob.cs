using BH.Core.Models;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Utils;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.GamePlayer.Jobs
{
    // Turns each text slot's authored characters into the characters actually drawn this frame.
    // This is the reason the text path is a job at all: at the pool's ceiling it is millions of
    // characters a second, and both operations are per-character arithmetic Burst compiles well.
    //
    // Source and output are two separate buffers rather than one edited in place, and that is not
    // an optimisation to undo later: the operations are lossy, so writing over the slot would
    // destroy the very characters the next frame has to read. The alternative is re-copying every
    // string from managed memory every frame, which is what having a source buffer avoids.
    //
    // Safety attributes are deliberately absent on the pointer writes. Execute(textIndex) touches
    // exactly one slot of each buffer, slots are fixed-size and disjoint by construction (see
    // PagedSlotView), and no view's page array is ever written - so there is nothing for the
    // parallel-for restriction to protect.
    //
    // BOTH EFFECTS WALK CHARACTERS, WHILE BOTH COUNTS COUNT CODE UNITS, and that split is deliberate
    // rather than an oversight to tidy up. A char is a UTF-16 code unit and an astral character
    // (every emoji) is two of them, so a loop stepping one unit at a time can keep one half and drop
    // or mask the other - which is not a character at all, and which UniText renders as U+FFFD
    // without reporting anything. Stepping by character closes that: every predicate is asked about
    // the LEAD unit's index and the whole character follows that one answer, so a new
    // TextFillDirection or TextAppearingMode inherits the guarantee without knowing it exists.
    // The COUNTS stay in code units on purpose - `keep` and `hidden` are a fraction of `length`, and
    // re-basing them on characters would change what an authored 0.5 shows on any string where the
    // two differ. That quantization, and the combining marks it leaves split, are priced out in
    // Docs/Issues/PRE_RELEASE_STRUCTURAL_ANALYSIS section 7; this job closes the invalid-character
    // half of it and nothing more.
    //
    // The same rule runs over the MASK, so a mask may itself carry an astral character: a hidden
    // character is replaced by one whole mask character, never by one of its halves. That is the one
    // path here that can make the output LONGER than the source, which is why the writes are bounded
    // by the output slot rather than by the source length.

    /// <summary> Composes each active text slot's drawn characters from its source characters,
    /// applying the appearing mask and then the fill. </summary>
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor =
 Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct TextComposeJob : IJobParallelFor
    {
        // No [ReadOnly] on the views: the attribute belongs on a native container, and these are
        // plain structs. The container each of them holds is its page-address array, already marked
        // inside PagedSlotView - none of them is ever written, including Output, whose characters go
        // out through raw pointers instead.

        /// <summary> Authored characters per slot, as last copied out of TextsGroup. </summary>
        public PagedSlotView<char> Source;

        /// <summary> How much of each source slot is filled. </summary>
        [ReadOnly] public NativeArray<int> SourceLengths;

        /// <summary> Appearing mask characters per slot. </summary>
        public PagedSlotView<char> Masks;

        /// <summary> How much of each mask slot is filled. </summary>
        [ReadOnly] public NativeArray<int> MaskLengths;

        /// <summary> Per-text values and modes resolved by BuildInstancesJob. </summary>
        [ReadOnly] public NativeArray<TextFrameData> FrameTextData;

        /// <summary> Characters to draw, written here. </summary>
        public PagedSlotView<char> Output;

        // An output, not an input: the fill shortens the drawn text, so the provider must be told
        // what to hand UniText rather than assuming the source length.

        /// <summary> How much of each output slot ended up filled. </summary>
        [WriteOnly] public NativeArray<int> OutputLengths;

        public unsafe void Execute(int textIndex)
        {
            var length = SourceLengths[textIndex];
            if (length <= 0)
            {
                OutputLengths[textIndex] = 0;
                return;
            }

            var data = FrameTextData[textIndex];
            var source = Source.GetSlot(textIndex);
            var output = Output.GetSlot(textIndex);

            var appearing = math.saturate(data.Appearing);
            var fillment = math.saturate(data.Fillment);

            // An empty mask leaves hidden characters showing themselves. It is a degenerate authored
            // state (AppearingMask is RuleNotNull and defaults to "X"), and showing the text is the
            // safer of the two readings - the alternative, dropping the character, would make an
            // empty mask silently shorten the line.
            var maskLength = MaskLengths[textIndex];
            var mask = maskLength > 0 ? Masks.GetSlot(textIndex) : (char*)null;

            // Characters, not code units - the two differ only when the mask itself carries an
            // astral character, and every mask authored so far is BMP, which is what the equality
            // below is a fast path for.
            var maskCharacters = mask != null ? CountCharacters(mask, maskLength) : 0;

            // Both random draws are keyed at FrameRules.NoFrame - deliberately NO frame at all,
            // never the playhead. That is what makes the set of hidden characters a property of the
            // OBJECT: pinned, a character hidden at 0.3 is still hidden at 0.6, so raising the value
            // resolves the text. Keyed at the current frame it would reshuffle every frame and read
            // as noise. GetShake is the engine's one deliberately frame-dependent draw; this is the
            // opposite case.
            var orderKey = data.Random.Key(RandomTracks.Object_TextAppearingOrder, FrameRules.NoFrame);
            var glyphKey = data.Random.Key(RandomTracks.Object_TextAppearingGlyph, FrameRules.NoFrame);

            // Explicit half-up rather than math.round, which rounds half to EVEN - an authored 0.5
            // would then hide 2 of 5 characters but 4 of 7, and an even sweep from 0 to 1 would
            // advance in uneven steps. Both fractions land on a half exactly when the author picks
            // (2k+1)/(2*length), which is precisely the round numbers a human types.
            var hidden = (int)math.floor(appearing * length + 0.5f);
            var keep = (int)math.floor(fillment * length + 0.5f);

            // Conceptually appearing runs over the whole string first and the fill then keeps a
            // subset; the loop fuses the two, which is the same thing because both predicates are
            // asked about the ORIGINAL index and length. Deriving the mask from what the fill left
            // instead would recompute which characters are hidden every time the fill moved - with
            // the Random mode that is plainly visible as the mask crawling along the text.
            // Bounded by the OUTPUT slot rather than by length: a mask carrying astral characters
            // can write two code units where the source held one, and the two slots are the same
            // fixed size. Stopping early truncates the drawn text, which is a visible loss; running
            // past the slot writes into the next text's, which is not.
            var capacity = Output.SlotLength;

            var written = 0;
            var lead = 0;
            while (lead < length)
            {
                var width = CharacterWidth(source, length, lead);

                if (!Keep(lead, length, keep, data.FillDirection))
                {
                    lead += width;
                    continue;
                }

                if (mask != null && IsHidden(lead, length, hidden, appearing, data.AppearingMode, orderKey))
                {
                    // The same draw as before over a BMP mask - maskCharacters equals maskLength
                    // there, so every level authored to date picks exactly the character it used to.
                    var pick = (int)(glyphKey.Next(lead) * maskCharacters) % maskCharacters;
                    var offset = maskCharacters == maskLength
                        ? pick
                        : OffsetOfCharacter(mask, maskLength, pick);
                    var maskWidth = CharacterWidth(mask, maskLength, offset);

                    if (written + maskWidth > capacity) break;

                    output[written++] = mask[offset];
                    if (maskWidth == 2) output[written++] = mask[offset + 1];

                    lead += width;
                    continue;
                }

                if (written + width > capacity) break;

                output[written++] = source[lead];
                if (width == 2) output[written++] = source[lead + 1];

                lead += width;
            }

            OutputLengths[textIndex] = written;
        }

        /// <summary> How many code units the character starting here takes: two for a surrogate
        /// pair, one for everything else - a half with no partner included, since repairing authored
        /// damage is not this job's call. </summary>
        private static unsafe int CharacterWidth(char* text, int length, int index)
            => index + 1 < length && SurrogateUtils.IsPair(text[index], text[index + 1]) ? 2 : 1;

        /// <summary> How many characters - not code units - the text holds. </summary>
        private static unsafe int CountCharacters(char* text, int length)
        {
            var count = 0;
            for (var index = 0; index < length; index += CharacterWidth(text, length, index))
                count++;
            return count;
        }

        /// <summary> Where the ordinal-th character starts. Only ever walked over a mask, which is
        /// TextRules.MaxAppearingMask long at worst, and only when that mask is not all BMP. </summary>
        private static unsafe int OffsetOfCharacter(char* text, int length, int ordinal)
        {
            var index = 0;
            while (ordinal > 0 && index < length)
            {
                index += CharacterWidth(text, length, index);
                ordinal--;
            }

            return index;
        }

        /// <summary> Whether the fill has reached this character yet. Every direction is one
        /// predicate over the index, so the four of them cost the same as one. </summary>
        private static bool Keep(int index, int length, int keep, TextFillDirection direction)
        {
            if (keep >= length) return true;
            if (keep <= 0) return false;

            switch (direction)
            {
                case TextFillDirection.Backward:
                    return index >= length - keep;

                case TextFillDirection.FromCenter:
                {
                    var start = (length - keep) / 2;
                    return index >= start && index < start + keep;
                }

                // The only direction whose kept characters are not contiguous - the middle is what
                // is missing. They are written packed rather than padded, so the two ends meet;
                // padding would leave a hole that fights the object's own alignment.
                case TextFillDirection.ToCenter:
                {
                    var head = keep / 2;
                    var tail = keep - head;
                    return index < head || index >= length - tail;
                }

                default:
                    return index < keep;
            }
        }

        /// <summary> Whether this character is still behind the mask. </summary>
        private static bool IsHidden(int index, int length, int hidden, float appearing,
            TextAppearingMode mode, in RandomKey orderKey)
        {
            if (hidden <= 0) return false;
            if (hidden >= length) return true;

            switch (mode)
            {
                case TextAppearingMode.Forward:
                    return index >= length - hidden;

                case TextAppearingMode.Backward:
                    return index < hidden;

                // Compared against the fraction itself rather than against a rank in a sorted list:
                // no sorting, no allocation, and monotone in the value, which is the property that
                // makes the text resolve rather than flicker. The count only lands near `hidden` on
                // average, which is the accepted trade for those three.
                default:
                    return orderKey.Next(index) < appearing;
            }
        }
    }
}
