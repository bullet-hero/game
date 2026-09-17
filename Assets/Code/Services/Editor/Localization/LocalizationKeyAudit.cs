using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BH.Shared.Utils;
using UnityEditor;

namespace BH.Services.Editor.Localization
{
    // The half of the contract nothing could check before: a key DECLARED IN CODE has no compiler to
    // tell it the table is missing an entry, and the failure surfaces only when a player opens the
    // one screen that resolves it. The SDK is written key-first - a generator names itself
    // "gen_bullet_wave", a rule "rule_in_range", an operation "op_level_object_name" - and at the
    // time this was written not ONE of those ~215 keys existed as an entry.
    //
    // It scans SOURCE TEXT rather than reflecting over loaded types, and that is deliberate: half
    // the keys are string constants that no interface exposes (EditorCommandIds, GeneratorHints'
    // section keys, GraphRuleKeys' switch arms), reflection would need every assembly loaded and
    // every abstract member instantiated, and a regex over text costs milliseconds and cannot crash
    // the Editor. The cost is the usual one for scanning text: a key BUILT at runtime out of pieces
    // is invisible here. Two such shapes exist and are handled by rule rather than by scan - a
    // generator's hint key ("hint_" + NameKey) and a window hint's header/body pair.
    //
    // The reverse direction - an entry no code and no markup references - is reported as ORPHANS and
    // nothing is deleted. A key can legitimately be used from a place this does not scan, and a pull
    // from the sheet already deletes entries the sheet does not carry.

    /// <summary> Compares every localization key declared in code against the string table. </summary>
    public static class LocalizationKeyAudit
    {
        private static readonly string[] SourceRoots =
        {
            "Assets/Code",
            "Assets/Plugins/BulletHeroSDK",
        };

        private const string UxmlRoot = "Assets/UI Toolkit";

        private const string GuideKeyPrefix = "guide_";
        private const string GuideSectionPrefix = "guide_section_";

        // The scopes a key literal can start with. Anything else in quotes is ordinary text, so the
        // prefix list is what keeps a scan of 1200 source files from reporting every string in them.
        private static readonly string[] Scopes =
        {
            "root_", "menu_", "game_", "settings_", "editor_", "editor-settings_", "level_",
            "hint_", "guide_", "gen_", "mod_", "op_", "cmd_", "rule_", "graph_", "publish_", "enum_",

            // Field captions built in C# rather than authored in markup - "Active", "Intensity",
            // "Type". They are a scope of their own because the same word captions a field on
            // twenty screens, and twenty entries saying "Active" is twenty chances to translate it
            // twenty ways.
            "field_",
        };

        private static readonly Regex KeyLiteral = new(
            @"""(?<key>[a-z][a-z0-9\-]*(?:_[a-z0-9\-]+){1,6})""",
            RegexOptions.Compiled);

        private static readonly Regex HintButton = new(
            @"<[\w.]*\.(?<kind>HintTooltipButton|HintWindowButton)\b[^>]*\bkey\s*=\s*""(?<key>[^""]*)""",
            RegexOptions.Compiled);

        private static readonly Regex UxmlBoundEntryId = new(
            @"entry\s*=\s*""Id\((?<id>\d+)\)""",
            RegexOptions.Compiled);

        [MenuItem("Tools/Localization/Audit Keys")]
        public static void Audit()
        {
            var collection = LocalizationTable.Find();
            if (collection == null) return;

            var present = LocalizationTable.Keys(collection);
            var declared = CollectDeclaredKeys();

            var missing = new List<string>();
            var malformed = new List<string>();

            foreach (var pair in declared)
            {
                // A malformed key is reported ONCE, as malformed. Listing it as missing too would be
                // true and useless: an entry must never be created for it - the key itself is what
                // has to change, and creating one would make the defect permanent.
                if (!LocalizationKeyFormat.IsValid(pair.Key, out var reason))
                {
                    malformed.Add($"{pair.Key} - {reason} ({pair.Value})");
                    continue;
                }

                if (!present.Contains(pair.Key)) missing.Add($"{pair.Key} ({pair.Value})");
            }

            missing.Sort(StringComparer.Ordinal);
            malformed.Sort(StringComparer.Ordinal);

            var body = new StringBuilder();
            LocalizationReport.Section(body, "MISSING ENTRIES (declared in code, absent from the table)", missing);
            LocalizationReport.Section(body, "MALFORMED KEYS (declared in code, break the key grammar)", malformed);

            var summary = $"{declared.Count} keys declared in code, {present.Count} entries in the " +
                          $"table, {missing.Count} missing, {malformed.Count} malformed.";
            LocalizationReport.Write("audit-keys.txt", summary, body, missing.Count + malformed.Count > 0);
        }

