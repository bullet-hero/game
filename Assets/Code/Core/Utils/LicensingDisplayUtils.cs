using System.Text;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared.Localization;

namespace BH.Core.Utils
{
    // Turning licensing and rating data into the short strings both screens show. It lives in Core
    // rather than in either UI assembly because both need it and neither depends on the other: the
    // in-game editor shows a license beside a resource it is about to use, and the level preview
    // shows the same sentence to a player deciding whether to play.
    //
    // A LICENSE'S NAME IS NEVER TRANSLATED and the sentences around it always are. "CC BY-NC 4.0"
    // is the identifier the license itself is filed under - a Russian rendering of it would name a
    // license nobody can look up - while "No license specified" is this project talking to a player.
    // So the enum-derived names stay derived, and the three phrases take a key.
    //
    // The text contract is an OPTIONAL argument rather than a dependency: this is a static helper in
    // Core, called from three assemblies, and two of its callers (the search providers) legitimately
    // have no locale in hand. Passing nothing yields the English, which is also what the tests pin.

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

        // The enum member names are already each license's real name with its punctuation flattened
        // into underscores (CC_BY_NC_4_0), so undoing that flattening IS the conversion - no table to
        // keep in sync with the enum, and a license added tomorrow reads correctly with no change
        // here. Three separator cases, which together reproduce every name the enum currently holds:
        // between digits it was a version dot (4_0 -> 4.0), between two uppercase tokens after the
        // family prefix it was a hyphen (CC_BY_NC -> CC BY-NC), and everything else was a space.
        //
        // Both the dot and the hyphen additionally require an EARLIER separator, i.e. neither can be
        // the one that ends the family name. CC0_1_0 is why: its family already ends in a digit, so
        // a digit-digit test alone reads the first underscore as a version dot and prints "CC0.1.0".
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
