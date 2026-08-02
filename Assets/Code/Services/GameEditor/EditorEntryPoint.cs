using System;
using System.Threading;
using BH.Services.GameEditor.Views;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using VContainer.Unity;

namespace BH.Services.GameEditor
{
    public class EditorEntryPoint : IAsyncStartable, IDisposable
    {
        private readonly ViewManager _viewManager;
        private readonly GameData _gameData;

        public EditorEntryPoint(ViewManager viewManager, GameData gameData)
        {
            _viewManager = viewManager;
            _gameData = gameData;
        }
        
        public UniTask StartAsync(CancellationToken token = new())
        {
            if (_gameData.IsEditorRoundTrip && _gameData.ValidLevel && _gameData.MetaInfo.IsValid())
            {
                _gameData.ClearPlayerInfo();
                _viewManager.Show<EditorView>();
            }
            else
            {
                _viewManager.Show<EditorView>();
                _viewManager.Show<EditorSettingsView>();
            }
            return UniTask.CompletedTask;
        }
        public void Dispose()
        {

        }
    }
}