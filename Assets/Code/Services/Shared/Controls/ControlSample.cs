using BH.SDK.Models.Enums.Controls.Modes;
using Unity.Mathematics;

namespace BH.Services.Shared.Controls
{
    // One frame of one device's input, already normalized to the camera rect so a mouse, a stick and a
    // tilt arrive comparable. Which of the three payload fields carries meaning is decided by Mode, and
    // the other two are left at zero rather than being filled with a plausible conversion: a driver in
    // Direction mode has no cursor to report, and inventing one would make an "is there a cursor"
    // question answerable two different ways.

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

        // An idle sample is NOT a measured zero, and the two must never be conflated: an Absolute zero
        // is the centre of the camera, so treating "the hold button is up" as one teleports the cursor
        // to the middle of the screen and drags the avatar after it. HasPayload is what tells the two
        // apart - ControlService holds the cursor where it is on an idle frame instead of resolving one.

        /// <summary>A driver that is alive but idle this frame, and may still be reporting a dash.</summary>
        public static ControlSample Idle(ControlMode mode, bool dashPressed = false)
            => new(mode, float2.zero, float2.zero, float2.zero, dashPressed, true, false);

        // An Absolute payload is deliberately NOT counted here, and it is the one that looks like it
        // should be: a position is a STATE, not an act. A mouse resting anywhere but the exact centre of
        // the screen, and a pad whose stick rests a hair outside its dead zone, both report a non-zero
        // position every frame forever - which made every such device permanently "just used" and let two
        // of them trade the lead frame by frame, dragging the avatar between two cursors. Absolute intent
        // is MOVEMENT of that position, which only the caller can see, since it needs the previous frame
        // (ControlService.EnsureSampled).

        // A dash is deliberately NOT counted either. It is read from every eligible device, not only the
        // leading one (ControlService.GetInput), so a pad button pressed while the mouse steers dashes
        // the mouse's avatar - and if that press also took the lead, it would hand steering to a stick
        // resting at zero and stop the avatar dead in the middle of its own dash.

        /// <summary>Whether this sample carries steering intent, rather than just being valid. This is
        /// what "most recently used" is measured on - an untouched pad reports valid, zero samples
        /// every frame and must not count as used, and a dash alone does not either.</summary>
        public bool HasInput => Valid && (math.lengthsq(Delta) > math.EPSILON
                                          || math.lengthsq(Direction) > math.EPSILON);
    }
}
