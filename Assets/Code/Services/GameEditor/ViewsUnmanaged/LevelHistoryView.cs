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
    // THE LEVEL SETTINGS "HISTORY" TAB - the session's operation tree drawn the way a git GUI draws
    // commits, newest at the top, one column per branch. It exists because undo/redo could always
    // only answer "one step back" and never "what did I try, and where did I leave it".
    //
    // Rows are HAND-BUILT rather than cloned from a `.uxml`, the same call LevelRulesView's journal
    // rows make: a row is a canvas and two labels, with nothing to arrange in UI Builder, and a
    // template would need a serialized slot on the EditorSettings asset assigned by hand before the
    // tab worked at all. The handler-in-MakeItem / state-in-BindItem split is not optional - ListView
    // pools its rows, so a callback registered per bind stacks one more each time a row scrolls past.
    //
    // It does NOT own its own visibility: LevelSettingsView's button group shows and hides
    // `history-view` by name. Refreshing is driven from OperationBuffer.BufferUpdated, which fires on
    // every edit AND on every move through the tree - including each step of a jump, which is what
    // makes the current-node ring travel while the level replays.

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

            // VIRTUALIZATION IS THE WHOLE REASON THIS IS A ListView. The history is bounded at
            // LevelEditorSettings.OperationGraphLength (512) but every row owns a Painter2D canvas,
            // and painting all of them would be 512 meshes for the dozen anyone can see. FixedHeight
            // is stated rather than left to the default because the row height is load-bearing here:
            // it is what the lane lines are drawn against, so a DynamicHeight list would break them.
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
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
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

            // COALESCED ONTO THE NEXT FRAME, for the reason every multi-bind inspector here already
            // does it: one author-visible edit can be a whole OpGroup, and a jump raises this on
            // every step. Rebuilding per notification would run the layout and RefreshItems several
            // times for one frame's worth of change.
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

            // WHAT THE CAPACITY TOOK IS SAID OUT LOUD. A branch dropped for room is the one loss this
            // feature can inflict on the very thing it exists to keep, and a branch that vanishes with
            // nothing said reads as a bug rather than as a limit. The count is cumulative for the
            // session, since that is the number that answers "should I raise the budget".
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
            // A SLID ROOT IS NOT THE LEVEL BEING OPENED, and saying so would be the graph's one
            // outright lie: past the capacity the first row is wherever the history had to be cut, and
            // an author reading "Level opened" there would take the absence of everything above it as
            // proof they had not done it.
            if (row.IsRoot)
                return _text.Get(_buffer.Graph.IsTruncated
                    ? "editor_history_truncated"
                    : "editor_history_root");

            if (string.IsNullOrEmpty(row.Node.NameKey)) return _text.Get("editor_history_root");

            return _text.GetOr(row.Node.NameKey, row.Node.NameKey);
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
