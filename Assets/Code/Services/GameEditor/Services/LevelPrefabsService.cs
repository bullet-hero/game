using System;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Utils;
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
    /// data"), so the library is its only bridge to reuse across levels (StageFromLibraryAsync / ExportToLibrary).
    /// A Prefab's actual content (Objects/ObjectIdCounter) is edited through Prefab Mode's own
    /// per-field/per-keyframe operations, not through this service.
    /// </summary>
    public class LevelPrefabsService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PrefabLibraryService _prefabLibrary;
        private readonly CollectionImportService _importer;
        private readonly UserLogger _logger;

        public LevelPrefabsService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            PrefabLibraryService prefabLibrary, CollectionImportService importer, UserLogger logger)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _prefabLibrary = prefabLibrary;
            _importer = importer;
            _logger = logger;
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

        // THE PICKER'S IMPORT, and the reason it is staged rather than executed is the UNDO STEP:
        // choosing a library prefab for a placement is one decision, so the resource arriving - with
        // everything it needs, through CollectionImportService - and the placement pointing at it must
        // undo together (see SearchOrigin.Library).
        //
        // IT ANSWERS WITH AN ID, because the id can change on the way in: an author who answers a
        // conflict with "import as a copy" gets the template under a fresh guid, and the placement has
        // to point at THAT. Null means nothing may be assigned - not in the library, the author
        // cancelled, or a file could not be brought in; each is reported where it happened.

        /// <summary> Stages what the level needs before it may reference <paramref name="prefabId"/>,
        /// into a group the caller commits its own edit in. The id to assign, or null. </summary>
        public async UniTask<PrefabId?> StageFromLibraryAsync(PrefabId prefabId, GroupBuilder builder,
            CancellationToken token = default)
        {
            // Null is a placement referencing no template, and an id the level holds needs nothing.
            if (!prefabId.IsEnabled()) return prefabId;
            if (_gameData.Level.Resources.Prefabs.ContainsKey(prefabId)) return prefabId;

            var entry = _prefabLibrary.Find(prefabId);
            if (entry == null)
            {
                _logger.ErrorKey("editor_prefabs_library-missing", prefabId.ToString());
                return null;
            }

            var source = entry.Collection?.Content ?? CollectionImportService.FromLibrary(entry.Model);
            var reference = ResourceRef.Of(prefabId);
            var staged = await _importer.StageAsync(source, new[] { reference }, builder, token);
            if (staged == null) return null;

            return staged.Remap.Map(reference).AsPrefab;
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
