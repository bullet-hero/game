using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BH.Shared.Utils;
using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor
{
    // Checks every hint key authored in UXML against the project's localization key grammar. It
    // reads the .uxml files rather than the string table on purpose, and that is not a shortcut:
    //
    //   - The keys are AUTHORED here. A typo in a `key=` attribute is the failure this exists to
    //     catch, and by the time it reaches the table it has become a missing entry instead - which
    //     only shows up when someone happens to click that one button.
    //   - This assembly does not reference Unity.Localization, and per the project's conventions an
    //     asmdef reference change goes through the AssemblyBuilder assets rather than being
    //     hand-edited. Reading text costs nothing and needs no reference at all.
    //
    // It deliberately does NOT check that an entry exists in the table for each key - that is the
    // table's side of the contract, HintService already warns about it once per key at runtime, and
    // asking here would need exactly the reference above.

    /// <summary> Validates the `key` attributes on hint buttons across every `.uxml`. </summary>
    public static class HintKeyValidator
    {
        private const string UxmlRoot = "Assets/UI Toolkit";

        // Matches either hint button element and captures the rest of its tag. The attributes are
        // then searched separately because UI Builder reorders them whenever it rewrites a file.
        private static readonly Regex ButtonPattern = new(
            @"<[\w.]*\.(?<kind>HintTooltipButton|HintWindowButton)\b(?<attrs>[^>]*)>",
            RegexOptions.Compiled);

        private static readonly Regex KeyPattern = new(
            @"\bkey\s*=\s*""(?<key>[^""]*)""",
            RegexOptions.Compiled);

        [MenuItem("Tools/Localization/Validate Hint Keys")]
        public static void Validate()
        {
            var files = Directory.GetFiles(UxmlRoot, "*.uxml", SearchOption.AllDirectories);

            var kindByKey = new Dictionary<string, string>();
            var whereByKey = new Dictionary<string, string>();
            var problems = new StringBuilder();
            var total = 0;

            foreach (var file in files)
            {
                var text = File.ReadAllText(file);
                var shown = file.Replace(Path.DirectorySeparatorChar, '/');

                foreach (Match button in ButtonPattern.Matches(text))
                {
                    total++;

                    var kind = button.Groups["kind"].Value;
                    var where = $"{shown}:{LineOf(text, button.Index)}";

                    var keyMatch = KeyPattern.Match(button.Groups["attrs"].Value);
                    if (!keyMatch.Success)
                    {
                        problems.AppendLine($"{where}: {kind} has no `key` attribute");
                        continue;
                    }

                    var key = keyMatch.Groups["key"].Value;
                    if (!LocalizationKeyFormat.IsValid(key, out var reason))
                    {
                        problems.AppendLine($"{where}: '{key}' - {reason}");
                        continue;
                    }

                    // Sharing one key across several buttons is legal and used on purpose (the four
                    // resource library browsers are one concept). Sharing it across the two KINDS is
                    // not: a tooltip reads one entry and a window reads that key's header/body pair,
                    // so one of the two would always resolve to nothing.
                    if (kindByKey.TryGetValue(key, out var seenKind) && seenKind != kind)
                    {
                        problems.AppendLine(
                            $"{where}: '{key}' is a {kind} here but a {seenKind} at {whereByKey[key]}");
                        continue;
                    }

                    kindByKey[key] = kind;
                    whereByKey[key] = where;
                }
            }

            var summary = $"{total} hint buttons, {kindByKey.Count} distinct keys, " +
                          $"across {files.Length} uxml files.";

            if (problems.Length == 0) Debug.Log($"[Hint keys] OK - {summary}");
            else Debug.LogError($"[Hint keys] {summary}{Environment.NewLine}{problems}");
        }

        private static int LineOf(string text, int index)
        {
            var line = 1;
            for (var i = 0; i < index; i++)
                if (text[i] == '\n')
                    line++;
            return line;
        }
    }
}