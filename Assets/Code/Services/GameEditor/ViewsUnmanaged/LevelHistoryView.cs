using System;
using System.Collections.Generic;
using BH.GameEditor.Services;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // Level Settings "History" tab: the operation tree drawn like git commits. Rows are hand-built; handlers
    // go in MakeItem and state in BindItem, since ListView pools rows. Visibility is LevelSettingsView's;
    // refresh follows OperationBuffer.BufferUpdated, so the ring travels during a jump.

    /// <summary> The operation history: every branch of this session, and a click to walk to one. </summary>
    public class LevelHistoryView : View
    {
        /// <summary> How often the "24 minutes ago" column is re-resolved, in milliseconds. </summary>
        private const long TimeRefreshMs = 30_000;

        /// <summary> Widest lane column a row will reserve. Past this the graph scrolls out of the
        /// row rather than eating the name beside it. </summary>
        private const int MaxDrawnLanes = 12;

        private readonly OperationBuffer _buffer;
        private readonly OperationHistoryJumpService _jump;
        private readonly ILocalizedText _text;

        private readonly Label _status;
        private readonly Button _cancel;
        private readonly ListView _list;

        private readonly List<HistoryRow> _rows = new();

        private readonly CompositeDisposable _disposables = new(8);

        private int _laneCount = 1;
        private bool _dirty = true;
        private bool _refreshScheduled;

        public LevelHistoryView(OperationBuffer buffer, OperationHistoryJumpService jump,
            ILocalizedText text, VisualElement root) : base(root)
        {
            _buffer = buffer;
            _jump = jump;
            _text = text;

            _status = Root.Q<Label>("history-status");
            _cancel = Root.Q<Button>("history-cancel");
            _list = Root.Q<ListView>("history-list");

            _list.itemsSource = _rows;
            _list.makeItem = MakeRow;
            _list.bindItem = BindRow;
            _list.selectionType = SelectionType.None;

            // A ListView for virtualization: the history holds up to LevelEditorSettings.OperationGraphLength
            // rows, each with a Painter2D canvas. FixedHeight is load-bearing: the lane lines are drawn
            // against the row height.
            _list.virtualizationMethod = CollectionVirtualizationMethod.FixedHeight;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _buffer.BufferUpdated.Subscribe(_ => Invalidate()).AddTo(_disposables);
            _jump.ProgressChanged.Subscribe(_ => RefreshStatus()).AddTo(_disposables);

            // Only the time column goes stale on its own; everything else is pushed. Guarded on
            // visibility rather than started and stopped, since a scheduled item outlives a hidden
            // subtree either way.
            Root.schedule.Execute(RefreshTimes).Every(TimeRefreshMs);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
            ScrollToCurrent();
        }

        private void OnCancelClicked(ClickEvent evt) => _jump.Cancel();

        // A rebuild while the tab is hidden would be work nobody can see, and the tree keeps moving
        // whether or not this screen is up - so the debt is recorded and repaid on the way in, the
        // same shape BaseTimelineView's PollVisibility uses for its own deferred work.
        private void Invalidate()
        {
            _dirty = true;
            if (!IsVisible || _refreshScheduled) return;

            // Coalesced onto the next frame: one edit can be a whole OpGroup and a jump raises this on every
            // step.
            _refreshScheduled = true;
            Root.schedule.Execute(() =>
            {
                _refreshScheduled = false;
                if (IsVisible) Refresh();
            });
        }

        private void Refresh()
        {
            _dirty = false;

            var maxLane = HistoryGraphLayout.Build(_buffer.Graph, _rows);
            _laneCount = Mathf.Clamp(maxLane + 1, 1, MaxDrawnLanes);

            _list.RefreshItems();
            RefreshStatus();
        }

        private void RefreshTimes()
        {
            if (!IsVisible) return;
            if (_dirty) Refresh();
            else _list.RefreshItems();
        }

        private void RefreshStatus()
        {
            _cancel.style.display = _jump.IsRunning ? DisplayStyle.Flex : DisplayStyle.None;

            if (_jump.IsRunning)
            {
                _status.text = _text.Get("editor_history_jumping", _jump.AppliedSteps, _jump.TotalSteps);
                return;
            }

            // Operations rather than nodes: the root is a state, not an edit, and counting it would
            // make an untouched level read as having one.
            var operations = Mathf.Max(0, _buffer.Graph.Count - 1);
            var status = _text.Get("editor_history_status", operations, CountBranches());

            // A branch dropped for capacity is said out loud (a silent vanish reads as a bug); the count is
            // cumulative for the session, answering "should I raise the budget".
            var dropped = _buffer.Graph.DroppedBranches;
            if (dropped > 0) status += "  " + _text.Get("editor_history_dropped", dropped);

            _status.text = status;
        }

        private int CountBranches()
        {
            // A branch IS a lane, and lanes are never reused - so counting the distinct ones present
            // counts exactly the lines still drawn, gaps in the numbering included.
            var lanes = 0;
            var seen = 0L;
            foreach (var node in _buffer.Graph.Nodes)
            {
                if (node.Lane >= 63) continue;
                var bit = 1L << node.Lane;
                if ((seen & bit) != 0) continue;
                seen |= bit;
                lanes++;
            }

            return Mathf.Max(1, lanes);
        }

        private void ScrollToCurrent()
        {
            for (var i = 0; i < _rows.Count; i++)
            {
                if (!_rows[i].IsCurrent) continue;
                _list.ScrollToItem(i);
                return;
            }
        }

        private sealed class RowState
        {
            public Action OnClick;
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement { name = "history-row" };
            row.AddToClassList("history-row");

            var state = new RowState();
            row.userData = state;
            row.RegisterCallback<ClickEvent>(_ => state.OnClick?.Invoke());

            row.Add(new HistoryGraphCell { name = "history-graph" });

            var name = new Label { name = "history-name" };
            name.AddToClassList("text1");
            name.AddToClassList("history-row__name");
            row.Add(name);

            var details = new Label { name = "history-details" };
            details.AddToClassList("text1");
            details.AddToClassList("history-row__details");
            row.Add(details);

            var time = new Label { name = "history-time" };
            time.AddToClassList("text1");
            time.AddToClassList("history-row__time");
            row.Add(time);

            return row;
        }

        private void BindRow(VisualElement element, int index)
        {
            var row = _rows[index];

            element.Q<HistoryGraphCell>("history-graph").Bind(row, _laneCount, _list.fixedItemHeight);
            element.Q<Label>("history-name").text = ResolveName(row);
            element.Q<Label>("history-details").text = row.Node.Details ?? string.Empty;
            element.Q<Label>("history-time").text = FormatAge(DateTime.Now - row.Node.Time);

            element.EnableInClassList("history-row--current", row.IsCurrent);

            var node = row.Node;
            var state = (RowState)element.userData;
            state.OnClick = () => _jump.Jump(node);
        }

        // The key is shown when the table has no entry for it, which is legible in a way a blank row
        // is not and says exactly what to add - the same fallback EditorView's own undo/redo log line
        // has always used.
        private string ResolveName(HistoryRow row)
        {
            // A slid root is not "Level opened": past capacity the first row is wherever the history was cut,
            // and that label would claim the absent rows were never done.
            if (row.IsRoot)
                return _text.Get(_buffer.Graph.IsTruncated
                    ? "editor_history_truncated"
                    : "editor_history_root");

            if (string.IsNullOrEmpty(row.Node.NameKey)) return _text.Get("editor_history_root");

            var name = _text.GetOr(row.Node.NameKey, row.Node.NameKey);
            return string.IsNullOrEmpty(row.Node.Caption) ? name : name + ": " + row.Node.Caption;
        }

        private string FormatAge(TimeSpan age)
        {
            if (age.TotalMinutes < 1d) return _text.Get("editor_history_time-now");
            if (age.TotalHours < 1d) return _text.Get("editor_history_time-minutes", (int)age.TotalMinutes);
            if (age.TotalDays < 1d) return _text.Get("editor_history_time-hours", (int)age.TotalHours);
            return _text.Get("editor_history_time-days", (int)age.TotalDays);
        }
    }
}