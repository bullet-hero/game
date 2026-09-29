using System;
using System.Collections.Generic;
using System.Text;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Findings come from EditorSettings.Templates.RuleIssueItem (RuleIssueItem.uxml) so the row can be
    // laid out in UI Builder; the journal rows below stay hand-built, being a single label with
    // nothing to arrange.
    //
    // The handler-in-MakeItem / state-in-BindItem split is the same one every other ListView here
    // uses (see LevelThemesView): ListView pools its rows, so registering a callback per bind would
    // stack one more handler on that row each time it scrolled past.

    /// <summary>
    /// The Level Settings "Rules" tab: run the SDK analysis over a draft of the level, fix findings
    /// one by one or all at once, then commit the batch or drop it.
    /// </summary>
    public class LevelRulesView : View
    {
        private readonly LevelRulesService _rules;
        private readonly EditorSettings _editorSettings;

        private readonly Button _analyze;
        private readonly Button _fixAll;
        private readonly Button _save;
        private readonly Button _discard;
        private readonly Label _status;
        private readonly ListView _issuesList;
        private readonly ListView _fixesList;

        // ListView needs an IList itemsSource it can index; the service owns IReadOnlyLists, so these
        // are rebuilt snapshots rather than aliases - same shape as LevelThemesView's own list.
        private readonly List<RuleIssueEntry> _issues = new();
        private readonly List<RuleFixRecord> _fixes = new();

        private readonly CompositeDisposable _disposables = new(8);

        private readonly ILocalizedText _text;

        public LevelRulesView(LevelRulesService rules, EditorSettings editorSettings,
            ILocalizedText text, VisualElement root)
            : base(root)
        {
            _rules = rules;
            _editorSettings = editorSettings;
            _text = text;

            _analyze = Root.Q<Button>("rules-analyze");
            _fixAll = Root.Q<Button>("rules-fix-all");
            _save = Root.Q<Button>("rules-save");
            _discard = Root.Q<Button>("rules-discard");
            _status = Root.Q<Label>("rules-status");
            _issuesList = Root.Q<ListView>("rules-issues-list");
            _fixesList = Root.Q<ListView>("rules-fixes-list");

            _issuesList.itemsSource = _issues;
            _issuesList.makeItem = MakeIssueItem;
            _issuesList.bindItem = BindIssueItem;
            _issuesList.selectionType = SelectionType.None;

            _fixesList.itemsSource = _fixes;
            _fixesList.makeItem = MakeFixItem;
            _fixesList.bindItem = BindFixItem;
            _fixesList.selectionType = SelectionType.None;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _analyze.SubscribeCallback<ClickEvent>(OnAnalyzeClicked).AddTo(_disposables);
            _fixAll.SubscribeCallback<ClickEvent>(OnFixAllClicked).AddTo(_disposables);
            _save.SubscribeCallback<ClickEvent>(OnSaveClicked).AddTo(_disposables);
            _discard.SubscribeCallback<ClickEvent>(OnDiscardClicked).AddTo(_disposables);

            _rules.Changed.Subscribe(_ => Refresh()).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
        }

        private void OnAnalyzeClicked(ClickEvent evt) => _rules.Analyze();
        private void OnFixAllClicked(ClickEvent evt) => _rules.FixAll();
        private void OnSaveClicked(ClickEvent evt) => _rules.Save();
        private void OnDiscardClicked(ClickEvent evt) => _rules.Discard();

        private void Refresh()
        {
            var analyzed = _rules.CurrentState == LevelRulesService.State.Analyzed;

            _analyze.text = _text.Get(analyzed
                ? "editor_level-rules_re-analyze"
                : "editor_level-rules_analyze");
            _analyze.SetEnabled(analyzed || _rules.CanAnalyze);
            _fixAll.SetEnabled(analyzed);
            _save.SetEnabled(analyzed);
            _discard.SetEnabled(analyzed);

            _issues.Clear();
            _issues.AddRange(_rules.Issues);
            _issuesList.RefreshItems();

            _fixes.Clear();
            _fixes.AddRange(_rules.Fixes);
            _fixesList.RefreshItems();

            _status.text = BuildStatus(analyzed);
        }

        private string BuildStatus(bool analyzed)
        {
            if (!analyzed)
            {
                return _text.Get(_rules.CanAnalyze
                    ? "editor_level-rules_not-analyzed"
                    : "editor_level-rules_not-analyzed-prefab");
            }

            if (_issues.Count == 0) return _text.Get("editor_level-rules_all-clear");

            var errors = 0;
            var warnings = 0;
            var advices = 0;
            var graph = 0;
            foreach (var entry in _issues)
            {
                if (entry.IsGraph) graph++;
                else if (entry.Group == RuleGroup.Error) errors++;
                else if (entry.Group == RuleGroup.Warning) warnings++;
                else advices++;
            }

            var builder = new StringBuilder();
            builder.Append(_text.Get("editor_level-rules_issues", _issues.Count));
            AppendCount(builder, errors, "editor_level-rules_count-error");
            AppendCount(builder, warnings, "editor_level-rules_count-warning");
            AppendCount(builder, advices, "editor_level-rules_count-advice");
            AppendCount(builder, graph, "editor_level-rules_count-graph");
            return builder.ToString();
        }

        /// <summary> Which severity class a row wears; None is unclassified and reads as advice
        /// rather than as an alarm, since no rule may claim it (RuleSeverityTests). </summary>
        private static string SeverityClass(RuleGroup group)
        {
            return group switch
            {
                RuleGroup.Error => SeverityError,
                RuleGroup.Warning => SeverityWarning,
                _ => SeverityAdvice,
            };
        }

        // Each count is a WHOLE phrase from the table rather than a number glued to a noun: Russian
        // puts the count after the word it counts ("ошибок: 3"), so a "{count} {name}" shape here
        // could only ever be right in English.
        private void AppendCount(StringBuilder builder, int count, string key)
        {
            if (count == 0) return;
            builder.Append(' ').Append(_text.Get(key, count));
        }

        private const string SeverityBase = "rule-row";
        private const string SeverityError = "rule-row--error";
        private const string SeverityWarning = "rule-row--warning";
        private const string SeverityAdvice = "rule-row--advice";

        private sealed class IssueItemState
        {
            public Action OnFix;
        }

        private VisualElement MakeIssueItem()
        {
            var row = _editorSettings.Templates.RuleIssueItem.Instantiate();
            row.Q<VisualElement>("container").AddToClassList(SeverityBase);

            var state = new IssueItemState();
            row.userData = state;
            row.Q<Button>("rule-fix").RegisterCallback<ClickEvent>(_ => state.OnFix?.Invoke());
            return row;
        }

        private void BindIssueItem(VisualElement element, int index)
        {
            var entry = _issues[index];

            // The row is REUSED by the ListView, so every severity class has to come off before the
            // one that belongs to this entry goes on - a virtualized row that scrolled past an error
            // would otherwise keep wearing it.
            var container = element.Q<VisualElement>("container");
            container.RemoveFromClassList(SeverityError);
            container.RemoveFromClassList(SeverityWarning);
            container.RemoveFromClassList(SeverityAdvice);
            container.AddToClassList(SeverityClass(entry.Group));

            element.Q<Label>("rule-key").text = _text.Get(entry.NameKey);
            element.Q<Label>("rule-path").text = $"{entry.Root}.{entry.Path}";
            element.Q<Label>("rule-value").text = entry.IsGraph ? entry.Message : "= " + entry.Value;

            var fix = element.Q<Button>("rule-fix");
            fix.SetEnabled(entry.CanFix);

            var state = (IssueItemState)element.userData;
            state.OnFix = () => _rules.FixOne(index);
        }

        private static VisualElement MakeFixItem()
        {
            var row = CreateRow();
            row.Add(CreateLabel("fix-text"));
            return row;
        }

        private void BindFixItem(VisualElement element, int index)
        {
            var record = _fixes[index];
            element.Q<Label>("fix-text").text =
                $"{_text.Get(record.NameKey)}  {record.Root}.{record.Path}  {record.ValueBefore} -> {record.ValueAfter}";
        }

        private static VisualElement CreateRow()
        {
            var row = new VisualElement();
            row.AddToClassList("container1");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 8;
            row.style.paddingRight = 8;
            return row;
        }

        private static Label CreateLabel(string name)
        {
            var label = new Label { name = name };
            label.AddToClassList("text1");
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.fontSize = 22;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            return label;
        }
    }
}