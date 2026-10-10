using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BH.Shared.Utils;
using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor
{
    // Checks every hint key authored in UXML against the key grammar. It reads the .uxml, not the table:
    // the keys are AUTHORED there, and only the markup says whether a button is a tooltip or a window.
    // Whether an entry exists is LocalizationKeyAudit's question.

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

        // A hint whose key is chosen per selection (the generators panel's `?`) has none to author; the
        // element says so with this class, read as a plain class-list entry and never matched by USS.
        private const string RuntimeKeyClass = "runtime-key";

        private static readonly Regex ClassPattern = new(
            @"\bclass\s*=\s*""(?<value>[^""]*)""",
            RegexOptions.Compiled);

        [MenuItem("Tools/Localization/Validate Hint Keys")]
        public static void Validate()
        {
            var problems = CollectProblems(out var summary);

            if (problems.Count == 0) Debug.Log($"[Hint keys] OK - {summary}");
            else
                Debug.LogError(
                    $"[Hint keys] {summary}{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
        }

        // SPLIT FROM THE MENU ITEM so a test can assert on it: a check that only ever reaches a human
        // through the console is one nobody runs until something is already wrong. The menu item is
        // now the same call plus a Debug line, and `Services.Shared.Tests` fails on a non-empty list.

        /// <summary> Every problem with the hint keys authored in UXML, empty when there is none. </summary>
        public static List<string> CollectProblems(out string summary)
        {
            var files = Directory.GetFiles(UxmlRoot, "*.uxml", SearchOption.AllDirectories);

            var kindByKey = new Dictionary<string, string>();
            var whereByKey = new Dictionary<string, string>();
            var problems = new List<string>();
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

                    var attrs = button.Groups["attrs"].Value;
                    if (HasRuntimeKeyClass(attrs))
                    {
                        total--;
                        continue;
                    }

                    var keyMatch = KeyPattern.Match(attrs);
                    if (!keyMatch.Success)
                    {
                        problems.Add($"{where}: {kind} has no `key` attribute");
                        continue;
                    }

                    var key = keyMatch.Groups["key"].Value;
                    if (!LocalizationKeyFormat.IsValid(key, out var reason))
                    {
                        problems.Add($"{where}: '{key}' - {reason}");
                        continue;
                    }

                    // Sharing a key across buttons is legal; across the two KINDS it is not: a tooltip reads
                    // one entry and a window reads a header/body pair, so one of them resolves to nothing.
                    if (kindByKey.TryGetValue(key, out var seenKind) && seenKind != kind)
                    {
                        problems.Add(
                            $"{where}: '{key}' is a {kind} here but a {seenKind} at {whereByKey[key]}");
                        continue;
                    }

                    kindByKey[key] = kind;
                    whereByKey[key] = where;
                }
            }

            summary = $"{total} hint buttons, {kindByKey.Count} distinct keys, " +
                      $"across {files.Length} uxml files.";
            return problems;
        }

        private static bool HasRuntimeKeyClass(string attrs)
        {
            var match = ClassPattern.Match(attrs);
            if (!match.Success) return false;

            foreach (var entry in match.Groups["value"].Value.Split(' '))
                if (entry == RuntimeKeyClass)
                    return true;
            return false;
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