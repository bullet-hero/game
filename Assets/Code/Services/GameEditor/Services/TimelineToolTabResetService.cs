using System;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // With the setting on (default) the tab arrived at returns to Selection: forgetting Scissors costs an
    // edit, forgetting Selection one press. A service because a tab change belongs to no timeline (a view
    // would run it six times per switch). The setting is read live.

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
