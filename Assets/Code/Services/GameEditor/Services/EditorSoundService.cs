using System;
using BH.GameEditor;
using BH.Services.Shared.Audio;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // THE EDITOR SOUNDS ITS OUTCOMES, NEVER ITS ACTIONS, and that asymmetry with the rest of the
    // game is the whole design rather than a smaller version of it. The global UiSoundRouter is
    // silent for this whole screen (UiSoundScale.Editor): no click, no hover, no open, no close.
    // An author meets a menu button a few times a session and the click is feedback; they meet this
    // screen's toolbar, inspector rows, timeline clips and hierarchy rows for hours, and the same
    // rate of feedback is fatigue. So what is left is the four things an author WANTS to hear
    // without looking: it saved, it refused, it stepped back, it removed something.
    //
    // WHAT IS DELIBERATELY SILENT HERE: clicking objects in the viewport, dragging a gizmo,
    // scrubbing or dragging on any timeline, hierarchy rows, typing into fields, the transport, and
    // beat tapping. The first six are streams of events rather than acts; the transport and the tap
    // would play over the music they exist to work against.
    //
    // ERROR IS NOT IN THIS FILE and that is not an omission: every refusal in this project already
    // goes through UserLogger.WarnKey/ErrorKey, which UiSoundRouter listens to app-wide - so the
    // editor's refusals are audible through the one channel that also covers the menu's. This
    // service would only be a second, partial copy of that list.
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
            // A save, an export and an import all end in one of these three. A QUIET save is the one
            // that must not be heard: an autosave writes the level on a timer, and a confirmation
            // clip every few minutes is a sound the author never asked for and cannot act on - the
            // very fatigue UiSoundScale.Editor exists to avoid. Ctrl+S keeps it.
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

        // THE HISTORY WALK IS THE REASON THIS IS NOT A BARE SUBSCRIPTION. Jumping to a node in the
        // operation tree applies ONE OPERATION PER FRAME (OperationHistoryJumpService), so each of
        // those frames raises UndoApplied - a jump across forty nodes would be forty ticks, i.e. a
        // comb rather than a sound. LevelEditor.IsLocked is exactly the flag that walk sets, so the
        // whole walk passes as silent and only the author's own Ctrl+Z is heard.
        private void PlayStep()
        {
            if (_levelEditor.IsLocked) return;
            Play(UiSound.Tick);
        }

        private void Play(UiSound sound) => _audio.PlayUi(sound);
    }
}