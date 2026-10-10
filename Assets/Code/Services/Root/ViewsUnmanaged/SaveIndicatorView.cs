using System;
using BH.Core.Services;
using SimpleUITK;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // Shown on every settings.json write that reached the disk (FileLoaderService.SettingsWritten). The fade
    // is the stylesheet's: removing .save-indicator--shown after the hold lets .save-indicator fade; a second
    // write restarts the hold. IInitializable, not adopted (DangerousActionView's reason).

    /// <summary> Flashes the save icon each time the settings file is written. </summary>
    public class SaveIndicatorView : View, IInitializable
    {
        private const string ShownClass = "save-indicator--shown";
        private const long HoldMs = 450;

        private readonly FileLoaderService _fileLoader;
        private IVisualElementScheduledItem _hide;

        public SaveIndicatorView(FileLoaderService fileLoader, VisualElement root) : base(root)
        {
            _fileLoader = fileLoader;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _fileLoader.SettingsWritten += OnWritten;
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _fileLoader.SettingsWritten -= OnWritten;
            _hide?.Pause();
        }

        private void OnWritten()
        {
            Root.AddToClassList(ShownClass);

            _hide?.Pause();
            _hide = Root.schedule.Execute(() => Root.RemoveFromClassList(ShownClass)).StartingIn(HoldMs);
        }
    }
}
