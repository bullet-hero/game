using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BH.Shared.Utils;
using UnityEditor;

namespace BH.Services.Editor.Localization
{
    // Compares every key DECLARED IN CODE against the table (no compiler checks that an entry exists).
    // It scans SOURCE TEXT: half the keys are string constants no interface exposes. Keys built at runtime
    // are handled by rule (hint pairs). Orphans are reported, never deleted. LOCALIZATION_HISTORY.md s16

    /// <summary> Compares every localization key declared in code against the string table. </summary>
    public static class LocalizationKeyAudit
    {
        private static readonly string[] SourceRoots =
        {
            "Assets/Code",
            "Assets/Plugins/BH.SDK",
        };

        private const string UxmlRoot = "Assets/UI Toolkit";

        // The scopes a key literal can start with. Anything else in quotes is ordinary text, so the
        // prefix list is what keeps a scan of 1200 source files from reporting every string in them.
        private static readonly string[] Scopes =
        {
            "root_", "menu_", "game_", "settings_", "editor_", "editor-settings_", "level_",
            "hint_", "gen_", "mod_", "op_", "cmd_", "rule_", "graph_", "publish_", "enum_",

            // Field captions built in C#: a scope of their own, so one word is not translated twenty ways.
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
                    // Test fixture keys and keys quoted as EXAMPLES in this folder's sources are not content.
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

            // A generator's hint key and a window hint's pair are DERIVED at runtime, so the rule is restated
            // here. A generator's `?` is a WINDOW button: the PAIR must exist, the base key is never read.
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
                   // Interop identifiers (a conversion report's slugs, another format's wire names) are not
                   // ours to translate. The SDK's Interop ROOT only, never any folder called Interop.
                   || path.Contains("/BH.SDK/Interop/")
                   // Our own wire names from a passed format generation: a snapshot quotes its json keys as
                   // literals (the Versions README), and some look like a real key (`level_serialize_mode`).
                   || path.Contains("/BH.SDK/Versions/")
                   // Achievement ids are Steam API names (`editor_hours_10`), never keys; their keys derive.
                   || path.EndsWith("/Achievements/AchievementCatalog.cs", StringComparison.Ordinal)
                   // A tilde folder is not source and System.IO does not know it: Unity never compiles `obj~`
                   // or `Tests~`, whose generated models hold JSON wire names shaped like our keys.
                   || path.Contains("~/");
        }

        // Line comments only: a `//` inside a string truncates the line early, which can lose a key but
        // never invent one, the safe direction for a report about what is absent.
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