using BH.SDK.Models.Enums.Settings;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // THE COST OF A BOT HAS TO BE VISIBLE WHERE THE BOT IS CHOSEN, and a hint window is not enough:
    // the warm bot adds a whole stage to the level load, tens of seconds of it, and that lands whether
    // or not anyone opened the `?`. A player who picks it and then waits without having been told is
    // a player who thinks the game hung.
    //
    // IT LIVES HERE BECAUSE THERE ARE TWO PICKERS, in two assemblies that cannot see each other -
    // Services.Menu's level screen and Services.GameEditor's Play tab - and both launch the same run
    // through the same entry point, so both pay the same cost. Services.Shared is what they already
    // both reference.
    //
    // ONE KIND WARNS TODAY AND THE SWITCH IS WRITTEN AS A SWITCH ANYWAY, so the next bot with a
    // startup cost adds an arm rather than a second control. The key is derived from the kind by the
    // same rule EnumKeys uses, so nothing here has to be edited when it does.

    /// <summary> The line under a bot picker that says what choosing this bot will cost. </summary>
    public sealed class BotWarningLabel
    {
        /// <summary> Key prefix; the kind's own name completes it, exactly as the loading screen
        /// derives its stage keys. </summary>
        private const string KeyPrefix = "root_bot_";

        private readonly Label _label;
        private readonly ILocalizedText _text;

        public BotWarningLabel(Label label, ILocalizedText text)
        {
            _label = label;
            _text = text;
        }

        /// <summary> Shows what <paramref name="kind"/> costs, or nothing when it costs nothing. </summary>
        public void Apply(BotKind kind)
        {
            if (_label == null) return;

            var key = KeyOf(kind);
            if (key == null)
            {
                _label.style.display = DisplayStyle.None;
                return;
            }

            _label.style.display = DisplayStyle.Flex;
            _label.text = _text.Get(key);
        }

        private static string KeyOf(BotKind kind)
            => kind switch
            {
                BotKind.Warm => KeyPrefix + "warm-warning",
                _ => null,
            };
    }
}
