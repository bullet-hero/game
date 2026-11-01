using BH.GameEditor;
using BH.GameEditor.Utils;
using BH.SDK.Models.Events;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Views.Brief;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.InspectorBeat
{
    // A readout and a door, not an editor (why: InspectorBeat/AGENTS.md). It does not follow the Beat
    // window's selection back: both are driven by BeatSelectionService and agree without knowing each other.

    /// <summary> What the selected beat segment is, in one line, and the way through to the window
    /// that edits it. </summary>
    public class InspectorBeatView : View
    {
        private readonly GameData _gameData;
        private readonly BeatSelectionService _beatSelection;
        private readonly LevelEditor _levelEditor;
        private readonly BeatWindowView _window;

        private readonly VisualElement _core;
        private readonly VisualElement _placeholder;
        private readonly BriefInfoView _brief;
        private readonly Button _open;

        private readonly CompositeDisposable _disposables = new(8);

        // Bound by START FRAME, re-resolved on every read - a segment IS its start frame, and an edit
        // that moves it hands it a new one.
        private int _boundStartFrame = FrameRules.NoFrame;

        public InspectorBeatView(GameData gameData, BeatSelectionService beatSelection,
            LevelEditor levelEditor, BeatWindowView window, ILocalizedText text, VisualElement root)
            : base(root)
        {
            _gameData = gameData;
            _beatSelection = beatSelection;
            _levelEditor = levelEditor;
            _window = window;

            _core = Root.Q<VisualElement>("inspector-beat-core");
            _placeholder = Root.Q<Label>("inspector-beat-placeholder");
            _brief = new BriefInfoView(Root, text);
            _open = Root.Q<Button>("inspector-beat-open");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _open.SubscribeCallback<ClickEvent>(_ => _window.Open()).AddTo(_disposables);

            _beatSelection.OnChanged.Subscribe(_ => Rebind()).AddTo(_disposables);
            _levelEditor.AnyApplied.Subscribe(_ => Refresh()).AddTo(_disposables);

            Rebind();
        }

        protected override void DisposeImpl()
        {
            _brief.Dispose();
            _disposables.Dispose();
            base.DisposeImpl();
        }

        // Exactly one segment is described even when several are selected: the line names one
        // segment's tempo and phase, and there is no honest way to average them.
        private void Rebind()
        {
            _boundStartFrame = FrameRules.NoFrame;
            foreach (var startFrame in _beatSelection.SelectedStartFrames)
            {
                _boundStartFrame = startFrame;
                break;
            }

            Refresh();
        }

        private bool TryGetBound(out BeatSegment segment)
        {
            segment = null;
            if (_boundStartFrame == FrameRules.NoFrame || !_gameData.ValidLevel) return false;

            return BeatSegmentUtils.TryFind(_gameData.Level.Game.Events.Beats, _boundStartFrame, out segment);
        }

        private void Refresh()
        {
            var bound = TryGetBound(out var segment);

            _core.style.display = bound ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = bound ? DisplayStyle.None : DisplayStyle.Flex;

            if (!bound)
            {
                _brief.Clear();
                return;
            }

            // Overlap is a GRAPH invariant (GraphRule.BeatSegmentsOverlap) and carries no repair -
            // which of two segments should move is the author's call. Saying it here is what makes
            // the finding reachable without opening the Rules tab.
            _brief.Set(BriefInfoFormatter.ForBeat(segment, OverlapsNeighbour(segment)));
        }

        private bool OverlapsNeighbour(BeatSegment segment)
        {
            var segments = _gameData.Level.Game.Events.Beats;
            var index = BeatSegmentUtils.FindIndexByStart(segments, segment.Span.StartFrame);
            return BeatSegmentUtils.OverlapsAny(segments, segment.Span, index);
        }
    }
}
