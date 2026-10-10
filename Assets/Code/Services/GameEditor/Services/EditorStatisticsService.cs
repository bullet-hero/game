using System;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.Services.Root.Services;
using BH.Services.Shared;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // The authoring counterpart of GameStatisticsService, and the ONLY thing an editor session may write (an
    // editor run sets no record: GameStatisticsService.MayRecord). One session per opened level. ONE submit
    // at the end: a write per operation would be a thousand writes an evening.

    /// <summary> Collects what the author did to a level while the editor was open. </summary>
    public class EditorStatisticsService : IInitializable, ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly EditorService _editorService;
        private readonly AutosaveService _autosave;
        private readonly StatisticsService _statistics;

        private readonly CompositeDisposable _disposables = new();

        private float _lastSampleTime;
        private double _seconds;
        private int _saves;
        private int _autosaves;
        private int _operations;

        public EditorStatisticsService(GameData gameData, LevelEditor levelEditor,
            EditorService editorService, AutosaveService autosave, StatisticsService statistics)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _editorService = editorService;
            _autosave = autosave;
            _statistics = statistics;
        }

        public void Initialize()
        {
            _lastSampleTime = Time.realtimeSinceStartup;

            _levelEditor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);
            _editorService.LevelSaved.Subscribe(_ => _saves++).AddTo(_disposables);
            _autosave.Autosaved.Subscribe(_ => _autosaves++).AddTo(_disposables);

            _editorService.LevelCreated
                .Subscribe(_ => _statistics.AddEditorTotal(EditorTotalKind.LevelsCreated))
                .AddTo(_disposables);
            _editorService.LevelDeleted
                .Subscribe(_ => _statistics.AddEditorTotal(EditorTotalKind.LevelsDeleted))
                .AddTo(_disposables);

            // A level opened after another one in the same session closes the first one out, so the
            // time and the counts land on the level they belong to rather than on whichever was open
            // when the screen finally went away.
            _editorService.LevelOpened.Subscribe(_ => Submit()).AddTo(_disposables);
        }

        // Read off the operation itself (every edit flows through one) rather than a counter per panel. The
        // three device-wide counters step as they happen: they belong to no level.
        private void OnOperationApplied(LevelEditorOperation operation)
        {
            _operations++;

            if (operation is ICreateObjectOperation)
            {
                _statistics.AddEditorTotal(EditorTotalKind.ObjectsCreated);
                return;
            }

            if (operation is OpRunGenerator)
            {
                _statistics.AddEditorTotal(EditorTotalKind.GeneratorsRun);
                return;
            }

            // No common base or interface exists for the resource operations, so this matches the
            // namespace they all live in. Deliberately a namespace rather than a list of type names:
            // a resource kind added later lands in the same folder and is counted by existing.
            var type = operation.GetType();
            if (type.Namespace == ResourceOperationsNamespace && type.Name.StartsWith(AddPrefix))
                _statistics.AddEditorTotal(EditorTotalKind.Resources);
        }

        private const string ResourceOperationsNamespace = "BH.GameEditor.Operations.Resources";
        private const string AddPrefix = "OpLevelAdd";

        public void Dispose()
        {
            Submit();
            _disposables.Dispose();
        }

        public void Tick()
        {
            var now = Time.realtimeSinceStartup;
            var delta = now - _lastSampleTime;
            _lastSampleTime = now;

            // A negative or absurd delta is a domain reload or the app waking from the background,
            // and charging it would add hours nobody spent - the same guard the app-wide clock uses.
            if (delta <= 0f || delta > 10f) return;

            _seconds += delta;
        }

        // A session with nothing in it is not written at all: opening the editor and leaving is not
        // a fact worth a file, and a level that has only ever been listed should stay without one.
        private void Submit()
        {
            var hasWork = _seconds >= 1.0 || _saves > 0 || _autosaves > 0 || _operations > 0;
            if (!hasWork) { ResetSession(); return; }

            var meta = _gameData.MetaInfo.Meta;
            if (meta == null || !meta.LevelId.IsEnabled()) { ResetSession(); return; }

            _statistics.SubmitEditorSession(meta.LevelId, meta.LevelName, meta.LevelVersion,
                _seconds, _saves, _autosaves, _operations);

            ResetSession();
        }

        private void ResetSession()
        {
            _seconds = 0.0;
            _saves = 0;
            _autosaves = 0;
            _operations = 0;
            _lastSampleTime = Time.realtimeSinceStartup;
        }
    }
}
