using System;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using BH.Shared.Rendering;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // The held key for "show me the level": no button, no setting. The UI is hidden by not compositing it
    // (OverlayUICompositeFeature.Suppressed), the overlays by ceasing to exist (BaseInframeService.Hidden). A
    // bare key, so UIFocusUtils-guarded. Level, bars, avatar and camera bounds stay.

    /// <summary>
    /// While its key is held, everything the editor draws over the level gets out of the way: the
    /// whole UI, and every inframe overlay but the avatar's.
    /// </summary>
    public class EditorPreviewModeService : IInitializable, ITickable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly ScreenPanel _panel;

        private readonly Subject<bool> _changed = new();

        /// <summary> Whether the preview key is down right now. </summary>
        public bool IsActive { get; private set; }

        /// <summary> Fires whenever <see cref="IsActive"/> changes. </summary>
        public IObservable<bool> Changed => _changed;

        // The export's hold is its own flag: it hides overlays AND the camera bounds but not the UI (its
        // window is drawn). Overlays answer OverlaysHidden; InframeCameraRectService answers IsExporting
        // alone.

        /// <summary> Whether a video export holds the overlays down right now. </summary>
        public bool IsExporting { get; private set; }

        /// <summary> What an editor overlay's <c>Hidden</c> answers: the preview key or an export. </summary>
        public bool OverlaysHidden => IsActive || IsExporting;

        /// <summary> Raised or lowered by the video export session only. </summary>
        public void SetExporting(bool exporting) => IsExporting = exporting;

        public EditorPreviewModeService(KeybindingsService keybindings, ScreenPanel panel)
        {
            _keybindings = keybindings;
            _panel = panel;
        }

        // Nothing to arm: the state is polled, and Tick is the only writer.
        public void Initialize() { }

        public void Tick() => Set(Resolve());

        // RESTORED HERE AND NOWHERE ELSE. The suppression flag is a static on a renderer feature,
        // which outlives this scope by definition - leaving the editor with it set would take the
        // menu's UI down with it, on a screen that has no key to press to get it back.
        public void Dispose()
        {
            IsExporting = false;
            Set(false);
            _changed.Dispose();
        }

        private bool Resolve()
        {
            if (!_keybindings.IsHeld(ShortcutId.EditorPreview)) return false;
            return !UIFocusUtils.IsEditingText(_panel.Root);
        }

        private void Set(bool active)
        {
            if (IsActive == active) return;

            IsActive = active;
            OverlayUICompositeFeature.Suppressed = active;
            _changed.OnNext(active);
        }
    }
}
