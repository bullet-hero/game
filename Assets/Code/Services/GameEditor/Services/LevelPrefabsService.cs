using System;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Serialization.Serializers;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Add/remove/rename a Prefab resource on the currently open level. Same shape as
    /// LevelThemesService - see that class. Unlike Theme/Effect/Collider, Prefab has no
    /// game-defined preset tier (PrefabId's own doc comment: "prefabs are always per-level authored
    /// data"), so AddFromLibrary/ExportToLibrary only ever bridge to the device-wide user library.
    /// A Prefab's actual content (Objects/ObjectIdCounter) is edited through Prefab Mode's own
    /// per-field/per-keyframe operations, not through this service.
    /// </summary>
    public class LevelPrefabsService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PrefabLibraryService _prefabLibrary;

        public LevelPrefabsService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            PrefabLibraryService prefabLibrary)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _prefabLibrary = prefabLibrary;
        }

        /// <summary> Creates a brand new, empty Prefab resource with the given name, returning its freshly allocated id. </summary>
        public PrefabId AddPrefab(string name)
        {
            var prefabId = PrefabId.NewGuid();
            var prefab = new Prefab { PrefabId = prefabId };
            prefab.Root.Name = name;

            var operation = _operationPool.Get<OpLevelAddPrefabResource>();
            operation.Init(prefab);
            _levelEditor.Execute(operation, _gameData);
            return prefabId;
        }
        /// <summary> Adds a prefab that already has its content - an imported one. Unlike
        /// <see cref="AddPrefab(string)"/> it keeps the template's own id, so a re-import of the
        /// same source updates the same prefab instead of piling up copies; an id already present
        /// is refused rather than silently replacing what is there. </summary>
        public void AddPrefab(Prefab prefab)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            if (_gameData.Level.Resources.Prefabs.ContainsKey(prefab.PrefabId))
                throw new InvalidOperationException($"Prefab {prefab.PrefabId} already exists in this level's resources.");

            var operation = _operationPool.Get<OpLevelAddPrefabResource>();
            operation.Init(prefab);
            _levelEditor.Execute(operation, _gameData);
        }

        public void RenamePrefab(PrefabId prefabId, string newName)
        {
            var currentFrameDuration = _gameData.Level.Resources.Prefabs[prefabId].Root.Span.FrameDuration;
            var operation = _operationPool.Get<OpLevelUpdatePrefabResource>();
            operation.Init(prefabId, newName, currentFrameDuration);
            _levelEditor.Execute(operation, _gameData);
        }
        public void SetFrameDuration(PrefabId prefabId, int newFrameDuration)
        {
            var currentName = _gameData.Level.Resources.Prefabs[prefabId].Root.Name;
            var operation = _operationPool.Get<OpLevelUpdatePrefabResource>();
            operation.Init(prefabId, currentName, newFrameDuration);
            _levelEditor.Execute(operation, _gameData);
        }
        public void RemovePrefab(PrefabId prefabId)
        {
            var operation = _operationPool.Get<OpLevelRemovePrefabResource>();
            operation.Init(prefabId);
            _levelEditor.Execute(operation, _gameData);
        }

        /// <summary> Imports a prefab from the device library into the current level, keeping its original PrefabId. Throws if that id is already present in this level's Resources. </summary>
        public void AddFromLibrary(PrefabId prefabId)
        {
            if (_gameData.Level.Resources.Prefabs.ContainsKey(prefabId))
                throw new InvalidOperationException($"Prefab {prefabId} already exists in this level's resources.");
            if (!TryResolveLibraryImport(prefabId, out var prefab, out var errorKey, out _))
                throw new InvalidOperationException(errorKey);

            var operation = _operationPool.Get<OpLevelAddPrefabResource>();
            operation.Init(prefab.Copy());
            _levelEditor.Execute(operation, _gameData);
        }

        // The picker's half of the same import, and the reason it is a separate entry point is the
        // UNDO STEP: choosing a library prefab for a placement is one decision, so the resource
        // arriving and the placement pointing at it must undo together (see SearchOrigin.Library).
        // The browser's AddFromLibrary executes on its own because there is no second half there.

        /// <summary> Stages the import this level needs before it may reference <paramref name="prefabId"/>,
        /// into a group the caller also commits its own edit in. True with nothing staged means the
        /// level can already reference it. </summary>
        public bool TryStageFromLibrary(PrefabId prefabId, GroupBuilder builder,
            out string errorKey, out object[] errorArgs)
        {
            if (!TryResolveLibraryImport(prefabId, out var prefab, out errorKey, out errorArgs))
                return false;
            if (prefab == null) return true;

            builder.Add<OpLevelAddPrefabResource>().Init(prefab.Copy());
            return true;
        }

        // A null prefab with a true result is "nothing to import", not "not found" - the id is
        // already in the level, or is PrefabId.Null, which is a placement referencing no template
        // and ordinary authored data.
        //
        // The count check has no equivalent anywhere else in the editor: LevelRules.MaxPrefabs is
        // declared only as a [RuleCollectionMaxCount] attribute on LevelResources.Prefabs, so it
        // surfaces in the Rules tab AFTER a level is already over it. It is checked here rather than
        // in the operation because refusing is a decision about an author's gesture, and an
        // operation that refuses to apply is one the undo tree still holds a node for.
        // A KEY AND ITS ARGUMENTS, not a sentence: both callers put this on screen through
        // UserLogger, which resolves at render time so the line follows a language change. The one
        // caller that throws instead spells the key into the exception, which is developer-facing
        // and wants the identifier rather than a translation.
        private bool TryResolveLibraryImport(PrefabId prefabId, out Prefab prefab,
            out string errorKey, out object[] errorArgs)
        {
            prefab = null;
            errorKey = null;
            errorArgs = null;

            if (!prefabId.IsEnabled()) return true;
            if (_gameData.Level.Resources.Prefabs.ContainsKey(prefabId)) return true;

            if (!_prefabLibrary.Prefabs.TryGetValue(prefabId, out var source))
            {
                errorKey = "editor_prefabs_library-missing";
                errorArgs = new object[] { prefabId.ToString() };
                return false;
            }
            if (_gameData.Level.Resources.Prefabs.Count >= LevelRules.MaxPrefabs)
            {
                errorKey = "editor_prefabs_limit-reached";
                errorArgs = new object[] { LevelRules.MaxPrefabs };
                return false;
            }

            prefab = source;
            return true;
        }
        /// <summary> Exports a prefab from the current level into the device library. Throws if a library file for its PrefabId already exists. </summary>
        public UniTask ExportToLibrary(PrefabId prefabId, CancellationToken token = default)
        {
            var prefab = _gameData.Level.Resources.Prefabs[prefabId];
            var format = _gameData.Settings.GameEditor.Serialization.ResourcesMode;
            return _prefabLibrary.SavePrefab(prefab.Copy(), format, token);
        }
    }
}
