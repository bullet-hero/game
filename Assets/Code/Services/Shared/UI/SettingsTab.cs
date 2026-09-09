using System;
using BH.Shared.Localization;

namespace BH.Services.Shared.UI
{
    // THE ORDINAL IS THE AUTHORED TAB POSITION, and that is a contract with two other places rather
    // than a convenience: `SettingsScreen.uxml`'s nine `<ui:Tab>` elements and `SettingsView`'s
    // `TabActionNames`, whose own header already states that the array order IS the tab order.
    // Reordering any one of the three without the others silently opens the wrong page and lights
    // the wrong header actions. `Services.Root.Tests`' `SettingsTabLayoutTests` pins it.
    //
    // A TAB IS NOT A SCREEN, so this is not a second `LaunchScreen`: which tab is open is a
    // position inside one overlay, and nothing about the boot changes with it.

    /// <summary> One page of the settings screen, in the order the pages are authored. </summary>
    public enum SettingsTab : byte
    {
        General = 0,
        Audio = 1,
        Controls = 2,
        Keybindings = 3,
        Graphics = 4,
        Interface = 5,
        GameEditor = 6,
        Profile = 7,
        Other = 8
    }

    // EVERY NAME IS DERIVED FROM THE MEMBER, never listed a second time. A hand-written table beside
    // an enum is the shape `KeyBindingMask`'s header rejects - it can disagree with the thing it
    // names - and the kebab-case form the rest of the project already spells identifiers in
    // ("GameEditor" -> "game-editor") is exactly the register a command line reads in.

    /// <summary> The command line's name for each <see cref="SettingsTab"/>. </summary>
    public static class SettingsTabs
    {
        private static readonly SettingsTab[] Values = (SettingsTab[])Enum.GetValues(typeof(SettingsTab));
        private static readonly string[] TabNames = BuildNames();

        /// <summary> How many tabs there are - the count the screen's own markup must match. </summary>
        public static int Count => Values.Length;

        /// <summary> Every name, in tab order, for a message offering the choices. </summary>
        public static string List => string.Join(", ", TabNames);

        /// <summary> The command line's name for one tab, e.g. "game-editor". </summary>
        public static string NameOf(SettingsTab tab)
        {
            var index = (int)tab;
            return index >= 0 && index < TabNames.Length ? TabNames[index] : string.Empty;
        }

        /// <summary> Reads one name, case-insensitively. False for anything unrecognized. </summary>
        public static bool TryParse(string text, out SettingsTab tab)
        {
            tab = default;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var trimmed = text.Trim();
            for (var i = 0; i < TabNames.Length; i++)
            {
                if (!string.Equals(TabNames[i], trimmed, StringComparison.OrdinalIgnoreCase)) continue;

                tab = Values[i];
                return true;
            }

            return false;
        }

        private static string[] BuildNames()
        {
            var names = new string[Values.Length];
            for (var i = 0; i < Values.Length; i++)
                names[i] = EnumKeys.ToKebabCase(Values[i].ToString());

            return names;
        }
    }
}
