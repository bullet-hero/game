using BH.SDK.Publishing;
using BH.SDK.Rules;
using BH.Services.Root.Services;
using BH.Services.Shared.Steam;
using BH.Shared.Localization;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // ONE RENDERING OF A READINESS REPORT, for the two surfaces that grade content before it leaves the
    // device (a collection in the Library tab, the open level in the Publication tab), so the two can
    // never word a finding differently. A rule's title is localized through `editor_publish-rule_<kebab>`
    // and falls back to the analyzer's own English message: the SDK is BCL-only and cannot reach a
    // string table, and a rule added there without a key is still readable here.

    /// <summary> Builds the rows of a publish readiness report, and the line reporting a publish. </summary>
    public static class PublishReportRows
    {
        /// <summary> Replaces the contents of <paramref name="into"/> with one row per finding. </summary>
        public static void Fill(VisualElement into, PublishReadinessReport report, ILocalizedText text)
        {
            into.Clear();

            if (report.Count == 0)
            {
                into.Add(Line(text.Get(report.InputsComplete ? "editor_publish_ready" : "editor_publish_incomplete"), null));
                return;
            }

            into.Add(Line(text.Get("editor_publish_summary", Count(report, RuleGroup.Error),
                Count(report, RuleGroup.Warning), Count(report, RuleGroup.Advice)), null));

            foreach (var issue in report.Issues)
            {
                var title = text.GetOr("editor_publish-rule_" + EnumKeys.ToKebabCase(issue.Rule.ToString()), issue.Message);
                into.Add(Line($"{title} ({issue.Path})", GroupClass(issue.Group)));
            }
        }

        /// <summary> Writes how a publish ended into <paramref name="status"/> and the log. </summary>
        public static void ShowResult(Label status, WorkshopPublishResult result, ILocalizedText text, UserLogger logger)
        {
            if (!result.Success)
            {
                status.text = text.Get("editor_publish_failed", result.Error ?? string.Empty);
                logger.ErrorKey("editor_publish_failed", result.Error ?? string.Empty);
                return;
            }

            var key = result.NeedsAgreement ? "editor_publish_needs-agreement"
                : result.Created ? "editor_publish_created" : "editor_publish_updated";
            status.text = text.Get(key, result.FileId);
            logger.InfoKey(key, result.FileId);
        }

        /// <summary> What a profile is called in a dropdown; a profile this build does not name keeps its key. </summary>
        public static string ProfileName(PublishProfile profile, ILocalizedText text) => profile.ProfileKey switch
        {
            "standard" => text.Get("editor_publish_profile-standard"),
            "strict" => text.Get("editor_publish_profile-strict"),
            "local" => text.Get("editor_publish_profile-local"),
            _ => profile.ProfileKey,
        };

        /// <summary> What a visibility is called in a dropdown. </summary>
        public static string VisibilityName(WorkshopVisibility visibility, ILocalizedText text) => visibility switch
        {
            WorkshopVisibility.Public => text.Get("editor_publish_visibility-public"),
            WorkshopVisibility.FriendsOnly => text.Get("editor_publish_visibility-friends-only"),
            WorkshopVisibility.Private => text.Get("editor_publish_visibility-private"),
            _ => visibility.ToString(),
        };

        /// <summary> Every visibility, named, in enum order - a dropdown's index is the value. </summary>
        public static System.Collections.Generic.List<string> VisibilityNames(ILocalizedText text)
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (WorkshopVisibility visibility in System.Enum.GetValues(typeof(WorkshopVisibility)))
                names.Add(VisibilityName(visibility, text));
            return names;
        }

        private static int Count(PublishReadinessReport report, RuleGroup group)
        {
            var count = 0;
            foreach (var issue in report.Issues)
                if (issue.Group == group) count++;
            return count;
        }

        // The same tints the Rules tab uses, so an error looks like an error on every grading surface.
        private static string GroupClass(RuleGroup group) => group switch
        {
            RuleGroup.Error => "rule-row--error",
            RuleGroup.Warning => "rule-row--warning",
            RuleGroup.Advice => "rule-row--advice",
            _ => null,
        };

        private static Label Line(string value, string modifier)
        {
            var label = new Label(value);
            label.AddToClassList("text1");
            label.AddToClassList("runtime-text");
            label.style.whiteSpace = WhiteSpace.Normal;
            if (modifier != null) label.AddToClassList(modifier);
            return label;
        }
    }
}
