using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace BH.Services.Editor.Achievements
{
    // Steamworks numbers its tokens itself (NEW_ACHIEVEMENT_<stat>_<bit>), not in creation order alone - a
    // deleted achievement leaves a gap and another stat may come first. So the tokens are READ from Steam's
    // own export and matched by English name, never derived. Docs/ACHIEVEMENTS-STORE-SETUP.md

    /// <summary> Reads Steamworks' achievement localization file and writes one per language. Pure. </summary>
    public static class SteamAchievementTokens
    {
        private static readonly Regex Token = new(
            @"""(?<token>NEW_ACHIEVEMENT_\d+_\d+)_(?<part>NAME|DESC)""\s+""(?<value>(?:[^""\\]|\\.)*)""",
            RegexOptions.Compiled);

        /// <summary> Every token of a Steam localization file with its English name. </summary>
        public static Dictionary<string, string> ParseNames(string vdf)
        {
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match match in Token.Matches(vdf ?? string.Empty))
                if (match.Groups["part"].Value == "NAME")
                    names[match.Groups["token"].Value] = Unescape(match.Groups["value"].Value);
            return names;
        }

        /// <summary> Each achievement id's token, matched by English name. Ids Steam does not list are absent. </summary>
        public static Dictionary<string, string> Map(Dictionary<string, string> tokenNames,
            IReadOnlyDictionary<string, string> englishNameById)
        {
            var tokenByName = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (token, name) in tokenNames) tokenByName[name] = token;

            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (id, name) in englishNameById)
                if (name != null && tokenByName.TryGetValue(name, out var token))
                    result[id] = token;
            return result;
        }

        /// <summary> One language's file, in the shape Steamworks exports and imports. </summary>
        public static string Write(string language, IEnumerable<(string Token, string Name, string Description)> entries)
        {
            var vdf = new StringBuilder();
            vdf.Append("\"lang\"\n{\n\t\"Language\"\t\"").Append(language).Append("\"\n\t\"Tokens\"\n\t{\n");
            foreach (var (token, name, description) in entries)
            {
                Append(vdf, token + "_NAME", name);
                Append(vdf, token + "_DESC", description);
            }

            return vdf.Append("\t}\n}\n").ToString();
        }

        private static void Append(StringBuilder vdf, string token, string value) =>
            vdf.Append("\t\t\"").Append(token).Append("\"\t\"")
                .Append(value.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\"\n");

        private static string Unescape(string value) => value.Replace("\\\"", "\"").Replace("\\\\", "\\");
    }
}
