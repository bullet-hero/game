using System.Text;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;

namespace BH.Shared.Utils
{
    // AUTO-PRECISION IS THE HALF OF THIS THAT IS NOT OBVIOUS, and it is why every entry point takes
    // a step. A TimelineTimeFormat names the MAXIMUM detail a label may carry, never the exact text:
    // printed literally, TimecodeFrames on a ruler stepping in whole seconds would spell every label
    // "0:21:00", "0:22:00" - a column of zeroes wide enough to shrink the font, carrying nothing. So
    // a component is printed only where the step can make it differ between two neighbouring labels,
    // which collapses TimecodeFrames into Timecode exactly when the frame field would be constant.
    // The step is a caller's argument rather than state here because the ruler already computes it
    // and the readout has none (it passes 1 - the playhead moves one frame at a time, so every
    // component varies).
    //
    // Nothing here allocates beyond the returned string, and the returned string is what the drawers
    // cache: a ruler formats a couple of dozen labels per redraw, and both callers key a cache on
    // the frame.

    /// <summary>
    /// Spells a frame the way <see cref="TimelineTimeFormat"/> asks - for a timeline ruler and for
    /// the playhead readout, which is one implementation on purpose so the two cannot disagree.
    /// </summary>
    public static class TimeTextFormatter
    {
        private static readonly StringBuilder Builder = new(24);

        /// <summary> Seconds in an hour - the point where a timecode grows an hours field. </summary>
        private const int SecondsPerHour = 3600;

        private const int MillisecondsPerSecond = 1000;

        /// <summary> Width of the millisecond field - fixed, unlike the frame field's. </summary>
        private const int MillisecondDigits = 3;

        private const int SecondsPerMinute = 60;

        /// <summary>
        /// One label's text. <paramref name="stepFrames"/> is the distance to the next label and
        /// decides which components carry information (see the file header); pass 1 where every
        /// frame is addressed, as the playhead readout does. <paramref name="fixedWidth"/> pads the
        /// leading field so a readout does not jitter as the playhead runs - a ruler wants it off,
        /// since a label is centred on its own tick. <paramref name="frameSeparator"/> exists for
        /// <see cref="FrameUtils.ToTimeText"/>, whose "MM:SS.FF" shape predates this type and is
        /// what the inspector's frame captions read.
        ///
        /// <see cref="TimelineTimeFormat.BarsBeats"/> is answered as
        /// <see cref="TimelineTimeFormat.Timecode"/> here: bars exist only against a tempo map,
        /// which this has no access to by design - see <see cref="FormatBars"/>.
        /// </summary>
        public static string Format(int frame, int framerate, TimelineTimeFormat format,
            int stepFrames, bool fixedWidth = false, char frameSeparator = ':')
        {
            FrameRules.AssertFramerate(framerate);
            FrameRules.AssertFrame(frame);

            if (format == TimelineTimeFormat.Frames)
                return frame.ToString();

            if (stepFrames < 1) stepFrames = 1;

            // The frame field is the one auto-precision actually removes: below a second of step it
            // is what tells two labels apart, at or above one it is the same digits on every label.
            var withFrames = format == TimelineTimeFormat.TimecodeFrames && stepFrames < framerate;

            // A TIMECODE IS A MEASUREMENT, NOT A NAME, and every one of its fields therefore
            // counts from zero - the frame field included, however much it looks like a frame
            // number. It is not one: it is the subdivision of a second, exactly as the seconds
            // field is the subdivision of a minute, and it answers "how far past the second is
            // this" rather than "which frame is this". Spelling it from one made truncation LIE -
            // ".60" cut down to "0:00" claims a whole second that has not passed - and made a
            // timecode disagree with every editor an author has ever used. So the timeline's first
            // frame is 0:00.00, its sixtieth is 0:00.59, and its sixty-first is 0:01.00.
            //
            // The frame NUMBER still counts from one, and that is not a contradiction: a frame is
            // a cell with a name, an instant is a point on a ruler. The timecode measures the
            // instant the named cell BEGINS.
            var elapsed = frame - FrameRules.MinFrame;

            var totalSeconds = elapsed / framerate;
            var frames = elapsed % framerate;
            var hours = totalSeconds / SecondsPerHour;
            var minutes = totalSeconds / SecondsPerMinute % SecondsPerMinute;
            var seconds = totalSeconds % SecondsPerMinute;

            Builder.Clear();

            // Hours appear only once the level reaches them rather than always: at 60 fps
            // FrameRules.MaxFrameDuration is 4.6 hours, so a level that needs the field is real, and
            // one that does not would pay a constant "0:" on every label for it.
            if (hours > 0)
            {
                AppendPadded(Builder, hours, fixedWidth ? 2 : 1);
                Builder.Append(':');
                AppendPadded(Builder, minutes, 2);
            }
            else
            {
                AppendPadded(Builder, minutes, fixedWidth ? 2 : 1);
            }

            Builder.Append(':');
            AppendPadded(Builder, seconds, 2);

            if (withFrames)
            {
                Builder.Append(frameSeparator);
                AppendPadded(Builder, frames, FrameDigits(framerate));
            }

            return Builder.ToString();
        }

