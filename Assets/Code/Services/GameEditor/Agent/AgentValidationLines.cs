using System.Collections.Generic;
using BH.SDK.Rules;
using BH.SDK.Validations;
using BH.SDK.Validations.Graph;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> One validation finding as the AI reads it: a line, and the identity two runs are compared by.
    /// </summary>
    public readonly struct AgentFinding
    {
        /// <summary> Rule, root and path: the same finding in two copies of a level has the same key. </summary>
        public readonly string Key;

        public readonly string Line;
        public readonly RuleGroup Group;

        public AgentFinding(string key, string line, RuleGroup group)
        {
            Key = key;
            Line = line;
            Group = group;
        }
    }

    /// <summary> The findings of a <see cref="ValidationReport"/> as lines, most severe first, and the delta
    /// between two runs. </summary>
    public static class AgentValidationLines
    {
        public const string LevelRoot = "level";
        public const string MetaRoot = "meta";

        /// <summary> Every finding of both reports; the level's rule and graph passes, then the metadata's. </summary>
        public static List<AgentFinding> Collect(ValidationReport level, ValidationReport meta)
        {
            var findings = new List<AgentFinding>();
            Add(findings, level, LevelRoot);
            Add(findings, meta, MetaRoot);

            // Stable: equal severities keep the analyzers' own order.
            var ordered = new List<AgentFinding>(findings.Count);
            foreach (var group in new[] { RuleGroup.Error, RuleGroup.Warning, RuleGroup.Advice, RuleGroup.None })
            {
                foreach (var finding in findings)
                    if (finding.Group == group)
                        ordered.Add(finding);
            }

            return ordered;
        }

        /// <summary> <c>rule Group root:path - message</c>; the rule is the word to pass as <c>rules</c> to
        /// <c>validate.fix</c>. </summary>
        public static string Format(string rule, RuleGroup group, string root, string path, string message)
            => $"{rule} {group} {root}:{path} - {message}";

        public static string KeyOf(string rule, string root, string path) => $"{rule}|{root}|{path}";

        /// <summary> The findings of <paramref name="after"/> whose key is not in <paramref name="before"/>.
        /// </summary>
        public static List<AgentFinding> NewSince(IReadOnlyList<AgentFinding> before,
            IReadOnlyList<AgentFinding> after)
        {
            var known = new HashSet<string>();
            foreach (var finding in before) known.Add(finding.Key);

            var added = new List<AgentFinding>();
            foreach (var finding in after)
                if (!known.Contains(finding.Key))
                    added.Add(finding);

            return added;
        }

        private static void Add(List<AgentFinding> findings, ValidationReport report, string root)
        {
            if (report.RuleIssues != null)
            {
                foreach (var issue in report.RuleIssues)
                {
                    var rule = issue.Rule.RuleNameKey;
                    var path = issue.GetPath();
                    var message = "value " + RuleIssueFormatter.FormatIssueValue(issue)
                                          + (issue.Rule.HasFix ? " (fixable)" : string.Empty);
                    findings.Add(new AgentFinding(KeyOf(rule, root, path),
                        Format(rule, issue.Rule.Group, root, path, message), issue.Rule.Group));
                }
            }

            if (report.GraphIssues == null) return;
            foreach (var issue in report.GraphIssues)
            {
                var rule = issue.Rule.GetKey();
                findings.Add(new AgentFinding(KeyOf(rule, root, issue.Path),
                    Format(rule, issue.Group, root, issue.Path, issue.Message), issue.Group));
            }
        }
    }
}
