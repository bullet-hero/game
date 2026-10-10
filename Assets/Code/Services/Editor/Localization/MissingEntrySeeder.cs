using System;
using System.Collections.Generic;
using System.Text;
using BH.Shared.Utils;
using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor.Localization
{
    // Creates the entries the audit reports missing, the English value DERIVED from the key (honest for
    // operation, command, generator and rule keys). Hints are never seeded (a body equal to its title
    // is worse than a missing `?`). Idempotent: SetValueIfEmpty keeps what exists.

    /// <summary> Creates a table entry for every code-declared key that has none. </summary>
    public static class MissingEntrySeeder
    {
        // Segments that carry no information a LABEL needs: they say which subsystem owns the key,
        // which the surface showing it already knows. "op_level_object_name" is shown in a list of
        // level-editing operations, so "Object Name" is the whole message.
        private static readonly string[] DroppedLeadingSegments =
        {
            "op_level_", "op_game_", "op_key_", "op_keyframe_", "op_",
            "cmd_editor_", "cmd_",
            "gen_level_", "gen_geometry_", "gen_", "mod_",
            "rule_", "graph_", "publish_",
        };

        // A key whose text is a sentence cannot be derived ("History Undo"), so it is read from an optional
        // TSV beside the reports: content, not constants. Consumed once; the public YAML owns it afterwards.
        private const string OverridesName = "seed-overrides.tsv";

        [MenuItem("Tools/Localization/Create Missing Entries")]
        public static void Seed()
        {
            var collection = LocalizationTable.Find();
            if (collection == null) return;

            var present = LocalizationTable.Keys(collection);
            var declared = LocalizationKeyAudit.CollectDeclaredKeys();
            var written = ReadOverrides();

            var seeded = new List<string>();
            var hints = new List<string>();
            var rejected = new List<string>();

            foreach (var pair in declared)
            {
                // An authored text is applied even to an entry that already exists, because what it
                // replaces is this tool's own derived guess from an earlier run. Everything else
                // stops here: a translation is never overwritten.
                if (present.Contains(pair.Key))
                {
                    if (!written.TryGetValue(pair.Key, out var text)) continue;

                    LocalizationTable.SetValue(collection, LocalizationTable.GetOrAddEntry(collection, pair.Key),
                        "en", text);
                    seeded.Add($"{pair.Key} = \"{text}\" (rewritten from the authored file)");
                    continue;
                }

                if (!LocalizationKeyFormat.IsValid(pair.Key, out var reason))
                {
                    rejected.Add($"{pair.Key} - {reason} ({pair.Value})");
                    continue;
                }

                // A hint is never DERIVED (a body equal to its title is worse than a missing one); it is
                // seeded only when someone has written it.
                if (pair.Key.StartsWith("hint_", StringComparison.Ordinal) && !written.ContainsKey(pair.Key))
                {
                    hints.Add($"{pair.Key} ({pair.Value})");
                    continue;
                }

                var value = written.TryGetValue(pair.Key, out var authored) ? authored : Humanize(pair.Key);
                var id = LocalizationTable.GetOrAddEntry(collection, pair.Key);
                LocalizationTable.SetValueIfEmpty(collection, id, "en", value);
                seeded.Add($"{pair.Key} = \"{value}\"");
            }

            // Keys no source writes as a literal (an enum value's key is built at runtime, EnumKeys): the
            // authored file is the statement that they exist, so anything it names is created.
            foreach (var pair in written)
            {
                if (declared.ContainsKey(pair.Key)) continue;
                if (!LocalizationKeyFormat.IsValid(pair.Key, out var reason))
                {
                    rejected.Add($"{pair.Key} - {reason} (authored file)");
                    continue;
                }

                var authoredId = LocalizationTable.GetOrAddEntry(collection, pair.Key);
                LocalizationTable.SetValue(collection, authoredId, "en", pair.Value);
                if (!present.Contains(pair.Key)) seeded.Add($"{pair.Key} = \"{pair.Value}\" (authored only)");
            }

            if (seeded.Count > 0) LocalizationTable.Save(collection);

            seeded.Sort(StringComparer.Ordinal);
            hints.Sort(StringComparer.Ordinal);
            rejected.Sort(StringComparer.Ordinal);

            var body = new StringBuilder();
            LocalizationReport.Section(body, "SEEDED (English derived from the key - review before translating)",
                seeded);
            LocalizationReport.Section(body, "HINTS NOT SEEDED (a hint has to be written, not derived)", hints);
            LocalizationReport.Section(body, "REJECTED (key breaks the grammar - fix the key, not the table)",
                rejected);

            LocalizationReport.Write("seed-entries.txt",
                $"{seeded.Count} entries created, {hints.Count} hints left for a human, " +
                $"{rejected.Count} rejected.", body, rejected.Count > 0);
        }

        /// <summary> The authored texts, if the file is there. Empty otherwise - every key then
        /// takes its derived name, which is the ordinary case. </summary>
        private static Dictionary<string, string> ReadOverrides()
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            var path = $"{LocalizationReport.Directory}/{OverridesName}";
            if (!System.IO.File.Exists(path)) return found;

            foreach (var line in System.IO.File.ReadAllLines(path))
            {
                if (line.Length == 0 || line[0] == '#') continue;

                var tab = line.IndexOf('\t');
                if (tab <= 0) continue;

                var key = line[..tab].Trim();
                var value = line[(tab + 1)..].Replace("\\n", "\n");
                if (key.Length > 0 && value.Length > 0) found[key] = value;
            }

            return found;
        }

        /// <summary> "op_level_object_name" -> "Object Name", "cmd_editor_toggle-play" -> "Toggle
        /// Play". The scope segments go first, then each remaining word is title-cased. </summary>
        public static string Humanize(string key)
        {
            var name = Strip(key);
            var builder = new StringBuilder(name.Length);
            var capitalize = true;

            foreach (var symbol in name)
            {
                if (symbol is '_' or '-')
                {
                    builder.Append(' ');
                    capitalize = true;
                    continue;
                }

                builder.Append(capitalize ? char.ToUpperInvariant(symbol) : symbol);
                capitalize = false;
            }

            return builder.ToString();
        }

        private static string Strip(string key)
        {
            foreach (var prefix in DroppedLeadingSegments)
            {
                if (!key.StartsWith(prefix, StringComparison.Ordinal)) continue;

                // Never strip a key down to nothing: "op_group" would leave an empty label, so a
                // prefix that eats the whole key is not applied.
                var stripped = key[prefix.Length..];
                if (stripped.Length > 0) return stripped;
            }

            return key;
        }
    }
}