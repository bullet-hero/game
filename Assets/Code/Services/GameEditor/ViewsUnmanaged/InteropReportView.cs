using System;
using System.Collections.Generic;
using BH.SDK.Interop;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.ViewsUnmanaged;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // A conversion between this format and another game's is lossy in both directions, and the whole
    // point of InteropReport is that the losses are said out loud rather than discovered later by
    // looking at the level. Saying them into the log one line at a time did not achieve that: an
    // import of a real level produces a dozen notes, the log is where routine chatter also goes, and
    // the lines are the converter's own English rather than anything localizable.
    //
    // So the log gets ONE line - a count and the worst severity - and this window gets the rest.
    //
    // IT IS A LISTVIEW OVER A SORTED SOURCE, not a hand-built stack inside a ScrollView, and the
    // difference is what a real level's report costs: a five-level workshop import produces a dozen
    // findings, each of which now carries up to thirty-two places it was hit, so the window builds
    // rows for content it is not showing. A ListView pools and virtualizes; the old code pooled by
    // hand and virtualized nothing. Sorting the SOURCE rather than looping the severities in
    // descending order is the other half - the loop ran five times over every issue to produce the
    // order a comparison produces once.
    //
    // Rows are still built in makeItem rather than from a UXML template. A row here is three labels
    // in a column; the Rules tab uses a template because its row has a button, a fixed-width key
    // column and a value line, which is an arrangement worth laying out. Severity is a class swap on
    // the row, exactly as .rule-row--* is, and every class comes off before the new one goes on
    // because the ListView REUSES the element.
    //
    // Generic on purpose: it holds no reference to Afterbeat or to whatever format comes next. A
    // caller hands it a report and a name for what produced it.

    /// <summary> Everything a conversion had to give up, in one window. </summary>
    public class InteropReportView : View
    {
        private const int HeadFontSize = 22;
        private const int DetailFontSize = 18;

        private readonly Label _title;
        private readonly Label _summary;
        private readonly ListView _list;
        private readonly Button _copy;
        private readonly Button _ok;
        private readonly Button _close;

        // ListView needs an IList it can index; a report owns an IReadOnlyList, and this one is
        // sorted worst-first besides - so the window keeps its own.
        private readonly List<InteropIssue> _issues = new();
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(3);

        private string _plainText = string.Empty;

        public InteropReportView(VisualElement root, KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _title = Root.Q<Label>("interop-report-title");
            _summary = Root.Q<Label>("interop-report-summary");
            _list = Root.Q<ListView>("interop-report-list");
            _copy = Root.Q<Button>("interop-report-copy");
            _ok = Root.Q<Button>("interop-report-ok");
            _close = Root.Q<Button>("close");

            _list.itemsSource = _issues;
            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _copy.SubscribeCallback<ClickEvent>(OnCopyClicked).AddTo(_disposables);
            _ok.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _plainText = string.Empty;
            _issues.Clear();
            _list.RefreshItems();
        }

        /// <summary> Shows one report. A clean one opens nothing - there is no reason to interrupt an
        /// author to tell them that everything crossed. </summary>
        public void Open(InteropReport report, string what)
        {
            if (report == null || report.Issues.Count == 0) return;

            _title.text = what;
            _summary.text = InteropTextService.Summary(report, what);
            _plainText = InteropTextService.ToPlainText(report);

            // Worst first: an author reading three lines of a twelve-line report has to be reading
            // the three that cost them something. Ties keep the order the conversion hit them in,
            // which is the order the source document is laid out in - so a stable sort, not any
            // sort. List<T>.Sort is NOT stable, hence the index tie-break.
            _issues.Clear();
            _issues.AddRange(report.Issues);
            _issues.Sort(CompareWorstFirst(report));

            _list.RefreshItems();
            _list.ScrollToItem(0);
            Show();
        }

        private static System.Comparison<InteropIssue> CompareWorstFirst(InteropReport report)
        {
            var order = new Dictionary<InteropIssue, int>(report.Issues.Count);
            for (var i = 0; i < report.Issues.Count; i++) order[report.Issues[i]] = i;

            return (left, right) => left.Severity != right.Severity
                ? right.Severity.CompareTo(left.Severity)
                : order[left].CompareTo(order[right]);
        }

        private static VisualElement MakeItem()
        {
            var row = new VisualElement();
            row.AddToClassList("interop-row");

            var head = new Label { name = "head" };
            head.AddToClassList("text1");
            head.style.fontSize = HeadFontSize;
            head.style.whiteSpace = WhiteSpace.Normal;
            row.Add(head);

            var detail = new Label { name = "detail" };
            detail.AddToClassList("text1");
            detail.style.fontSize = DetailFontSize;
            detail.style.whiteSpace = WhiteSpace.Normal;
            detail.style.opacity = 0.75f;
            row.Add(detail);

            var paths = new Label { name = "paths" };
            paths.AddToClassList("text1");
            paths.AddToClassList("interop-row__paths");
            row.Add(paths);

            return row;
        }

        private void BindItem(VisualElement element, int index)
        {
            if (index < 0 || index >= _issues.Count) return;
            var issue = _issues[index];

            var head = element.Q<Label>("head");
            var detail = element.Q<Label>("detail");
            var paths = element.Q<Label>("paths");

            head.text = $"[{InteropTextService.SeverityLabel(issue.Severity)}] " +
                        InteropTextService.IssueLabel(issue);
            detail.text = InteropTextService.IssueDetail(issue);

            var where = InteropTextService.IssuePaths(issue);
            paths.text = where;
            paths.style.display = string.IsNullOrEmpty(where) ? DisplayStyle.None : DisplayStyle.Flex;

            // The row is REUSED by the ListView, so every severity class has to come off before the
            // new one goes on - the same rule LevelRulesView's own header states.
            element.RemoveFromClassList("interop-row--failed");
            element.RemoveFromClassList("interop-row--dropped");
            element.RemoveFromClassList("interop-row--deferred");
            element.RemoveFromClassList("interop-row--approximated");

            var severityClass = SeverityClass(issue.Severity);
            if (severityClass != null) element.AddToClassList(severityClass);
        }

        private static string SeverityClass(InteropSeverity severity) => severity switch
        {
            InteropSeverity.Failed => "interop-row--failed",
            InteropSeverity.Dropped => "interop-row--dropped",
            InteropSeverity.Deferred => "interop-row--deferred",
            InteropSeverity.Approximated => "interop-row--approximated",
            _ => null,
        };

        // The system clipboard, so the text survives leaving the game - which is the whole reason a
        // copy button exists on a window whose text is already on screen.
        private void OnCopyClicked(ClickEvent evt) => GUIUtility.systemCopyBuffer = _plainText;

        private void OnCloseClicked(ClickEvent evt) => Hide();
    }
}