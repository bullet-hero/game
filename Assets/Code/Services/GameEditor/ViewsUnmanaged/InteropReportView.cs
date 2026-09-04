using System.Collections.Generic;
using BH.SDK.Interop;
using BH.Services.GameEditor.Utils;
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
    // So the log gets ONE line - a count and the worst severity - and this window gets the rest,
    // grouped worst-first. Rows are built in code because a row is a label stack, not an arrangement
    // worth laying out in UXML, and because the count is per-conversion; the elements are pooled for
    // the same reason ContextMenuView pools its buttons.
    //
    // Generic on purpose: it holds no reference to Afterbeat or to whatever format comes next. A
    // caller hands it a report and a name for what produced it.

    /// <summary> Everything a conversion had to give up, in one window. </summary>
    public class InteropReportView : View
    {
        private readonly Label _title;
        private readonly Label _summary;
        private readonly ScrollView _list;
        private readonly Button _copy;
        private readonly Button _ok;
        private readonly Button _close;

        private readonly List<VisualElement> _rows = new();
        private readonly CompositeDisposable _disposables = new(3);

        private string _plainText = string.Empty;

        public InteropReportView(VisualElement root) : base(root)
        {
            _title = Root.Q<Label>("interop-report-title");
            _summary = Root.Q<Label>("interop-report-summary");
            _list = Root.Q<ScrollView>("interop-report-list");
            _copy = Root.Q<Button>("interop-report-copy");
            _ok = Root.Q<Button>("interop-report-ok");
            _close = Root.Q<Button>("close");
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
            _disposables.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _plainText = string.Empty;
        }

        /// <summary> Shows one report. A clean one opens nothing - there is no reason to interrupt an
        /// author to tell them that everything crossed. </summary>
        public void Open(InteropReport report, string what)
        {
            if (report == null || report.Issues.Count == 0) return;

            _title.text = what;
            _summary.text = InteropTextService.Summary(report, what);
            _plainText = InteropTextService.ToPlainText(report);

            Build(report);
            Show();
        }

        // Worst first: an author reading three lines of a twelve-line report has to be reading the
        // three that cost them something.
        private void Build(InteropReport report)
        {
            var used = 0;
            for (var severity = InteropSeverity.Failed; ; severity--)
            {
                foreach (var issue in report.Issues)
                {
                    if (issue.Severity != severity) continue;
                    Fill(Row(used++), issue);
                }

                if (severity == InteropSeverity.Info) break;
            }

            for (var i = used; i < _rows.Count; i++) _rows[i].style.display = DisplayStyle.None;
        }

        private VisualElement Row(int index)
        {
            if (index < _rows.Count)
            {
                _rows[index].style.display = DisplayStyle.Flex;
                return _rows[index];
            }

            var row = new VisualElement();
            row.style.marginBottom = 8;
            row.Add(new Label { name = "head" });
            row.Add(new Label { name = "detail" });

            row.Q<Label>("head").AddToClassList("text1");
            row.Q<Label>("detail").AddToClassList("text1");

            _list.Add(row);
            _rows.Add(row);
            return row;
        }

        private static void Fill(VisualElement row, InteropIssue issue)
        {
            var head = row.Q<Label>("head");
            var detail = row.Q<Label>("detail");

            var origin = InteropTextService.IssueOrigin(issue);
            head.text = string.IsNullOrEmpty(origin)
                ? $"[{InteropTextService.SeverityLabel(issue.Severity)}] {InteropTextService.IssueLabel(issue)}"
                : $"[{InteropTextService.SeverityLabel(issue.Severity)}] {InteropTextService.IssueLabel(issue)}  ({origin})";
            head.style.fontSize = 22;

            detail.text = InteropTextService.IssueDetail(issue);
            detail.style.fontSize = 18;
            detail.style.whiteSpace = WhiteSpace.Normal;
            detail.style.opacity = 0.75f;
        }

        // The system clipboard, so the text survives leaving the game - which is the whole reason a
        // copy button exists on a window whose text is already on screen.
        private void OnCopyClicked(ClickEvent evt) => GUIUtility.systemCopyBuffer = _plainText;

        private void OnCloseClicked(ClickEvent evt) => Hide();
    }
}
