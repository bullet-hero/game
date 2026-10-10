using BH.SDK.Models.Enums.Controls.Modes;
using Unity.Mathematics;

namespace BH.Services.Shared.Controls
{
    // One frame of one device's input, normalized to the camera rect. Mode decides which payload field means
    // anything; the other two stay ZERO, so "is there a cursor" has one answer.

    /// <summary>
    /// What one <see cref="IControlDriver"/> produced this frame.
    /// </summary>
    public readonly struct ControlSample
    {
        /// <summary>Which payload field below is meaningful.</summary>
        public readonly ControlMode Mode;

        /// <summary>Absolute mode: normalized position inside the camera rect, [-1, 1] per axis.</summary>
        public readonly float2 Absolute;

        /// <summary>Relative mode: cursor movement this frame, in the same normalized units.</summary>
        public readonly float2 Delta;

        /// <summary>Direction mode: movement direction, [-1, 1] per axis.</summary>
        public readonly float2 Direction;

        /// <summary>A dash was requested this frame, by whatever this device binds it to.</summary>
        public readonly bool DashPressed;

        /// <summary>False means the driver produced nothing at all this frame - not "zero input", but
        /// "no input to read", which is what keeps an idle device from counting as recently used.</summary>
        public readonly bool Valid;

        /// <summary>Whether the payload field <see cref="Mode"/> names was actually measured this
        /// frame. False on an <see cref="Idle"/> sample, where every field is zero because there was
        /// nothing to read - NOT because the device read zero.</summary>
        public readonly bool HasPayload;

        private ControlSample(ControlMode mode, float2 absolute, float2 delta, float2 direction,
            bool dashPressed, bool valid, bool hasPayload)
        {
            Mode = mode;
            Absolute = absolute;
            Delta = delta;
            Direction = direction;
            DashPressed = dashPressed;
            Valid = valid;
            HasPayload = hasPayload;
        }

        /// <summary>The driver had nothing to report.</summary>
        public static ControlSample None => default;

        public static ControlSample FromAbsolute(float2 absolute, bool dashPressed = false)
            => new(ControlMode.Absolute, absolute, float2.zero, float2.zero, dashPressed, true, true);

        public static ControlSample FromDelta(float2 delta, bool dashPressed = false)
            => new(ControlMode.Relative, float2.zero, delta, float2.zero, dashPressed, true, true);

        public static ControlSample FromDirection(float2 direction, bool dashPressed = false)
            => new(ControlMode.Direction, float2.zero, float2.zero, direction, dashPressed, true, true);

        // An idle sample is NOT a measured zero (an Absolute zero is the camera centre): HasPayload tells
        // them apart.

        /// <summary>A driver that is alive but idle this frame, and may still be reporting a dash.</summary>
        public static ControlSample Idle(ControlMode mode, bool dashPressed = false)
            => new(mode, float2.zero, float2.zero, float2.zero, dashPressed, true, false);

        // An Absolute payload is not counted: a position is a STATE, and a resting device reports one
        // forever. Intent is its MOVEMENT, which only the caller sees against the previous frame
        // (EnsureSampled).

        // A dash is not counted either: it is read from every device, and taking the lead would stop the
        // avatar.

        /// <summary>Whether this sample carries steering intent, rather than just being valid. This is
        /// what "most recently used" is measured on - an untouched pad reports valid, zero samples
        /// every frame and must not count as used, and a dash alone does not either.</summary>
        public bool HasInput => Valid && (math.lengthsq(Delta) > math.EPSILON
                                          || math.lengthsq(Direction) > math.EPSILON);
    }
}
