using BH.SDK.Models.Enums.Controls;

namespace BH.Services.Shared.Controls
{
    // Which device drives the INTERFACE, not the avatar: not folded into ControlDeviceResolver (a pad
    // switched off for gameplay still moves a menu). The first answer is never announced. Pure.
    // CONTROLS_HISTORY.md s.15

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
