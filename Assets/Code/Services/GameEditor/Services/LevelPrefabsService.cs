using System;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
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
            var prefab = new Prefab { PrefabId = prefabId, Name = name };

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
            var currentFrameDuration = _gameData.Level.Resources.Prefabs[prefabId].FrameDuration;
            var operation = _operationPool.Get<OpLevelUpdatePrefabResource>();
            operation.Init(prefabId, newName, currentFrameDuration);
            _levelEditor.Execute(operation, _gameData);
        }
        public void SetFrameDuration(PrefabId prefabId, int newFrameDuration)
        {
            var currentName = _gameData.Level.Resources.Prefabs[prefabId].Name;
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
            if (!_prefabLibrary.Prefabs.TryGetValue(prefabId, out var prefab))
                throw new InvalidOperationException($"No prefab library file found for {prefabId}.");
            if (_gameData.Level.Resources.Prefabs.ContainsKey(prefabId))
                throw new InvalidOperationException($"Prefab {prefabId} already exists in this level's resources.");

            var operation = _operationPool.Get<OpLevelAddPrefabResource>();
            operation.Init(prefab.Copy());
            _levelEditor.Execute(operation, _gameData);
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
