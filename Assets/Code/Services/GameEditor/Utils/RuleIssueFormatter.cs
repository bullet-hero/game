using System;
using System.Collections;
using BH.SDK.Rules;
using BH.SDK.Validations;
using BH.SDK.Validations.Graph;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    // Split out of LevelRulesService so the row-building rules can be tested without a loaded level:
    // the service needs GameData, an OperationPool and a LevelStateBuilder, none of which exist in an
    // EditMode test, while everything interesting about how a finding reads is right here.

    /// <summary> Turns SDK findings into the rows the rules list shows. </summary>
    public static class RuleIssueFormatter
    {
        /// <summary> Longest value text a row will show; anything past it is elided, since a row is
        /// one line and a whole serialized collection would push the path off screen. </summary>
        public const int MaxValueLength = 64;

        public const string NullValue = "(null)";

        /// <summary> Shown when a trace no longer resolves - a repair that removed a collection
        /// entry leaves every issue below it pointing at an index that is gone. </summary>
        public const string GoneValue = "(gone)";

        public static RuleIssueEntry BuildEntry(RuleIssue issue, RuleRoot root)
        {
            return new RuleIssueEntry(issue.Rule.RuleNameKey, issue.Rule.Group, root, issue.GetPath(),
                FormatIssueValue(issue), string.Empty, issue.Rule.HasFix, false, issue);
        }

        /// <summary> Reads an issue's current value off the model it was found in. Re-walking the
        /// trace can throw once a repair has landed (a removed list entry, a re-keyed dictionary),
        /// which is a normal outcome of fixing rather than an error worth propagating. </summary>
        public static string FormatIssueValue(RuleIssue issue)
        {
            try
            {
                return FormatValue(issue.GetValue());
            }
            catch (Exception)
            {
                return GoneValue;
            }
        }

        /// <summary> A graph finding never carries a repair, and has no single value to name either -
        /// its Message is what the row shows instead. </summary>
        public static RuleIssueEntry BuildEntry(GraphIssue issue)
        {
            return new RuleIssueEntry(issue.Rule.GetKey(), issue.Group, RuleRoot.Level, issue.Path,
                string.Empty, issue.Message, false, true, default);
        }

        /// <summary> One-line rendering of whatever a rule was looking at. A collection reports its
        /// size rather than its contents - a broken keyframe list is thousands of entries long, and
        /// what the author needs to see is that the list is the problem, not what is in it. </summary>
        public static string FormatValue(object value)
        {
            switch (value)
            {
                case null:
                    return NullValue;
                case string text:
                    return Elide(text);
                case ICollection collection:
                    return "Count = " + collection.Count;
                default:
                    return Elide(value.ToString());
            }
        }

        private static string Elide(string text)
        {
            if (text == null) return NullValue;
            return text.Length <= MaxValueLength ? text : text[..MaxValueLength] + "...";
        }

        /// <summary> Short severity label for the status line, e.g. "3 errors, 1 advice". </summary>
        public static string GetGroupName(RuleGroup group)
        {
            return group switch
            {
                RuleGroup.Error => "error",
                RuleGroup.Warning => "warning",
                RuleGroup.Advice => "advice",
                _ => "unclassified",
            };
        }
    }
}
