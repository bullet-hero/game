using System;
using BH.Shared.Localization;

namespace BH.Services.Shared.UI
{
    // The ordinal IS the authored tab position, a contract with SettingsScreen.uxml's <ui:Tab>s and
    // SettingsView's TabActionNames; reordering one silently opens the wrong page. Pinned by
    // SettingsTabLayoutTests.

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

    // Every name is DERIVED from the member (kebab-case, "GameEditor" -> "game-editor"), never listed twice.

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
