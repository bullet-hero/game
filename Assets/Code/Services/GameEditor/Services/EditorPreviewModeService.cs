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
    // "SHOW ME THE LEVEL", and the whole design follows from it being a question the author asks for
    // a second rather than a mode they enter. It is HELD: nothing has to be switched back, so
    // nothing can be left switched off by accident, and there is no toolbar button, no command and
    // no setting - a mode with a way in has to have a way out, and both of them are surface the
    // editor does not need for this.
    //
    // TWO HALVES, HIDDEN TWO DIFFERENT WAYS, because they are not the same kind of thing:
    //
    // - The UI is a texture composited over the finished frame, so it is hidden by not compositing
    //   it (OverlayUICompositeFeature.Suppressed). The tree keeps its layout, its scroll offsets and
    //   its focus, which is what makes releasing the key instantaneous and lossless.
    // - The overlays are real inframe objects in LevelState, so they are hidden by ceasing to exist -
    //   BaseInframeService.Hidden, which every editor overlay below answers off this service. There
    //   is no drawn flag on an inframe object to clear, and the services already tear themselves
    //   down and rebuild when their own mode is switched off.
    //
    // WHAT STAYS: the level, the letterbox bars, the avatar and the CAMERA BOUNDS. The avatar is not
    // an overlay at all - it is what the author is previewing WITH, and it is drawn by
    // BaseAvatarService rather than by anything here. InframeCameraRectService is an overlay and
    // still stays, because it answers the question a preview asks: which part of the level is on
    // screen. A preview with no edge to judge the frame against is a worse picture, not a cleaner
    // one. EditorCameraService is a BaseInframeService too and does not opt in for a harder reason:
    // destroying the camera's own inframe object for the duration of a keypress would move the very
    // view being previewed.
    //
    // THE KEY IS BARE, so it must not fire into a text field. A polled shortcut has no focus scope
    // (see ShortcutId's note on the arrow family), so the guard is here - the same UIFocusUtils check
    // MultiSelectModeService makes before acting on Escape. Renaming an object to "~" would otherwise
    // strobe the entire interface.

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

        // THE EXPORT'S HOLD IS A SECOND REASON, NOT THE SAME ONE. A video export needs every overlay
        // gone too, but not the UI (its own window is on screen and drawing progress), and it needs
        // the camera bounds gone as well, which the preview deliberately keeps. So it is its own flag,
        // and an overlay answers OverlaysHidden; InframeCameraRectService answers IsExporting alone.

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
