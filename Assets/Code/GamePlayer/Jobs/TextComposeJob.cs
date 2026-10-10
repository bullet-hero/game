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
    // Turns each text slot's authored characters into the characters drawn this frame; a job because at the
    // pool's ceiling it is millions of characters a second. Source and output are separate buffers: the
    // operations are lossy. Surrogates, code units, astral masks: Assets/Code/GamePlayer/Providers/CLAUDE.md.

    /// <summary> Composes each active text slot's drawn characters from its source characters,
    /// applying the appearing mask and then the fill. </summary>
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor =
 Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct TextComposeJob : IJobParallelFor
    {
        // No [ReadOnly] on the views: the attribute belongs on a native container, and these are plain
        // structs. Their page-address array is already marked inside PagedSlotView; Output goes out through
        // raw pointers.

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

            // An empty mask leaves hidden characters showing themselves: a degenerate state (AppearingMask is
            // RuleNotNull), and showing the text is safer than silently shortening the line.
            var maskLength = MaskLengths[textIndex];
            var mask = maskLength > 0 ? Masks.GetSlot(textIndex) : (char*)null;

            // Characters, not code units - the two differ only when the mask itself carries an
            // astral character, and every mask authored so far is BMP, which is what the equality
            // below is a fast path for.
            var maskCharacters = mask != null ? CountCharacters(mask, maskLength) : 0;

            // Both random draws are keyed at FrameRules.NoFrame, never the playhead: the hidden set is a
            // property of the OBJECT (hidden at 0.3 is still hidden at 0.6, so raising the value resolves the
            // text).
            var orderKey = data.Random.Key(RandomTracks.Object_TextAppearingOrder, FrameRules.NoFrame);
            var glyphKey = data.Random.Key(RandomTracks.Object_TextAppearingGlyph, FrameRules.NoFrame);

            // Explicit half-up, not math.round (half to EVEN): 0.5 would hide 2 of 5 characters but 4 of 7,
            // and an even sweep would advance in uneven steps.
            var hidden = (int)math.floor(appearing * length + 0.5f);
            var keep = (int)math.floor(fillment * length + 0.5f);

            // Appearing and fill are fused: both predicates see the ORIGINAL index and length. Bounded by the
            // OUTPUT slot, not length: an astral mask writes two units where the source held one.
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

                // Compared against the fraction itself, not a rank in a sorted list: no sorting, no
                // allocation, and monotone in the value (the text resolves rather than flickers). `hidden` is
                // hit on average.
                default:
                    return orderKey.Next(index) < appearing;
            }
        }
    }
}
