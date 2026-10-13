using BH.Services.Shared.Store;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Menu.Views
{
    // Asks the store on every menu entry: a first check starts the download, a later one finds it
    // waiting. Null seam (every build without a store integration) leaves the element hidden.

    /// <summary> The main menu's "an update is ready" bar with its restart button. </summary>
    public class UpdateReadyView : View, IInitializable
    {
        private const string VisibleClass = "update-ready--visible";

        private readonly Button _install;
        private bool _disposed;

        public UpdateReadyView(VisualElement root) : base(root)
        {
            _install = Root.Q<Button>("update-ready-install");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            if (_install != null) _install.clicked += Install;
            if (StoreUpdates.Check != null) ShowWhenReady().Forget();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            _disposed = true;
            if (_install != null) _install.clicked -= Install;
        }

        private async UniTaskVoid ShowWhenReady()
        {
            var ready = await StoreUpdates.Check();
            if (ready && !_disposed) Root.AddToClassList(VisibleClass);
        }

        private static void Install() => StoreUpdates.Complete?.Invoke();
    }
}
