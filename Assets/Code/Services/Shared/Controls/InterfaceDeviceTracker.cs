using BH.SDK.Models.Enums.Controls;

namespace BH.Services.Shared.Controls
{
    // WHICH DEVICE THE INTERFACE IS BEING DRIVEN BY, which is a different question from the one
    // `ControlDeviceResolver` answers and must not be folded into it. That one decides who steers the
    // AVATAR, and it is gated by the player's own checkboxes, by the platform and by what is plugged
    // in - correctly, because a player who turned a pad off should not be steered by one. This one is
    // about the person holding the thing: a pad switched off for gameplay still moves the menu, and
    // in the menu the avatar is driven by a bot anyway.
    //
    // THE FIRST ANSWER IS NEVER ANNOUNCED. Arriving with a keyboard and a mouse is the overwhelming
    // case and the least informative thing the game could say about itself, so the toast exists to
    // report a CHANGE and there has not been one yet. In practice the first answer is almost always
    // the mouse anyway - a pointer reports a delta within the first frames of a session - so picking
    // a pad up afterwards is a change and is announced.
    //
    // Pure on purpose: no `Gamepad`, no `Time`, no panel. The service above it turns devices into
    // `ControlDevice` values every frame and this decides what follows from them, which is the half
    // worth pinning in a test.

    /// <summary>
    /// The last device the player used to drive the interface, and whether the latest answer is a
    /// change worth showing.
    /// </summary>
    public class InterfaceDeviceTracker
    {
        private ControlDevice? _current;

        /// <summary> The device in use, or null while the player has not touched anything yet. </summary>
        public ControlDevice? Current => _current;

        /// <summary> Whether anything has been reported at all. </summary>
        public bool HasAnswer => _current.HasValue;

        /// <summary>
        /// Records that <paramref name="device"/> produced real input.
        /// </summary>
        /// <returns>True when this is a change the player should be told about - never for the first
        /// answer of a session, and never for a repeat of the current one.</returns>
        public bool Report(ControlDevice device)
        {
            var first = !_current.HasValue;
            var changed = first || _current.Value != device;

            _current = device;

            return changed && !first;
        }

        /// <summary> Back to knowing nothing, so the next answer is a first one again. </summary>
        public void Reset() => _current = null;
    }
}
