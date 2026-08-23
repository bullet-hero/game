using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace BH.Services.Editor.Localization
{
    // Every tool here answers with hundreds of lines - 350 missing keys, ~900 harvested attributes -
    // and Unity's console is the wrong surface for that: it truncates long entries, it cannot be
    // diffed between two runs, and one report buries every other message in the session.
    //
    // Reports therefore go to `Logs/`, which Unity already creates and .gitignore already excludes,
    // and the console gets ONE line saying what happened and where to read it. The file is plain
    // text and stable in order, so two runs can be diffed to see what a wave actually moved.

    /// <summary> Writes a tool's report to `Logs/Localization/` and logs one line about it. </summary>
    public static class LocalizationReport
    {
        public const string Directory = "Logs/Localization";

        public static void Write(string fileName, string summary, StringBuilder body, bool asWarning = false)
        {
            System.IO.Directory.CreateDirectory(Directory);

            var path = $"{Directory}/{fileName}";
            var text = new StringBuilder(body.Length + summary.Length + 2);
            text.AppendLine(summary);
            text.Append(body);
            File.WriteAllText(path, text.ToString());

            var line = $"[Localization] {summary} -> {path}";
            if (asWarning) Debug.LogWarning(line);
            else Debug.Log(line);
        }

        /// <summary> One titled, counted section of a report. Nothing is written for an empty one -
        /// a report should read as a list of problems, not as a list of absent problems. </summary>
        public static void Section(StringBuilder body, string title, IReadOnlyList<string> lines)
        {
            if (lines.Count == 0) return;

            body.AppendLine();
            body.AppendLine($"{title}: {lines.Count}");
            foreach (var line in lines) body.AppendLine($"  {line}");
        }
    }
}
