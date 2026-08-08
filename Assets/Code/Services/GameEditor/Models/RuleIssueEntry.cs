using BH.SDK.Rules;
using BH.SDK.Validations;
using BH.SDK.Validations.Graph;

namespace BH.Services.GameEditor.Models
{
    /// <summary> Which of the two analyzed aggregates an issue was found in. </summary>
    public enum RuleRoot : byte
    {
        Level = 0,
        Meta = 1,
    }

    // A UI row, not a finding. The SDK's RuleIssue re-reads its value off the live model on every
    // GetValue() call, which is exactly wrong for a list the author scrolls through while fixing
    // things one by one - the untouched rows would silently re-render as the draft changes around
    // them. This snapshots what the row says at the moment it was built, and keeps the RuleIssue
    // alongside purely so a Fix button has something to apply.
    //
    // Graph findings share the row shape rather than getting a list of their own: to an author they
    // are the same kind of news ("this is wrong, here"). They never carry a repair (see GraphIssue),
    // so a graph row is always CanFix = false and keeps no finding of its own - IsGraph is what a row
    // is asked, and it only decides whether the row reads its Message or its Value.

    /// <summary> One row of the rules list: a rule or graph finding, as it read when analyzed. </summary>
    public readonly struct RuleIssueEntry
    {
        public readonly string NameKey;
        public readonly RuleGroup Group;
        public readonly RuleRoot Root;
        public readonly string Path;

        /// <summary> The offending value, formatted; empty for a graph finding. </summary>
        public readonly string Value;

        /// <summary> Human-readable explanation; only graph findings carry one. </summary>
        public readonly string Message;

        public readonly bool CanFix;
        public readonly bool IsGraph;

        /// <summary> The finding to repair; meaningless when <see cref="IsGraph"/>. </summary>
        public readonly RuleIssue Issue;

        public RuleIssueEntry(string nameKey, RuleGroup group, RuleRoot root, string path,
            string value, string message, bool canFix, bool isGraph, RuleIssue issue)
        {
            NameKey = nameKey;
            Group = group;
            Root = root;
            Path = path;
            Value = value;
            Message = message;
            CanFix = canFix;
            IsGraph = isGraph;
            Issue = issue;
        }
    }
}
