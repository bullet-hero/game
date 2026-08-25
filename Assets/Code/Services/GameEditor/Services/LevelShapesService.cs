using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Serialization.Serializers;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Add/remove/update a CompositeShape on the currently open level. Unlike textures/fonts/audios,
    /// shapes are pure data authored in-editor (see ShapeEditorView) — no file/URI, no async
    /// load/validation step — so this is just operation dispatch + id allocation.
    /// AddFromLibrary/ExportToLibrary are the exception — they bridge to ShapeLibraryService's
    /// device-wide file library (see that class).
    /// </summary>
    public class LevelShapesService
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly RegistryManager _registryManager;
        private readonly ShapeLibraryService _shapeLibrary;

        public LevelShapesService(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            RegistryManager registryManager, ShapeLibraryService shapeLibrary)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _registryManager = registryManager;
            _shapeLibrary = shapeLibrary;
        }

        /// <summary> Creates a brand new shape from the given name/geometry, returning its freshly
        /// allocated id. </summary>
        public ShapeId AddShape(string shapeName, List<Vector2Value> vertices, List<int> indices)
        {
            var shapeId = ShapeId.NewGuid();
            var shape = new CompositeShape(shapeId, shapeName, vertices, indices);

            var operation = _operationPool.Get<OpLevelAddShapeResource>();
            operation.Init(shape, _registryManager);
            _levelEditor.Execute(operation, _gameData);
            return shapeId;
        }
        /// <summary> Replaces an existing shape's name/geometry in place (same id). </summary>
        public void UpdateShape(ShapeId shapeId, string shapeName, List<Vector2Value> vertices, List<int> indices)
        {
            var operation = _operationPool.Get<OpLevelUpdateShapeResource>();
            operation.Init(shapeId, _registryManager, shapeName, vertices, indices);
            _levelEditor.Execute(operation, _gameData);
        }
        public void RemoveShape(ShapeId shapeId)
        {
            var operation = _operationPool.Get<OpLevelRemoveShapeResource>();
            operation.Init(shapeId, _registryManager);
            _levelEditor.Execute(operation, _gameData);
        }

        /// <summary> Imports a shape from the device library into the current level, keeping its
        /// original ShapeId. Throws if that id is already present in this level's Resources. </summary>
        public void AddFromLibrary(ShapeId shapeId)
        {
            if (!_shapeLibrary.Shapes.TryGetValue(shapeId, out var shape))
                throw new InvalidOperationException($"No shape library file found for {shapeId}.");
            if (_gameData.Level.Resources.CompositeShapes.ContainsKey(shapeId))
                throw new InvalidOperationException($"Shape {shapeId} already exists in this level's resources.");

            var operation = _operationPool.Get<OpLevelAddShapeResource>();
            operation.Init(shape.Copy(), _registryManager);
            _levelEditor.Execute(operation, _gameData);
        }
        // The wire format is read here rather than taken as an argument: it is one device-wide
        // preference (GameEditorSettings.Serialization.ResourcesMode), not a per-export decision, so the
        // resource rows that used to carry a dropdown each no longer have one to pass down.

        /// <summary> Exports a shape from the current level into the device library. Throws if a
        /// library file for its ShapeId already exists. </summary>
        public UniTask ExportToLibrary(ShapeId shapeId, CancellationToken token = default)
        {
            var shape = _gameData.Level.Resources.CompositeShapes[shapeId];
            var format = _gameData.Settings.GameEditor.Serialization.ResourcesMode;
            return _shapeLibrary.SaveShape(shape.Copy(), format, token);
        }
    }
}
