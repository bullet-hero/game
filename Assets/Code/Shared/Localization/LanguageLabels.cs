using System;
using System.Globalization;

namespace BH.Shared.Localization
{
    // A language is named in itself ("Русский (ru)"), whatever the UI language, so the row a player hunts
    // for stays readable. "System" is the one localized row; its code is the locale drawn right now.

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
            // Two Chinese rows differ only by script, which the parenthesis cut below would drop.
            var han = HanScript.Tag(code);
            if (han == "zh-Hant") return "繁體中文";
            if (han == "zh-Hans") return "简体中文";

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