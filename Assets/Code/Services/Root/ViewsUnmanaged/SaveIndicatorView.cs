using System;
using BH.Core.Services;
using SimpleUITK;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // SETTINGS ARE WRITTEN WITHOUT A BUTTON - every change goes through a debounce, focus loss and
    // Ctrl+S flush the rest - so nothing on screen used to say that a change had landed. This is that
    // answer and nothing more: the save icon, shown at once and faded out, on every settings.json
    // write and only on one that reached the disk (FileLoaderService.SettingsWritten).
    //
    // THE FADE IS THE STYLESHEET'S, not a tween here. `.save-indicator--shown` carries a zero
    // transition, so the icon appears on the frame of the write; taking the class off after the hold
    // lets `.save-indicator`'s own transition fade it. A second write inside the hold restarts it.
    //
    // It lives in the panel's overlay-host and belongs to no screen, so it is IInitializable rather
    // than adopted - DangerousActionView's reason.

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
