using BH.SDK.Models.Enums.Settings;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // THE COST OF A CHOICE, SAID WHERE THE CHOICE IS MADE - the same call BotWarningLabel makes and
    // for the same reason: a hint window behind a `?` is not enough when the consequence lands
    // whether or not anyone opened it. NotSpecified is not a neutral default, it is an author
    // asserting that their level reads in both shapes, and an author who picks it without being told
    // that is an author whose content walks off the side of a phone.
    //
    // ONE VALUE WARNS TODAY AND THE SWITCH IS WRITTEN AS A SWITCH ANYWAY, so a value that later
    // acquires a caveat adds an arm rather than a second control - and the key is derived from the
    // value's own name by the same rule EnumKeys uses, so nothing here has to be edited when it does.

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
