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
    // It reads FILES ONLY, and still should: what it checks is what a person AUTHORED, so the table
    // has nothing to say about it and asking would only make the test slower and able to fail for a
    // second reason. The other half of the contract - "every declared key has an entry", and the
    // hint keys - is `LocalizationTableTests` beside this file, which does open the collection.
    //
    // `Services.Shared` itself still must not reference UnityEngine.Localization: it is this TEST
    // assembly that carries that reference, and only so the other file can use it.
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

        // `placeholder-text` binds as `placeholderText`, which is the one attribute whose UXML name
        // and property name differ - and the one that must never be bound as `text`, since a
        // binding on `text` writes a TextField's VALUE over whatever the level put there.
        private static readonly (string Attribute, string Property)[] Attributes =
        {
            ("text", "text"), ("label", "label"), ("title", "title"), ("tooltip", "tooltip"),
            ("placeholder-text", "placeholderText"),
        };

        // An element whose text the VIEW fills at runtime keeps design-time dummy text ("Label",
        // "id=12", "Track_10") and says so with this class, because binding it would repaint the
        // dummy over the data - which is exactly what 76 bindings did until they were removed.
        // Never matched by USS; read as a plain class-list entry, like `safe-area-bleed`.
        private const string RuntimeTextClass = "runtime-text";

        private static readonly Regex ClassAttribute = new(
            @"\sclass\s*=\s*""(?<value>[^""]*)""",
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
                    if (HasClass(attrs, RuntimeTextClass)) continue;

                    foreach (var (name, property) in Attributes)
                    {
                        var value = ValueOf(attrs, name);
                        if (!IsTranslatable(value)) continue;
                        if (IsBound(text, element, property)) continue;

                        unbound.Add($"{shown}: <{element.Groups["tag"].Value} {name}=\"{value}\">");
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
            // KEPT IDENTICAL TO LocalizationKeyAudit.Scopes AND .IsSkipped - two copies exist
            // because this assembly cannot reference Services.Editor, and they drifted: this one
            // was missing `guide_` (37 keys nobody grammar-checked), `editor-settings_`, the SDK
            // root, and it still carried the old `/Interop/` skip that swallowed the SDK's own
            // Generators/Interop. Change one, change the other.
            var scopes = new[]
            {
                "root_", "menu_", "game_", "settings_", "editor_", "editor-settings_", "level_",
                "hint_", "guide_", "gen_", "mod_", "op_", "cmd_", "rule_", "graph_", "publish_",
                "enum_", "field_",
            };

            var roots = new[] { "Assets/Code", "Assets/Plugins/BulletHeroSDK" };

            var literal = new Regex(@"""(?<key>[a-z][a-z0-9\-]*(?:_[a-z0-9\-]+){1,6})""", RegexOptions.Compiled);
            var broken = new List<string>();

            var files = new List<string>();
            foreach (var root in roots)
                files.AddRange(Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories));

            foreach (var file in files)
            {
                var shown = file.Replace(Path.DirectorySeparatorChar, '/');

                // A test's own fixture keys are not content, and neither are the examples quoted in
                // the localization tooling's own comments. Another format's wire names are not ours
                // to translate, and a tilde folder is not source at all - Unity hides `obj~` from
                // its importer and System.IO does not, so the generated models' json names would be
                // read as malformed keys of ours.
                if (shown.Contains("/Tests/") || shown.Contains("/Services/Editor/Localization/")) continue;
                if (shown.Contains("/BulletHeroSDK/Interop/")) continue;
                if (shown.Contains("/BulletHeroSDK/Versions/")) continue;
                if (shown.Contains("~/")) continue;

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

        /// <summary> One attribute's authored value, or null. The lookahead is what keeps `text`
        /// from matching inside `placeholder-text`. </summary>
        private static string ValueOf(string attrs, string attribute)
        {
            var match = Regex.Match(attrs, $@"(?<![\w-]){attribute}\s*=\s*""(?<value>[^""]*)""");
            return match.Success ? match.Groups["value"].Value : null;
        }

        private static bool HasClass(string attrs, string className)
        {
            var match = ClassAttribute.Match(attrs);
            if (!match.Success) return false;

            foreach (var entry in match.Groups["value"].Value.Split(' '))
                if (entry == className)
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
                if (inner.StartsWith("!", System.StringComparison.Ordinal))
                {
                    i = end + 1;
                    continue;
                }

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