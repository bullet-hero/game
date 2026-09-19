using System;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // THE ANSWER TO THE ONE OBJECTION A PER-TAB TOOL HAS, and the reason the tool could be split at
    // all. A tool that lives on a tab is invisible until the author switches to that tab, and then
    // it has changed under the cursor - which is exactly why the mode used to be global. With this
    // on, the tab arrived at is put back on Selection, so a switch always lands on the tool a click
    // means everywhere; with it off the author has explicitly asked for the opposite and each tab
    // keeps what was last chosen on it.
    //
    // ON BY DEFAULT because the cost is asymmetric: forgetting that Selection is active costs one
    // press, while forgetting that Scissors is active costs an edit - the blade acts on the clip
    // under the cursor rather than on the selection, so the first click after a tab switch cuts
    // something.
    //
    // A SERVICE OF ITS OWN, not two lines inside a timeline view, for the reason every other
    // cross-surface rule here is one: the tab change belongs to no single timeline, and a view
    // subscribing to it would run the reset once per view - six times per switch, five of them
    // writing into a slot the author is not looking at. It is also the ONLY place BottomPanelTab
    // and TimelineToolScope are mapped onto each other outside TimelineToolShortcuts, which owns
    // that mapping.
    //
    // It reads the setting live rather than caching it, so flipping the toggle takes effect on the
    // next switch with nothing to keep in step - the same pull every other GameEditorSettings
    // reader here makes.

    /// <summary> Puts a timeline tab back on the Selection tool when it becomes the active one,
    /// while the author's setting asks for it. </summary>
    public class TimelineToolTabResetService : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly EditorPanelsService _panels;
        private readonly TimelineToolModeService _toolMode;

        private readonly CompositeDisposable _disposables = new(2);

        public TimelineToolTabResetService(GameData gameData, EditorPanelsService panels,
            TimelineToolModeService toolMode)
        {
            _gameData = gameData;
            _panels = panels;
            _toolMode = toolMode;
        }

        public void Initialize()
        {
            // Skip(1), because BottomTab is a ReactiveProperty and replays its current value to a
            // fresh subscriber - which is not a tab CHANGE and would reset the tab the editor opened
            // on before the author has touched anything.
            _panels.BottomTab.Skip(1).Subscribe(OnTabChanged).AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();

        private void OnTabChanged(BottomPanelTab tab)
        {
            if (!_gameData.Settings.GameEditor.Timeline.ToolResetOnTabChange) return;

            _toolMode.ResetMode(TimelineToolShortcuts.ScopeOf(tab));
        }
    }
}
