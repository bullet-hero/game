using System.Text;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;

namespace BH.Shared.Utils
{
    // A TimelineTimeFormat names the MAXIMUM detail of a label, so every entry point takes the ruler
    // step and prints a component only where the step can make neighbouring labels differ.
    // Allocates nothing beyond the returned string, which the drawers cache. EDITOR_VIEWS.md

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

            // A timecode is a measurement, so every field counts from zero, the frame field included:
            // frame 1 is 0:00.00. The frame NUMBER still counts from one; this is the instant it begins.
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

        // A clock, not a timecode: the transport readout addresses the playhead, which playback runs
        // between grid cells, so a frame spelling froze it. Milliseconds cannot be mistaken for a
        // frame number and give three digits at any framerate. Docs/Editor/EDITOR_VIEWS.md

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

        // No parser on purpose: the playhead field is FieldInputKind.Integer (a phone number pad has
        // no colon), so a frame is typed as a frame whatever format the label spells.

        // A playhead is not on a beat, so a bars label would name the nearest beat rather than where it
        // is; bars degrade to the finest time format, which addresses the exact frame.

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