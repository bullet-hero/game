using System.Text;
using BH.SDK.Interop;

namespace BH.Services.GameEditor.Utils
{
    // The same indirection GeneratorTextService exists for, applied to the other place this project
    // shows machine-named things to a person. An InteropIssue carries a stable snake_case Code plus
    // an English sentence, and its own doc comment says the code is "meant for a localization lookup
    // and for a test to assert on - never for display on its own". Until there is a localization
    // table, the code is humanized here and the English sentence is shown under it: when the table
    // arrives, this file changes and no converter does.
    //
    // The severity gets the same treatment for the same reason - it is an enum member name, not a
    // word anybody chose to show.

    /// <summary> Turns an interop report's codes into the text the report window shows. </summary>
    public static class InteropTextService
    {
        /// <summary> "theme_key_unreadable" -> "Theme Key Unreadable". </summary>
        public static string IssueLabel(InteropIssue issue)
            => issue == null ? string.Empty : Humanize(issue.Code);

        /// <summary> The sentence under the label - the converter's own English, which stays useful
        /// verbatim in a bug report even once the label above it is translated. </summary>
        public static string IssueDetail(InteropIssue issue) => issue?.Message ?? string.Empty;

        /// <summary> Where the first occurrence was, in the source document's own terms, with the
        /// count when there was more than one. </summary>
        public static string IssueOrigin(InteropIssue issue)
        {
            if (issue == null) return string.Empty;

            var hasPath = !string.IsNullOrEmpty(issue.FirstPath);
            if (issue.Count <= 1) return hasPath ? issue.FirstPath : string.Empty;
            return hasPath ? $"x{issue.Count}, first at {issue.FirstPath}" : $"x{issue.Count}";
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

                var origin = IssueOrigin(issue);
                if (!string.IsNullOrEmpty(origin)) builder.Append(" (").Append(origin).Append(')');

                builder.AppendLine().Append("    ").AppendLine(issue.Message);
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
