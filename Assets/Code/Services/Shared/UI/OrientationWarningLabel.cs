using BH.SDK.Models.Enums.Settings;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // The cost of a choice, said where it is made: NotSpecified asserts the level reads in both shapes, and
    // an author told nothing has content walking off a phone's side. Written as a switch so a new caveat adds
    // an arm; the key derives from the value's name by the EnumKeys rule.

    /// <summary> The line under a level's orientation picker that says what the choice will cost. </summary>
    public sealed class OrientationWarningLabel
    {
        /// <summary> Key prefix; the value's own name completes it. </summary>
        private const string KeyPrefix = "root_orientation_";

        private readonly Label _label;
        private readonly ILocalizedText _text;

        public OrientationWarningLabel(Label label, ILocalizedText text)
        {
            _label = label;
            _text = text;
        }

        /// <summary> Shows what <paramref name="value"/> costs, or nothing when it costs nothing. </summary>
        public void Apply(LevelOrientation value)
        {
            if (_label == null) return;

            var key = KeyOf(value);
            if (key == null)
            {
                _label.style.display = DisplayStyle.None;
                return;
            }

            _label.style.display = DisplayStyle.Flex;
            _label.text = _text.Get(key);
        }

        private static string KeyOf(LevelOrientation value)
            => value switch
            {
                LevelOrientation.NotSpecified => KeyPrefix + "not-specified-warning",
                _ => null,
            };
    }
}