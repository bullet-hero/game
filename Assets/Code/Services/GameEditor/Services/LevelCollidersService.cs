using System;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Serialization.Serializers;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Add/remove/update a CompositeCollider on the currently open level. Unlike
    /// textures/fonts/audios, colliders are pure data authored in-editor (see
    /// CompositeColliderEditorView) — no file/URI, no async load/validation step — so this is
    /// just operation dispatch + id allocation. AddFromLibrary/ExportToLibrary are the exception —
    /// they bridge to ColliderLibraryService's device-wide file library (see that class).
    /// </summary>
    public class LevelCollidersService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly ColliderLibraryService _colliderLibrary;

        public LevelCollidersService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            ColliderLibraryService colliderLibrary)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _colliderLibrary = colliderLibrary;
        }

        /// <summary> Creates a brand new collider from the given name/triangles, returning its freshly allocated id. </summary>
        public ColliderId AddCollider(string colliderName, List<TriangleCollider> triangles)
        {
            var colliderId = ColliderId.NewGuid();
            var collider = new CompositeCollider(colliderId, colliderName, triangles);

            var operation = _operationPool.Get<OpLevelAddColliderResource>();
            operation.Init(collider);
            _levelEditor.Execute(operation, _gameData);
            return colliderId;
        }
        /// <summary> Replaces an existing collider's name/triangles in place (same id). </summary>
        public void UpdateCollider(ColliderId colliderId, string colliderName, List<TriangleCollider> triangles)
        {
            var operation = _operationPool.Get<OpLevelUpdateColliderResource>();
            operation.Init(colliderId, colliderName, triangles);
            _levelEditor.Execute(operation, _gameData);
        }
        public void RemoveCollider(ColliderId colliderId)
        {
            var operation = _operationPool.Get<OpLevelRemoveColliderResource>();
            operation.Init(colliderId);
            _levelEditor.Execute(operation, _gameData);
        }

        /// <summary> Imports a collider from the device library into the current level, keeping its original ColliderId. Throws if that id is already present in this level's Resources. </summary>
        public void AddFromLibrary(ColliderId colliderId)
        {
            if (!_colliderLibrary.Colliders.TryGetValue(colliderId, out var collider))
                throw new InvalidOperationException($"No collider library file found for {colliderId}.");
            if (_gameData.Level.Resources.CompositeShapes.ContainsKey(colliderId))
                throw new InvalidOperationException($"Collider {colliderId} already exists in this level's resources.");

            var operation = _operationPool.Get<OpLevelAddColliderResource>();
            operation.Init(collider.Copy());
            _levelEditor.Execute(operation, _gameData);
        }
        /// <summary> Exports a collider from the current level into the device library. Throws if a library file for its ColliderId already exists. </summary>
        public UniTask ExportToLibrary(ColliderId colliderId, SerializationType format, CancellationToken token = default)
        {
            var collider = _gameData.Level.Resources.CompositeShapes[colliderId];
            return _colliderLibrary.SaveCollider(collider.Copy(), format, token);
        }
    }
}
