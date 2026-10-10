using System;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // The Raw tab's session, LevelRulesService's shape (read that first): ReadOnly, Preparing, Editing on a
    // DRAFT. NOTHING HERE VALIDATES: Raw is where deliberately broken data reaches a level to test the editor
    // and runtime. Don't add a check.

    /// <summary> Owns the Raw editing session: the draft, what was changed on it, and the commit. </summary>
    public class RawEditService : IInitializable, IDisposable
    {
        public enum State : byte
        {
            ReadOnly = 0,
            Preparing = 1,
            Editing = 2,
        }

        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly UserLogger _logger;

        private readonly RawTouchedPaths _touched = new();
        private readonly Subject<Unit> _changed = new();
        private readonly CompositeDisposable _disposables = new();

        private Level _draftLevel;
        private LevelMeta _draftMeta;

        // Set while Preparing when the live level moves under the copy being taken - the copy is
        // thrown away and retaken, because a draft born already stale would commit edits against a
        // level nobody saw.
        private bool _draftStale;

        public State CurrentState { get; private set; } = State.ReadOnly;

        // Bumped by every operation landing on the level and nothing else: the tree holds live references,
        // and an undo can leave a node addressing a gone key. A field edit inside the session does not bump
        // it (the tree would collapse every value).
        public int ModelVersion { get; private set; }

        public RawTouchedPaths Touched => _touched;
        public bool HasChanges => _touched.HasChanges;
        public IObservable<Unit> Changed => _changed;

        /// <summary> The model the tree reads: the draft while editing, the live level otherwise. </summary>
        public Level Model => CurrentState == State.Editing ? _draftLevel
            : _gameData.ValidLevel ? _gameData.Level : null;

        public LevelMeta Meta => CurrentState == State.Editing ? _draftMeta
            : _gameData.MetaInfo.IsValid() ? _gameData.MetaInfo.Meta : null;

        // Prefab Mode blocks editing (LevelRulesService's reason): a commit replaces Resources wholesale
        // under ActiveObjectScope. Read off GameData, not PrefabModeService: injecting it closes a VContainer
        // cycle through EditorPanelsService.

        /// <summary> Whether a session can be started at all. </summary>
        public bool CanEdit => _gameData.ValidLevel && _gameData.MetaInfo.IsValid()
                                                    && _gameData.ActivePrefabId == null;

        public RawEditService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            UserLogger logger)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _logger = logger;
        }

        public void Initialize()
        {
            _levelEditor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
            _changed.Dispose();
        }

        /// <summary> Takes the draft off the main thread and enters Edit Mode. The model is plain
        /// managed data (the SDK assembly is built with noEngineReferences), so copying it on a pool
        /// thread touches nothing Unity owns. </summary>
        public async UniTask EnterAsync(CancellationToken token)
        {
            if (CurrentState != State.ReadOnly) return;
            if (!CanEdit) return;

            CurrentState = State.Preparing;
            _touched.Clear();
            _changed.OnNext(Unit.Default);

            try
            {
                while (true)
                {
                    _draftStale = false;
                    var level = _gameData.Level;
                    var meta = _gameData.MetaInfo.Meta;

                    Level copiedLevel = null;
                    LevelMeta copiedMeta = null;
                    await UniTask.RunOnThreadPool(() =>
                    {
                        copiedLevel = level.Copy();
                        copiedMeta = meta.Copy();
                    }, cancellationToken: token);

                    if (!CanEdit)
                    {
                        Reset();
                        return;
                    }
                    if (_draftStale) continue;

                    _draftLevel = copiedLevel;
                    _draftMeta = copiedMeta;
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                Reset();
                return;
            }

            CurrentState = State.Editing;
            _changed.OnNext(Unit.Default);
        }

        public void MarkTouched(string path)
        {
            if (CurrentState != State.Editing) return;
            _touched.Mark(path);
            _changed.OnNext(Unit.Default);
        }

        public void Apply()
        {
            if (CurrentState != State.Editing) return;
            if (!HasChanges) return;

            if (!_gameData.ValidLevel || !_gameData.MetaInfo.IsValid())
            {
                _logger.WarnKey("editor_raw_level-gone");
                Reset();
                return;
            }

            var beforeLevel = _gameData.Level.Copy();
            var beforeMeta = _gameData.MetaInfo.Meta.Copy();
            var afterLevel = _draftLevel;
            var afterMeta = _draftMeta;
            var count = _touched.Count;

            var operation = _operationPool.Get<OpLevelRawEdit>();
            operation.Init(beforeLevel, afterLevel, beforeMeta, afterMeta);
            _levelEditor.Execute(operation, _gameData);

            ReportResourceDrift(beforeLevel, afterLevel);
            _logger.InfoKey("editor_raw_applied", count);

            Reset();
        }

        public void Discard()
        {
            if (CurrentState == State.ReadOnly) return;
            Reset();
        }

        private void Reset()
        {
            CurrentState = State.ReadOnly;
            _draftLevel = null;
            _draftMeta = null;
            _draftStale = false;
            _touched.Clear();
            _changed.OnNext(Unit.Default);
        }

        // A fact about the process, not validation: AddLevel does not rebuild RegistryManager
        // (LevelSnapshotOperation).
        private void ReportResourceDrift(Level before, Level after)
        {
            if (SameKeys(before.Resources.Textures, after.Resources.Textures)
                && SameKeys(before.Resources.Fonts, after.Resources.Fonts)
                && SameKeys(before.Resources.Audios, after.Resources.Audios)) return;

            _logger.InfoKey("editor_raw_ids-changed");
        }

        private static bool SameKeys<TKey, TValue>(Dictionary<TKey, TValue> left, Dictionary<TKey, TValue> right)
        {
            if (left.Count != right.Count) return false;
            foreach (var pair in left)
            {
                if (!right.ContainsKey(pair.Key)) return false;
            }
            return true;
        }

        private void OnOperationApplied(LevelEditorOperation operation)
        {
            ModelVersion++;

            // Our own commit, still mid-Apply - Execute fires this synchronously, and treating it as
            // an external edit would drop the session in the middle of applying it. A later Undo/Redo
            // of that same operation arrives in ReadOnly and is an ordinary model change.
            if (operation is OpLevelRawEdit && CurrentState != State.ReadOnly) return;

            switch (CurrentState)
            {
                case State.Preparing:
                    _draftStale = true;
                    break;
                case State.Editing:
                    _logger.InfoKey("editor_raw_discarded");
                    Reset();
                    break;
                default:
                    _changed.OnNext(Unit.Default); // read-only tree is showing the live model
                    break;
            }
        }
    }
}
