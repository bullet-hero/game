using System;
using System.Collections.Generic;
using System.Text;
using BH.Shared.Utils;
using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor.Localization
{
    // The other half of the audit: it says 342 keys have no entry, and this creates them. The English
    // value is DERIVED from the key, which is honest for exactly the kinds of key it seeds - an
    // operation name ("op_level_object_name" -> "Object Name"), a command, a generator, a rule. Those
    // keys were named as labels in the first place; the words are already there.
    //
    // Hints are the exception and are never seeded: "hint_gen_bullet_wave" derived would read "Gen
    // Bullet Wave", and a hint whose body is its own title is worse than a hint that is honestly
    // missing - HintService hides a `?` whose key resolves to nothing, and warns once. They are
    // listed in the report instead, for a human to write.
    //
    // Seeding is idempotent: an entry that exists keeps its text (LocalizationTable.SetValueIfEmpty),
    // so running this after a translation pass overwrites nothing.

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

        // A key whose text is a SENTENCE cannot be derived - "editor_history_undo" humanizes to
        // "History Undo", which is not what the console line says. Those texts are read from an
        // optional TSV beside the reports (`<key>\t<text>`) rather than written as constants here:
        // they are content, they are written once while migrating a screen, and a hundred English
        // sentences compiled into an Editor tool is a second copy of the table nobody would keep in
        // step with the first. The file is consumed and then has nothing left to say - the entries
        // exist, and the public YAML owns them from the next Export on.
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

                // A hint is never DERIVED - "hint_gen_bullet_wave" would read "Gen Bullet Wave", and
                // a hint whose body is its own title is worse than one that is honestly missing
                // (HintService hides a `?` that resolves to nothing). It is seeded only when someone
                // has actually written it.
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

            // Keys the scan cannot see because nothing writes them as a literal: an enum value's key
            // is BUILT at runtime from its type and member (EnumKeys), so `enum_curve-wrap-mode_loop`
            // appears in no source file. Anything the authored file names is created, whatever the
            // scan found - the file is the statement that these keys exist.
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