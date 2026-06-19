using System;
using System.Threading;
using BH.Services.GameEditor.Views;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using VContainer.Unity;

namespace BH.Services.GameEditor
{
    public class EditorEntryPoint : IAsyncStartable, IDisposable
    {
        private readonly ViewManager _viewManager;

        public EditorEntryPoint(ViewManager viewManager)
        {
            _viewManager = viewManager;
        }

        public UniTask StartAsync(CancellationToken token = new())
        {
            _viewManager.Show<EditorView>();
            _viewManager.Show<EditorSettingsView>();
            return UniTask.CompletedTask;
        }
        public void Dispose()
        {
            // TODO release managed resources here
        }
    }
}