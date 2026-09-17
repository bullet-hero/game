using System.Text;
using BH.SDK.Interop;

namespace BH.Services.GameEditor.Utils
{
    // THIS FILE STAYS ENGLISH ON PURPOSE - recorded in Docs/Issues/LOCALIZATION_HISTORY.md. The
    // Afterbeat conversion report is what an author attaches when a converted level came out wrong,
    // and both halves of it have to survive that trip: the CODE is the converter's own identifier,
    // and the sentence under it is the converter's own English. A translated report cannot be
    // matched against the converter's source, which is the only thing that explains a finding.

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

        // A count on its own answers "how bad", never "where", and where is the half an author has
        // to act on: a finding that fired 8 000 times used to surface one example, so the other
        // 7 999 objects were unreachable. An issue now remembers up to InteropIssue.MaxTrackedPaths
        // distinct places, and this is how they read - the count first, because it is what says
        // whether the list below it is the whole story or a sample of it.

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