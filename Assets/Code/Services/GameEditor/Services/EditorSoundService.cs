using System;
using BH.GameEditor;
using BH.Services.Shared.Audio;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // The editor sounds its OUTCOMES, never its actions (UiSoundScale.Editor silences the global router
    // here): saved, refused, stepped back, removed. Silent on purpose: streams (clicks, drags, typing), the
    // transport, beat taps. No error clip: UserLogger.WarnKey/ErrorKey already reach UiSoundRouter.
    public sealed class EditorSoundService : IInitializable, IDisposable
    {
        private readonly AppAudioService _audio;
        private readonly EditorService _editor;
        private readonly LevelEditor _levelEditor;
        private readonly PrefabModeService _prefabMode;
        private readonly GizmosModeService _gizmos;

        private readonly CompositeDisposable _disposables = new();

        public EditorSoundService(AppAudioService audio, EditorService editor,
            LevelEditor levelEditor, PrefabModeService prefabMode, GizmosModeService gizmos)
        {
            _audio = audio;
            _editor = editor;
            _levelEditor = levelEditor;
            _prefabMode = prefabMode;
            _gizmos = gizmos;
        }

        public void Initialize()
        {
            // A QUIET save must not be heard: an autosave's clip every few minutes is the fatigue
            // UiSoundScale.Editor avoids.
            _editor.LevelSaved.Where(announced => announced)
                .Subscribe(_ => Play(UiSound.Confirm)).AddTo(_disposables);
            _editor.LevelCreated.Subscribe(_ => Play(UiSound.Confirm)).AddTo(_disposables);

            // Undo and redo are the one thing here that repeats, so they take the quietest clip in
            // the set and the throttle matters more for them than for anything else.
            _levelEditor.UndoApplied.Subscribe(_ => PlayStep()).AddTo(_disposables);
            _levelEditor.RedoApplied.Subscribe(_ => PlayStep()).AddTo(_disposables);

            // Entering or leaving a template, and switching which handle is on the object, are both
            // "the editor is in a different mode now" - the one class of change that is invisible
            // if the author happened to be looking elsewhere on screen.
            _prefabMode.ModeChanged.Subscribe(_ => Play(UiSound.Switch)).AddTo(_disposables);
            _gizmos.OnModeChanged.Subscribe(_ => Play(UiSound.Switch)).AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();

        // Not a bare subscription: a history jump applies ONE operation per frame
        // (OperationHistoryJumpService), a comb of UndoApplied ticks. That walk sets LevelEditor.IsLocked, so
        // only the author's own Ctrl+Z is heard.
        private void PlayStep()
        {
            if (_levelEditor.IsLocked) return;
            Play(UiSound.Tick);
        }

        private void Play(UiSound sound) => _audio.PlayUi(sound);
    }
}