        // A CLOCK, NOT A TIMECODE, and the transport readout is the only thing that wants one. Every
        // other readout here spells a FRAME - a cell, snapped to the grid - because that is what it
        // is addressing. The transport answers "where is the playhead", and the playhead is not on
        // the grid: scrubbing lands it on a cell, but playback runs it continuously through them, so
        // spelling it as a frame froze it into 16 ms steps and hid the one fact the readout exists
        // to show. Handed the clock instead, it reads the grid exactly while paused - a scrub writes
        // ToTime(frame) into the clock, which is the cell's own instant - and runs smoothly while
        // playing, with no mode to switch between the two.
        //
        // Milliseconds rather than a frame field for the reason the frame field would reintroduce:
        // a frame NUMBER counts from one and a sub-second field measures from zero, so frame 60
        // beside ".59" reads as one quantity contradicting itself. Milliseconds cannot be mistaken
        // for a frame number. Three digits at any framerate, where the frame field grew with it.

        /// <summary> A clock reading - "MM:SS.mmm", or "H:MM:SS.mmm" once the level reaches an hour.
        /// Takes SECONDS, not a frame, and is the one entry point here that does. </summary>
        public static string FormatMillis(float seconds, bool fixedWidth = false, char separator = '.')
        {
            // Rounded rather than floored, because the caller's seconds are a float that carries a
            // frame's instant: (61-1)/60 arrives as 0.99999994, and flooring spells that 0:00.999.
            var totalMillis = seconds > 0f ? (int)(seconds * MillisecondsPerSecond + 0.5f) : 0;

            var totalSeconds = totalMillis / MillisecondsPerSecond;
            var millis = totalMillis % MillisecondsPerSecond;
            var hours = totalSeconds / SecondsPerHour;
            var minutes = totalSeconds / SecondsPerMinute % SecondsPerMinute;
            var wholeSeconds = totalSeconds % SecondsPerMinute;

            Builder.Clear();

            if (hours > 0)
            {
                AppendPadded(Builder, hours, fixedWidth ? 2 : 1);
                Builder.Append(':');
                AppendPadded(Builder, minutes, 2);
            }
            else
            {
                AppendPadded(Builder, minutes, fixedWidth ? 2 : 1);
            }

            Builder.Append(':');
            AppendPadded(Builder, wholeSeconds, 2);
            Builder.Append(separator);
            AppendPadded(Builder, millis, MillisecondDigits);

            return Builder.ToString();
        }

        /// <summary>
        /// One bar/beat label - "11" or "11.3", one-based on both counts the way an author says them
        /// out loud. <paramref name="withBeat"/> is the same auto-precision decision
        /// <see cref="Format"/> makes about frames: a ruler stepping in whole bars prints the beat
        /// as ".1" on every label.
        /// </summary>
        public static string FormatBars(int bar, int beat, bool withBeat)
        {
            if (!withBeat) return bar.ToString();

            Builder.Clear();
            AppendPadded(Builder, bar, 1);
            Builder.Append('.');
            AppendPadded(Builder, beat, 1);
            return Builder.ToString();
        }

        // THERE IS NO PARSER HERE, and that is a fact about the one field that takes a frame by
        // typing rather than an omission: the playhead readout registers as FieldInputKind.Integer,
        // which opens a NUMBER PAD on a phone - a colon cannot be typed into it at all. So a frame is
        // entered as a frame whichever format the label is currently spelling, and the format stays a
        // display decision end to end.

        // A PLAYHEAD IS NOT ON A BEAT, which is why the readout cannot spell one. It sits wherever
        // the clock left it, so "11.3" would name the beat it is nearest rather than where it is -
        // a ruler LABEL is anchored to the beat it marks and has no such problem. Bars therefore
        // degrade to the finest time format, which addresses the exact frame the playhead is on.

        /// <summary> The format a single-frame readout may use, given what the author picked. </summary>
        public static TimelineTimeFormat ForReadout(TimelineTimeFormat format) =>
            format == TimelineTimeFormat.BarsBeats ? TimelineTimeFormat.TimecodeFrames : format;

        // Measured against one BELOW the framerate, because the frame field is an offset inside
        // the second and counts from zero: at 60 fps the largest number it prints is 59. A width
        // that fits every value is the whole point - the readout must not jitter wider anywhere.

        /// <summary> Digits the frame field needs at this framerate - two at 60 fps, three at 1000. </summary>
        public static int FrameDigits(int framerate)
        {
            var last = framerate - 1;
            var digits = 1;
            while (last >= 10)
            {
                last /= 10;
                digits++;
            }

            return digits;
        }

        private static readonly int[] Pow10 =
            { 1, 10, 100, 1000, 10000, 100000, 1000000, 10000000, 100000000, 1000000000 };

        // Digit by digit rather than Append(int), for the reason FrameUtils.AppendIntPadded already
        // writes its own: the int overload formats through a temporary string, and this runs once
        // per label per redraw.
        private static void AppendPadded(StringBuilder builder, int value, int minDigits)
        {
            var digits = 1;
            var probe = value;
            while (probe >= 10)
            {
                probe /= 10;
                digits++;
            }

            for (var i = digits; i < minDigits; i++)
                builder.Append('0');

            var remaining = value;
            var divisor = Pow10[digits - 1];
            for (var i = 0; i < digits; i++)
            {
                var digit = remaining / divisor;
                builder.Append((char)('0' + digit));
                remaining -= digit * divisor;
                divisor /= 10;
            }
        }
    }
}