using System.Text;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared.Localization;

namespace BH.Core.Utils
{
    // Shared by the editor (a license beside a resource) and the level preview. A license NAME is never
    // translated (it is the identifier it is filed under); the three phrases around it take a key.
    // The text contract is an OPTIONAL argument: search providers have no locale, nothing yields English.

    /// <summary> Display text for licenses, age ratings and content descriptors. </summary>
    public static class LicensingDisplayUtils
    {
        public const string UnknownLicense = "No license specified";

        public const string UnknownLicenseKey = "level_licenses_no-license";
        public const string CustomLicenseKey = "level_licenses_custom-license";
        public const string NotRatedKey = "level_licenses_not-rated";

        /// <summary> Compact license name for a list row ("CC BY-NC 4.0", a custom license's own
        /// name, or "No license specified"). </summary>
        public static string GetShortName(ILicense license, ILocalizedText text = null) => license switch
        {
            TypicalLicense typical => GetTypicalName(typical.Type),
            CustomLicense custom => string.IsNullOrWhiteSpace(custom.LicenseName)
                ? Localized(text, CustomLicenseKey, "Custom license")
                : custom.LicenseName,
            NoSpecifiedLicense { Source: not NoLicenseSourceType.Undefined } unlicensed
                => $"{Localized(text, UnknownLicenseKey, UnknownLicense)} ({unlicensed.Source})",
            _ => Localized(text, UnknownLicenseKey, UnknownLicense),
        };

        // Enum names are license names with punctuation flattened to underscores; undoing that IS the
        // conversion: 4_0 -> 4.0 between digits, CC_BY_NC -> CC BY-NC after the family, else a space.
        // Dot and hyphen need an EARLIER separator: CC0_1_0 ends its family in a digit, not "CC0.1.0".
        public static string GetTypicalName(TypicalLicenseType type)
        {
            var name = type.ToString();
            var builder = new StringBuilder(name.Length);
            var seenSeparator = false;

            for (var i = 0; i < name.Length; i++)
            {
                var symbol = name[i];
                if (symbol != '_')
                {
                    builder.Append(symbol);
                    continue;
                }

                var previous = i > 0 ? name[i - 1] : '\0';
                var next = i + 1 < name.Length ? name[i + 1] : '\0';

                if (seenSeparator && char.IsDigit(previous) && char.IsDigit(next)) builder.Append('.');
                else if (seenSeparator && char.IsUpper(previous) && char.IsUpper(next)) builder.Append('-');
                else builder.Append(' ');

                seenSeparator = true;
            }
            return builder.ToString();
        }

        /// <summary> "12+", or "Not rated" when nothing was declared. </summary>
        public static string GetAgeRatingLabel(AgeRating rating, ILocalizedText text = null)
            => rating == AgeRating.Unrated
                ? Localized(text, NotRatedKey, "Not rated")
                // A number and a plus sign, which every store in every language prints the same way.
                : $"{(byte)rating}+";

        private static string Localized(ILocalizedText text, string key, string fallback)
            => text == null ? fallback : text.GetOr(key, fallback);

        /// <summary> One-line licensing summary of a built-in resource ("Kenney UI Audio - CC0 1.0"),
        /// or empty when no record covers it - which is the normal case for the game's own work. </summary>
        public static string GetGameResourceSummary(GameResourceMetaScriptable entry)
        {
            if (entry == null) return string.Empty;

            var license = GetShortName(entry.ToLicense());
            return string.IsNullOrWhiteSpace(entry.Title) ? license : $"{entry.Title} - {license}";
        }
    }
}
