using System;
using System.Globalization;

namespace BH.Shared.Localization
{
    // HOW A LANGUAGE IS NAMED IN A PICKER, and there are two pickers (Settings > General and the
    // quick setup) that used to disagree: one listed bare codes, the other native names with no code.
    //
    // A LANGUAGE IS NAMED IN ITSELF, NOT IN THE UI'S LANGUAGE - "Русский (ru)" reads the same whether
    // the game is in English or Chinese, because the row a player hunts for when the game is in a
    // language they cannot read has to be readable to them. The code follows it so the two agree.
    //
    // "System" is the one row that IS localized, and its code is the locale drawn right now: a player
    // on "System" sees "System (en)" and learns what the device resolved to.

    /// <summary> Captions for a language picker: "Русский (ru)", "System (en)". </summary>
    public static class LanguageLabels
    {
        /// <summary> "NativeName (code)", or the bare code when the runtime knows no such culture. </summary>
        public static string Of(string code)
        {
            if (string.IsNullOrEmpty(code)) return string.Empty;

            var native = NativeName(code);
            return string.Equals(native, code, StringComparison.OrdinalIgnoreCase) ? code : $"{native} ({code})";
        }

        /// <summary> "System (code)" from an already localized "System", or the bare word when no
        /// locale is selected yet. </summary>
        public static string System(string localizedSystem, string currentCode)
            => string.IsNullOrEmpty(currentCode) ? localizedSystem : $"{localizedSystem} ({currentCode})";

        /// <summary> The language's own name for itself, capitalized; the code when unknown. </summary>
        public static string NativeName(string code)
        {
            try
            {
                var name = CultureInfo.GetCultureInfo(code).NativeName;
                if (string.IsNullOrEmpty(name)) return code;

                // A culture name carries its region in parentheses ("中文(简体)"), and the code
                // appended after it would make two sets of them.
                var paren = name.IndexOfAny(new[] { '(', '（' });
                if (paren > 0) name = name[..paren].TrimEnd();

                return char.ToUpper(name[0], CultureInfo.GetCultureInfo(code)) + name[1..];
            }
            catch (CultureNotFoundException)
            {
                return code;
            }
        }
    }
}