        // Orphans are a separate menu item rather than part of the audit above, because the two
        // answer questions with different confidence: a missing entry is always a defect, while an
        // unreferenced entry may simply be used from somewhere this cannot see.
        [MenuItem("Tools/Localization/Audit Orphan Entries")]
        public static void AuditOrphans()
        {
            var collection = LocalizationTable.Find();
            if (collection == null) return;

            var declared = CollectDeclaredKeys();
            var boundIds = CollectBoundEntryIds();

            var orphans = new List<string>();
            foreach (var entry in collection.SharedData.Entries)
            {
                if (string.IsNullOrEmpty(entry.Key))
                {
                    orphans.Add($"<EMPTY KEY> id {entry.Id}");
                    continue;
                }

                if (declared.ContainsKey(entry.Key)) continue;
                if (boundIds.Contains(entry.Id)) continue;

                orphans.Add(entry.Key);
            }

            orphans.Sort(StringComparer.Ordinal);

            var body = new StringBuilder();
            LocalizationReport.Section(body, "ORPHANS (nothing is deleted - check before removing any)", orphans);

            LocalizationReport.Write("audit-orphans.txt",
                $"{orphans.Count} entries referenced by neither code nor a UXML binding.", body);
        }

        /// <summary> Every key literal in the project's own source, mapped to where it was found.
        /// Public because the seeder creates entries for exactly this set. </summary>
        public static Dictionary<string, string> CollectDeclaredKeys()
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var root in SourceRoots)
            {
                if (!Directory.Exists(root)) continue;

                foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    // A test's own fixture keys ("gen_test_form") are not content and would report as
                    // missing forever, and so would every key quoted as an EXAMPLE in this folder's
                    // own sources - which is how the first run reported four keys that exist nowhere
                    // but in a comment.
                    if (IsSkipped(file)) continue;

                    var shown = Shorten(file);
                    foreach (var line in File.ReadAllLines(file))
                    {
                        var code = StripComment(line);
                        if (code.Length == 0) continue;

                        foreach (Match match in KeyLiteral.Matches(code))
                        {
                            var key = match.Groups["key"].Value;
                            if (!HasKnownScope(key)) continue;
                            found.TryAdd(key, shown);
                        }
                    }
                }
            }

            // A generator's hint key and a window hint's two halves are DERIVED at runtime, so no
            // literal for them exists to scan - the rule that builds them has to be restated here or
            // the audit reports every hint that exists as fine while the table is missing it.
            //
            // A generator's `?` is a WINDOW button, so what has to exist is the PAIR - the base key
            // itself is never read. Deriving the base key alone instead had this tool ask for 22
            // entries nothing resolves, while the pair it should have asked about was already there.
            var derived = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in found)
            {
                if (!pair.Key.StartsWith("gen_", StringComparison.Ordinal) &&
                    !pair.Key.StartsWith("mod_", StringComparison.Ordinal)) continue;

                var hintKey = "hint_" + pair.Key;

                // A form SECTION's `?` is a tooltip and a GENERATOR's is a window, so the two need
                // different entries out of the same rule: one key, or the header/body pair.
                if (pair.Key.StartsWith("gen_section_", StringComparison.Ordinal))
                {
                    derived.TryAdd(hintKey, $"derived from {pair.Key}");
                    continue;
                }

                derived.TryAdd(LocalizationKeyFormat.Header(hintKey), $"derived from {pair.Key}");
                derived.TryAdd(LocalizationKeyFormat.Body(hintKey), $"derived from {pair.Key}");
            }

            foreach (var pair in CollectWindowHintKeys())
                derived.TryAdd(pair.Key, pair.Value);

            // A GUIDE ARTICLE is three entries and its key is spelled once, in GuideCatalog: the
            // header, the one-line summary the list prints under it, and the body the window shows.
            // The bare key itself resolves to nothing and must not be asked for - the same shape a
            // window hint has, plus the summary a hint has no use for.
            //
            // `guide_section_<name>` is the exception and the only bare entry in the scope: a
            // section heading is one string with no window behind it.
            var articles = new List<string>();
            foreach (var pair in found)
            {
                if (!pair.Key.StartsWith(GuideKeyPrefix, StringComparison.Ordinal)) continue;
                if (pair.Key.StartsWith(GuideSectionPrefix, StringComparison.Ordinal)) continue;
                articles.Add(pair.Key);
            }

            foreach (var key in articles)
            {
                var shown = found[key];
                found.Remove(key);
                derived.TryAdd(LocalizationKeyFormat.Header(key), shown);
                derived.TryAdd(LocalizationKeyFormat.Summary(key), shown);
                derived.TryAdd(LocalizationKeyFormat.Body(key), shown);
            }

            foreach (var pair in derived) found.TryAdd(pair.Key, pair.Value);
            return found;
        }

        // A window hint is TWO entries and a tooltip hint is one, and which kind a key is lives in
        // the markup (the button's element type), not in the key. HintKeyValidator already reads the
        // same attribute for a different question.
        private static Dictionary<string, string> CollectWindowHintKeys()
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!Directory.Exists(UxmlRoot)) return found;

            foreach (var file in Directory.GetFiles(UxmlRoot, "*.uxml", SearchOption.AllDirectories))
            {
                var shown = Shorten(file);
                foreach (Match match in HintButton.Matches(File.ReadAllText(file)))
                {
                    var key = match.Groups["key"].Value;
                    if (string.IsNullOrEmpty(key)) continue;

                    if (match.Groups["kind"].Value == "HintWindowButton")
                    {
                        found.TryAdd(LocalizationKeyFormat.Header(key), shown);
                        found.TryAdd(LocalizationKeyFormat.Body(key), shown);
                    }
                    else
                    {
                        found.TryAdd(key, shown);
                    }
                }
            }

            return found;
        }

        /// <summary> Every entry id a UXML binding names, so an entry reachable only from markup is
        /// not reported as an orphan. </summary>
        private static HashSet<long> CollectBoundEntryIds()
        {
            var ids = new HashSet<long>();
            if (!Directory.Exists(UxmlRoot)) return ids;

            foreach (var file in Directory.GetFiles(UxmlRoot, "*.uxml", SearchOption.AllDirectories))
            foreach (Match match in UxmlBoundEntryId.Matches(File.ReadAllText(file)))
                if (long.TryParse(match.Groups["id"].Value, out var id))
                    ids.Add(id);

            return ids;
        }

        // A test fixture's keys and this folder's own example keys are not content. Both are decided
        // by path rather than by content, since a key quoted in a comment is indistinguishable from
        // one that is used.
        private static bool IsSkipped(string file)
        {
            var path = file.Replace(Path.DirectorySeparatorChar, '/');
            return path.Contains("/Tests/")
                   || path.Contains("/Services/Editor/Localization/")
                   // Another format's own identifiers. Afterbeat names things "level_missing" and
                   // "game_version", which are shaped exactly like our keys and are not ours to
                   // translate - they are wire names in someone else's file format.
                   //
                   // The SDK's Interop ROOT, never any folder called Interop: this used to match the
                   // segment anywhere in the path, which also swallowed `Generators/Interop/` - so
                   // `gen_level_afterbeat`, an ordinary generator name of ours, was invisible to this
                   // audit and shipped with no entry at all while every sibling generator had one.
                   || path.Contains("/BulletHeroSDK/Interop/")
                   // OUR OWN wire names, from a format generation that has passed. A historical
                   // snapshot must quote its json keys as literals rather than read Names.cs - that
                   // is the Versions README's own rule, since Names tracks CURRENT naming and a
                   // snapshot that followed a rename would stop matching the files it exists to
                   // read. Some of those keys are shaped exactly like a localization key and start
                   // with a real scope word (`level_serialize_mode`), so without this every
                   // generation added here would report keys nobody can translate.
                   || path.Contains("/BulletHeroSDK/Versions/")
                   // A TILDE FOLDER IS NOT SOURCE, and System.IO does not know that. Unity hides
                   // `obj~`/`Tests~` from its importer, so 441 files here are never compiled - among
                   // them the generated models under `obj~/generated/`, whose JSON WIRE NAMES
                   // (`menu_seconds`, `level_id`, `game_editor`) are shaped exactly like a key of
                   // ours. Names.cs COMPOSES every one of them (`Game + _ + Editor`) and so has no
                   // literal to find; the generator is what materialises one. They were the whole of
                   // this report's "8 malformed keys", none of them is in the table, and renaming
                   // them would be an on-disk format change - so the scanner is what was wrong.
                   || path.Contains("~/");
        }

        // Line comments only, and that is enough: a key literal appears in a comment as prose ("the
        // key gen_bullet_wave"), never inside a block comment's code sample here. A `//` inside a
        // string would truncate that line early, which can lose a key but never invent one - the
        // safe direction for a report whose whole point is what is absent.
        private static string StripComment(string line)
        {
            var comment = line.IndexOf("//", StringComparison.Ordinal);
            return comment < 0 ? line : line[..comment];
        }

        private static bool HasKnownScope(string key)
        {
            foreach (var scope in Scopes)
                if (key.StartsWith(scope, StringComparison.Ordinal))
                    return true;
            return false;
        }

        private static string Shorten(string path)
        {
            var shown = path.Replace(Path.DirectorySeparatorChar, '/');
            var slash = shown.LastIndexOf('/');
            return slash >= 0 ? shown[(slash + 1)..] : shown;
        }
    }
}