using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The lock on a migration that took 780 attributes and 350 keys to finish: text authored back
    // into markup, or a key invented in code, is caught here rather than by a player seeing English
    // on a Russian screen.
    //
    // It reads FILES rather than the string table, and that is what lets it live in a runtime test
    // assembly at all - `Services.Shared` does not reference UnityEngine.Localization and must not
    // start to. The other half of the contract, "every declared key has an entry", is the Editor
    // tool's job (`Tools/Localization/Audit Keys`), since only the Editor can open the collection.
    //
    // Both tests carry a list of what is deliberately NOT localized. That list is the feature: every
    // line on it is a decision recorded in docs/issues/LOCALIZATION_HISTORY.md, and a new line
    // without one is how this test stops meaning anything.

    [TestFixture]
    public class LocalizationCoverageTests
    {
        private const string UxmlRoot = "Assets/UI Toolkit";

        // Reference.uxml is a UI Builder scratch file that ships to nobody - the only markup here
        // that is not part of the game.
        private static readonly string[] SkippedFiles = { "/Reference.uxml" };

        private static readonly Regex Attribute = new(
            @"\s(?<name>text|label|title|tooltip)\s*=\s*""(?<value>[^""]*)""",
            RegexOptions.Compiled);

        private static readonly Regex Element = new(
            @"<(?<tag>[\w.:]+)(?<attrs>[^>]*?)(?<selfClose>/?)>",
            RegexOptions.Compiled);

        // Text that is a glyph rather than a word - "+", "1", ">>" - has nothing to translate.
        private static bool IsTranslatable(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;

            foreach (var symbol in value)
                if (char.IsLetter(symbol))
                    return true;
            return false;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryUxmlTextAttribute_IsBoundToTheTable()
        {
            var unbound = new List<string>();

            foreach (var file in Directory.GetFiles(UxmlRoot, "*.uxml", SearchOption.AllDirectories))
            {
                var shown = file.Replace(Path.DirectorySeparatorChar, '/');
                if (IsSkipped(shown)) continue;

                var text = File.ReadAllText(file);
                foreach (Match element in Element.Matches(text))
                {
                    var attrs = element.Groups["attrs"].Value;
                    foreach (Match attribute in Attribute.Matches(attrs))
                    {
                        var name = attribute.Groups["name"].Value;
                        if (!IsTranslatable(attribute.Groups["value"].Value)) continue;
                        if (IsBound(text, element, name)) continue;

                        unbound.Add($"{shown}: <{element.Groups["tag"].Value} {name}=\"" +
                                    $"{attribute.Groups["value"].Value}\">");
                    }
                }
            }

            CollectionAssert.IsEmpty(unbound,
                "Authored text with no localization binding. Run Tools/Localization/Harvest UXML.");
        }

        // The grammar is checked at the one place that owns it, but only for keys that reach it at
        // runtime. This is the compile-time-ish sweep: every key LITERAL in this project's own
        // source, whatever reads it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryKeyLiteralInCode_MatchesTheGrammar()
        {
            var scopes = new[]
            {
                "root_", "menu_", "game_", "settings_", "editor_", "level_", "hint_", "gen_", "mod_",
                "op_", "cmd_", "rule_", "graph_", "publish_", "enum_", "field_",
            };

            var literal = new Regex(@"""(?<key>[a-z][a-z0-9\-]*(?:_[a-z0-9\-]+){1,6})""", RegexOptions.Compiled);
            var broken = new List<string>();

            foreach (var file in Directory.GetFiles("Assets/Code", "*.cs", SearchOption.AllDirectories))
            {
                var shown = file.Replace(Path.DirectorySeparatorChar, '/');

                // A test's own fixture keys are not content, and neither are the examples quoted in
                // the localization tooling's own comments.
                if (shown.Contains("/Tests/") || shown.Contains("/Services/Editor/Localization/")) continue;
                if (shown.Contains("/Interop/")) continue;

                foreach (var line in File.ReadAllLines(file))
                {
                    var comment = line.IndexOf("//", System.StringComparison.Ordinal);
                    var code = comment < 0 ? line : line[..comment];

                    foreach (Match match in literal.Matches(code))
                    {
                        var key = match.Groups["key"].Value;
                        if (!HasScope(key, scopes)) continue;
                        if (LocalizationKeyFormat.IsValid(key, out var reason)) continue;

                        broken.Add($"{Path.GetFileName(shown)}: '{key}' - {reason}");
                    }
                }
            }

            CollectionAssert.IsEmpty(broken, "Localization keys that break the project's key grammar.");
        }

        private static bool HasScope(string key, IReadOnlyList<string> scopes)
        {
            foreach (var scope in scopes)
                if (key.StartsWith(scope, System.StringComparison.Ordinal))
                    return true;
            return false;
        }

        private static bool IsSkipped(string path)
        {
            foreach (var skipped in SkippedFiles)
                if (path.Contains(skipped))
                    return true;
            return false;
        }

        // A Bindings block is a DIRECT child of the element it binds and is not necessarily the
        // first one - SettingsScreen's tabs carry theirs after a ScrollView holding thirty elements.
        // The children are therefore walked with a depth counter, exactly as the harvester does.
        private static bool IsBound(string text, Match element, string attribute)
        {
            if (element.Groups["selfClose"].Value == "/") return false;

            var depth = 0;
            var i = element.Index + element.Length;

            while (i < text.Length)
            {
                var tag = text.IndexOf('<', i);
                if (tag < 0) return false;

                var end = text.IndexOf('>', tag);
                if (end < 0) return false;

                var inner = text[(tag + 1)..end];
                if (inner.StartsWith("!", System.StringComparison.Ordinal)) { i = end + 1; continue; }

                if (inner.StartsWith("/", System.StringComparison.Ordinal))
                {
                    if (depth == 0) return false;
                    depth--;
                    i = end + 1;
                    continue;
                }

                var selfClosing = inner.EndsWith("/", System.StringComparison.Ordinal);
                if (depth == 0 && inner.StartsWith("Bindings", System.StringComparison.Ordinal) && !selfClosing)
                {
                    var close = text.IndexOf("</Bindings>", end, System.StringComparison.Ordinal);
                    if (close < 0) return false;
                    return text[end..close].Contains($"property=\"{attribute}\"", System.StringComparison.Ordinal);
                }

                if (!selfClosing) depth++;
                i = end + 1;
            }

            return false;
        }
    }
}
