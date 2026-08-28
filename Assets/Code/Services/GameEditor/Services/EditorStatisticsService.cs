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
    // HOW MUCH WORK WENT INTO A LEVEL, as opposed to how well it was played. It is the counterpart
    // of Services.Game's GameStatisticsService and deliberately has a much smaller job: there are no
    // runs here and nothing to close, only a session that starts when the editor opens a level and
    // ends when the screen goes away.
    //
    // AND IT IS THE ONLY THING AN EDITOR SESSION MAY WRITE. A run launched from the editor plays a
    // level that exists only in memory and differs from the file on disk, so it sets no record and
    // no best progress - that decision lives in GameStatisticsService.MayRecord. What is honest
    // either way is the time, the saves and the operations, and that is exactly what this collects.
    //
    // ONE SUBMIT AT THE END rather than a write per operation. An edit is a keystroke away from the
    // next one, and marking the file dirty on each of them would put a thousand writes into an
    // evening of work for a number nobody reads until the session is over.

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

        // READ OFF THE OPERATION ITSELF, because every edit already flows through one - a counter
        // wired into each editor panel instead would be a dozen call sites to keep in step, and the
        // ones added later would simply be forgotten.
        //
        // The three device-wide counters are stepped as they happen rather than at the end of the
        // session: they belong to no level, so there is nothing to attribute them to later.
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
