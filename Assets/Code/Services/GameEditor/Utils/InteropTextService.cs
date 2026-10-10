using System.Text;
using BH.SDK.Interop;

namespace BH.Services.GameEditor.Utils
{
    // This file stays ENGLISH on purpose (Docs/Issues/LOCALIZATION_HISTORY.md): a conversion report is
    // attached to bug reports, and the code plus the converter's own English sentence is what matches the
    // converter's source.

    // The GeneratorTextService indirection for InteropIssue: a stable snake_case Code plus an English
    // sentence (the code is never for display alone). Until a table exists the code is humanized and the
    // sentence shown under it; the severity, an enum member name, gets the same treatment.

    /// <summary> Turns an interop report's codes into the text the report window shows. </summary>
    public static class InteropTextService
    {
        /// <summary> "theme_key_unreadable" -> "Theme Key Unreadable". </summary>
        public static string IssueLabel(InteropIssue issue)
            => issue == null ? string.Empty : Humanize(issue.Code);

        /// <summary> The sentence under the label - the converter's own English, which stays useful
        /// verbatim in a bug report even once the label above it is translated. </summary>
        public static string IssueDetail(InteropIssue issue) => issue?.Message ?? string.Empty;

        // A count answers "how bad", not "where": an issue remembers up to InteropIssue.MaxTrackedPaths
        // distinct places, and the count comes first because it says whether the list is the whole story or a
        // sample.

        /// <summary> The places a finding was hit, as one line under its sentence. </summary>
        public static string IssuePaths(InteropIssue issue)
        {
            if (issue == null || issue.Paths.Count == 0) return string.Empty;

            var builder = new StringBuilder();
            if (issue.Count > 1) builder.Append(issue.Count).Append(" times, at ");
            else builder.Append("at ");

            for (var i = 0; i < issue.Paths.Count; i++)
            {
                if (i > 0) builder.Append(", ");
                builder.Append(issue.Paths[i]);
            }

            // Two different truncations, and conflating them would misinform: the paths list can be
            // full while the count is higher (the same place hit repeatedly), and it can be cut
            // because more DISTINCT places were reached than it keeps.
            if (issue.HasMorePaths) builder.Append(", and elsewhere");

            return builder.ToString();
        }

        public static string SeverityLabel(InteropSeverity severity) => severity switch
        {
            InteropSeverity.Info => "Worth knowing",
            InteropSeverity.Approximated => "Approximated",
            InteropSeverity.Deferred => "Not yet supported",
            InteropSeverity.Dropped => "Lost",
            InteropSeverity.Failed => "Could not be read",
            _ => Humanize(severity.ToString()),
        };

        /// <summary> The one line that goes to the log, so an author who is not looking at the
        /// window still knows there is something to look at. </summary>
        public static string Summary(InteropReport report, string what)
        {
            if (report == null || report.Issues.Count == 0) return $"{what}: nothing was lost.";
            return $"{what}: {report.Issues.Count} note(s), worst {SeverityLabel(report.Worst)}.";
        }

        /// <summary> The whole report as plain text, for the window's copy button - what an author
        /// pastes into a bug report. </summary>
        public static string ToPlainText(InteropReport report)
        {
            if (report == null) return string.Empty;

            var builder = new StringBuilder();
            foreach (var issue in report.Issues)
            {
                builder.Append('[').Append(SeverityLabel(issue.Severity)).Append("] ")
                    .Append(issue.Code);

                builder.AppendLine().Append("    ").AppendLine(issue.Message);

                // The copy button exists so a report can leave the game and land in a bug report,
                // which is exactly where the list of places is worth more than on screen - a reader
                // there cannot go and look for themselves.
                var where = IssuePaths(issue);
                if (!string.IsNullOrEmpty(where)) builder.Append("    ").AppendLine(where);
            }

            return builder.ToString();
        }

        /// <summary> "theme_key_unreadable" -> "Theme Key Unreadable". </summary>
        public static string Humanize(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            var builder = new StringBuilder(key.Length);
            var capitalize = true;
            foreach (var symbol in key)
            {
                if (symbol == '_')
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
    }
}