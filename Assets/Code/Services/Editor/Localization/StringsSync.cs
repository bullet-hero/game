using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace BH.Services.Editor.Localization
{
    // Two copies of the UI strings exist, and they are not equals. `DocsPublic/game/<code>.yaml`
    // is where text is EDITED - public, reviewable in a pull request, reachable by a translator who
    // never opens Unity. The table assets are what the game READS, and they alone carry the numeric
    // ids every UXML binding names, which is why the ids never leave them.
    //
    // Import therefore only ever adds and rewrites: a key the table has and no file carries is
    // listed and KEPT, because a tool may have just created it (Create Missing Entries, the UXML
    // harvest) and the next Export is what carries it out. Deleting is its own menu item with its
    // own dialog - the one path that removes anything, so a half-written file can never be mistaken
    // for an instruction to drop the keys it happens to lack.

    /// <summary> Moves UI strings between the public YAML files and the string table. </summary>
    public static class StringsSync
    {
        public const string Folder = "DocsPublic/game";
        private const string Extension = ".yaml";
        private const int ListedKeys = 20;

        /// <summary> The YAML file for one locale, relative to the project root. </summary>
        public static string PathOf(string localeCode) => $"{Folder}/{localeCode}{Extension}";

        /// <summary> Every key of the shared data with this table's value, empty where the table has
        /// no entry - exactly what an export writes. </summary>
        public static SortedDictionary<string, string> ReadTable(StringTableCollection collection,
            StringTable table)
        {
            var values = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var shared in collection.SharedData.Entries)
            {
                if (string.IsNullOrEmpty(shared.Key)) continue;
                values[shared.Key] = table.GetEntry(shared.Id)?.Value ?? string.Empty;
            }
            return values;
        }

        /// <summary> Parses one YAML file from disk. </summary>
        public static SortedDictionary<string, string> ReadFile(string path) =>
            StringsYaml.Read(File.ReadAllText(path, Encoding.UTF8), path);

        [MenuItem("Tools/Localization/Export Strings (table → YAML)")]
        public static void Export()
        {
            var collection = LocalizationTable.Find();
            if (collection == null) return;

            Directory.CreateDirectory(Folder);
            var summary = new Counts();

            foreach (var table in collection.StringTables)
            {
                if (table == null) continue;

                var code = table.LocaleIdentifier.Code;
                var path = PathOf(code);
                var values = ReadTable(collection, table);
                var before = File.Exists(path) ? ReadFile(path) : new SortedDictionary<string, string>();

                summary.Count(code, values, before);
                var text = StringsYaml.Write(values,
                    $"Bullet Hero UI strings - {code}. Edit values only; keys come from the game. See README.md.");
                File.WriteAllText(path, text, new UTF8Encoding(false));
            }

            Debug.Log($"[Localization] Export: {summary.Line()}");
        }

        [MenuItem("Tools/Localization/Import Strings (YAML → table)")]
        public static void Import()
        {
            var collection = LocalizationTable.Find();
            if (collection == null) return;
            if (!TryReadFiles(collection, out var files)) return;

            var summary = new Counts();
            var fileKeys = new HashSet<string>(StringComparer.Ordinal);

            foreach (var (code, values) in files)
            {
                var table = LocalizationTable.GetTable(collection, code);
                summary.Files.Add(code);
                foreach (var pair in values)
                {
                    fileKeys.Add(pair.Key);

                    var shared = collection.SharedData.GetEntry(pair.Key);
                    var current = shared == null ? null : table.GetEntry(shared.Id)?.Value;

                    // A missing entry and an empty value are the same thing to an export, so they are
                    // the same thing here too - otherwise an import after an export would create an
                    // empty entry for every untranslated key and report each one as a change.
                    if ((current ?? string.Empty) == pair.Value)
                    {
                        summary.Unchanged++;
                        continue;
                    }

                    // Counted per locale: a key the first file created is still ADDED to the second
                    // locale, which has no entry for it yet.
                    if (current == null) summary.Added++;
                    else summary.Changed++;

                    LocalizationTable.SetValue(collection, LocalizationTable.GetOrAddEntry(collection, pair.Key),
                        code, pair.Value);
                }
            }

            summary.Keys = fileKeys.Count;
            LocalizationTable.Save(collection);

            var kept = LocalizationTable.Keys(collection).Where(k => !fileKeys.Contains(k))
                .OrderBy(k => k, StringComparer.Ordinal).ToList();
            Debug.Log($"[Localization] Import: {summary.Line()}");
            if (kept.Count > 0)
                Debug.LogWarning($"[Localization] {kept.Count} key(s) not in YAML (kept): {Listed(kept)}");
        }

        [MenuItem("Tools/Localization/Remove Keys Missing From YAML")]
        public static void RemoveMissing()
        {
            var collection = LocalizationTable.Find();
            if (collection == null) return;
            if (!TryReadFiles(collection, out var files)) return;

            if (files.Count == 0)
            {
                Debug.LogError($"[Localization] No YAML under '{Folder}' - refusing to remove every key.");
                return;
            }

            var fileKeys = new HashSet<string>(files.SelectMany(f => f.Values.Keys), StringComparer.Ordinal);
            var missing = LocalizationTable.Keys(collection).Where(k => !fileKeys.Contains(k))
                .OrderBy(k => k, StringComparer.Ordinal).ToList();

            if (missing.Count == 0)
            {
                Debug.Log("[Localization] Every key in the table is in the YAML; nothing to remove.");
                return;
            }

            var confirmed = EditorUtility.DisplayDialog("Remove keys missing from YAML",
                $"{missing.Count} key(s) are in the table and in no YAML file. Remove them from the " +
                $"shared data and every locale?\n\n{string.Join("\n", missing.Take(ListedKeys))}" +
                (missing.Count > ListedKeys ? "\n..." : string.Empty),
                "Remove", "Cancel");
            if (!confirmed) return;

            foreach (var key in missing) collection.RemoveEntry(key);
            LocalizationTable.Save(collection);
            Debug.Log($"[Localization] Removed {missing.Count} key(s): {Listed(missing)}");
        }

        /// <summary> Parses every YAML file, refusing all of them when any one is malformed or names
        /// a locale the project does not ship - a partial import is worse than none. </summary>
        private static bool TryReadFiles(StringTableCollection collection,
            out List<(string Code, SortedDictionary<string, string> Values)> files)
        {
            files = new List<(string, SortedDictionary<string, string>)>();
            if (!Directory.Exists(Folder))
            {
                Debug.LogError($"[Localization] '{Folder}' does not exist - is the DocsPublic submodule checked out?");
                return false;
            }

            foreach (var path in Directory.GetFiles(Folder, "*" + Extension).OrderBy(p => p, StringComparer.Ordinal))
            {
                var code = Path.GetFileNameWithoutExtension(path);
                if (LocalizationTable.GetTable(collection, code) == null)
                {
                    Debug.LogError($"[Localization] '{path}' has no '{code}' table - add the locale first.");
                    return false;
                }

                try
                {
                    files.Add((code, ReadFile(path)));
                }
                catch (FormatException e)
                {
                    Debug.LogError($"[Localization] {e.Message}");
                    return false;
                }
            }

            return true;
        }

        private static string Listed(IReadOnlyList<string> keys) =>
            string.Join(", ", keys.Take(ListedKeys)) + (keys.Count > ListedKeys ? ", ..." : string.Empty);

        private sealed class Counts
        {
            public readonly HashSet<string> Files = new();
            public int Keys;
            public int Added;
            public int Changed;
            public int Unchanged;

            /// <summary> Export's side: what writing <paramref name="after"/> over <paramref name="before"/> moves. </summary>
            public void Count(string code, SortedDictionary<string, string> after,
                SortedDictionary<string, string> before)
            {
                Files.Add(code);
                Keys = Math.Max(Keys, after.Count);
                foreach (var pair in after)
                {
                    if (!before.TryGetValue(pair.Key, out var old)) Added++;
                    else if (old != pair.Value) Changed++;
                    else Unchanged++;
                }
            }

            public string Line() =>
                $"files: {Files.Count}, keys: {Keys}, added: {Added}, changed: {Changed}, unchanged: {Unchanged}";
        }
    }
}
