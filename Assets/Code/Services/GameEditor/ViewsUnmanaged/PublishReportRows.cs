using System;
using System.Collections;
using System.Linq;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Publishing;
using BH.SDK.Rules;
using BH.Services.Root.Services;
using BH.Services.Shared.Steam;
using BH.Shared.Localization;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // ONE RENDERING OF A READINESS REPORT, for the two surfaces that grade content before it leaves the
    // device (a collection in the Library tab, the open level in the Publication tab), so the two can
    // never word a finding differently. A rule's title is localized through `editor_publish-rule_<kebab>`
    // and falls back to the analyzer's own English message: the SDK is BCL-only and cannot reach a
    // string table, and a rule added there without a key is still readable here.
    //
    // EVERY FINDING CARRIES A `?` WITH ITS FACTS. The title alone ("a resource states no license")
    // left the author guessing which of forty resources it meant and what to do about it. The line
    // now names the resource, and the `?` unfolds `editor_publish-rule-detail_<kebab>` filled with the
    // issue's Args - the license it has, what the service takes instead, the sizes against the limit.
    // An enum among the Args is named through its own `enum_` key, so the facts read in the language
    // on screen. The detail folds open IN PLACE rather than in a floating tooltip: the text is built
    // per finding, the hint system resolves keys only, and a folded block works the same on touch.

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
                into.Add(Finding(issue, text));
        }

        private static VisualElement Finding(PublishIssue issue, ILocalizedText text)
        {
            var rule = EnumKeys.ToKebabCase(issue.Rule.ToString());
            var args = issue.Args.Select(arg => Name(arg, text)).ToArray();

            var title = text.GetOr("editor_publish-rule_" + rule, issue.Message);
            if (issue.Args.Length >= 2 && issue.Args[0] is ResourceType)
                title += ": " + text.Get("editor_publish_subject", args[0], args[1]);

            var finding = new VisualElement();
            finding.AddToClassList("publish-finding");
            var group = GroupClass(issue.Group);
            if (group != null) finding.AddToClassList(group);

            var head = new VisualElement();
            head.AddToClassList("publish-finding__head");
            finding.Add(head);

            var line = Line(title, null);
            line.AddToClassList("publish-finding__title");
            head.Add(line);

            var detail = Line(Detail(issue, rule, args, text), null);
            detail.AddToClassList("publish-finding__detail");
            detail.style.display = DisplayStyle.None;

            var help = new Button(() => detail.style.display =
                detail.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None)
            {
                tooltip = text.Get("editor_publish_help"),
            };
            help.AddToClassList("hint-btn");
            help.AddToClassList("hint-btn--tooltip");
            head.Add(help);

            finding.Add(detail);
            return finding;
        }

        // A rule whose facts differ by case (the level's license: none at all, or one the service
        // refuses) has a `-bare` detail for the case with no facts to name.
        //
        // PRESENCE IS ASKED WITH TryGetTemplate, NEVER TryGet: TryGet formats the entry with no
        // arguments, and Smart Format throws on the first `{1}` it cannot fill - which aborted the whole
        // report after its summary line.
        private static string Detail(PublishIssue issue, string rule, object[] args, ILocalizedText text)
        {
            var key = "editor_publish-rule-detail_" + rule;
            if (args.Length == 0 && text.TryGetTemplate(key + "-bare", null, out _)) return text.Get(key + "-bare");
            return text.TryGetTemplate(key, null, out _) ? text.Get(key, args) : issue.Message;
        }

        /// <summary> One fact of a finding, in the language on screen. </summary>
        private static string Name(object arg, ILocalizedText text)
        {
            switch (arg)
            {
                case null:
                    return string.Empty;
                case Enum value:
                    return text.GetOr(EnumKeys.Key(value.GetType(), value.ToString()), value.ToString());
                case string plain:
                    return plain;
                case IEnumerable many:
                    var names = many.Cast<object>().Select(item => Name(item, text)).ToList();
                    return names.Count == 0 ? text.Get("editor_publish_any") : string.Join(", ", names);
                default:
                    return arg.ToString();
            }
        }

        // HOW A PUBLISH ENDED IS A BLOCK, NOT A STATUS LINE. A success names the item and opens it; a
        // failure names the reason in the author's language, shows what was sent and what Steam answered
        // (the client's own data, English, quotable), and a `?` unfolds why Steam refuses that way and
        // where to get help. A line of "InvalidParam" was all the author had to go on before.

        /// <summary> Draws how a publish ended into <paramref name="into"/> and writes it to the log. </summary>
        public static void ShowOutcome(VisualElement host, WorkshopPublishResult result, ILocalizedText text,
            UserLogger logger)
        {
            host.Clear();
            host.style.display = DisplayStyle.Flex;

            var into = new VisualElement();
            into.AddToClassList("publish-outcome");
            into.AddToClassList("share-finding");
            host.Add(into);

            if (result.Success)
            {
                var key = result.NeedsAgreement ? "editor_publish_needs-agreement"
                    : result.Created ? "editor_publish_created" : "editor_publish_updated";
                logger.InfoKey(key, result.FileId);

                into.AddToClassList("rule-row--advice");
                into.RemoveFromClassList("rule-row--error");
                into.Add(Line(text.Get(key, result.FileId), null));
                if (!string.IsNullOrEmpty(result.Warning))
                    into.Add(Detail(text.Get("editor_publish_warning", result.Warning)));

                var open = new Button(() => Application.OpenURL(result.PageUrl)) { text = text.Get("editor_publish_open-item") };
                open.AddToClassList("btn1");
                open.AddToClassList("publish-outcome__button");
                into.Add(open);
                return;
            }

            var reason = text.GetOr(EnumKeys.Key(typeof(WorkshopFailure), result.Failure.ToString()), result.Failure.ToString());
            logger.ErrorKey("editor_publish_failed", reason);

            into.AddToClassList("rule-row--error");
            into.RemoveFromClassList("rule-row--advice");

            var head = new VisualElement();
            head.AddToClassList("publish-finding__head");
            var title = Line(text.Get("editor_publish_failed", reason), null);
            title.AddToClassList("publish-finding__title");
            head.Add(title);
            into.Add(head);

            if (!string.IsNullOrEmpty(result.Error))
                into.Add(Detail(text.Get("editor_publish_client-data", result.Error)));

            var help = new VisualElement();
            help.AddToClassList("publish-outcome__help");
            help.style.display = DisplayStyle.None;
            help.Add(Detail(text.GetOr("editor_publish-failure-help_" + EnumKeys.ToKebabCase(result.Failure.ToString()),
                text.Get("editor_publish-failure-help_other"))));
            help.Add(Link(text.Get("editor_publish_help-docs"), text.Get("editor_publish_help-docs-url")));
            help.Add(Link(text.Get("editor_publish_help-steam-support"), "https://help.steampowered.com/"));
            help.Add(Link(text.Get("editor_publish_help-agreement"), "https://steamcommunity.com/sharedfiles/workshoplegalagreement"));
            into.Add(help);

            var toggle = new Button(() => help.style.display =
                help.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None)
            {
                tooltip = text.Get("editor_publish_help"),
            };
            toggle.AddToClassList("hint-btn");
            toggle.AddToClassList("hint-btn--tooltip");
            head.Add(toggle);
        }

        private static Label Detail(string value)
        {
            var label = Line(value, null);
            label.AddToClassList("publish-finding__detail");
            return label;
        }

        private static Button Link(string title, string url)
        {
            var button = new Button(() => Application.OpenURL(url)) { text = title };
            button.AddToClassList("btn1");
            button.AddToClassList("publish-outcome__link");
            return button;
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
