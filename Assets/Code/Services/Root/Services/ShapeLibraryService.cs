using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Versions;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.Root.Services
{
    /// <summary>
    /// Device-wide (not per-level) shared library of reusable CompositeShapes, backed by
    /// PersistentData/resources/shapes/&lt;ShapeId&gt;.json|bson - see ThemeLibraryService, same
    /// shape for the Shape side (including the incremental List/EntriesUpdated-per-item design).
    /// </summary>
    public class ShapeLibraryService
    {
        private readonly FileLoaderService _fileLoader;

        private readonly Dictionary<ShapeId, CompositeShape> _byId = new();
        public IReadOnlyDictionary<ShapeId, CompositeShape> Shapes => _byId;

        // Exposed as the concrete mutable List (same as LevelsCache.List) so a ListView can bind
        // itemsSource directly to it - UI Toolkit's ListView requires a non-generic IList, which
        // List<T> already implements.
        private readonly List<CompositeShape> _list = new();
        public List<CompositeShape> List => _list;

        private readonly Subject<Unit> _entriesUpdated = new();
        public IObservable<Unit> EntriesUpdated => _entriesUpdated;

        public ShapeLibraryService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        public async UniTask Fetch(CancellationToken token = default)
        {
            _byId.Clear();
            _list.Clear();
            _entriesUpdated.OnNext(Unit.Default);

            var directory = PathUtils.GetShapesDirectoryInfo();
            if (!directory.Exists)
            {
                directory.Create();
                return;
            }

            foreach (var file in directory.EnumerateFiles())
            {
                if (!SerializationTypeExtensions.TryFromFileExtension(file.Extension, out _)) continue;

                var baseFileName = Path.GetFileNameWithoutExtension(file.Name);

                ShapeId shapeId;
                try
                {
                    shapeId = new ShapeId(baseFileName);
                }
                catch (FormatException)
                {
                    BHLogger.LogWarning($"Skipping non-guid shape library file: {file.Name}", null, nameof(ShapeLibraryService));
                    continue;
                }
                // A duplicate id under two extensions (e.g. manually placed by the player) is only
                // ever loaded once per Fetch - SaveShape itself never lets that happen.
                if (_byId.ContainsKey(shapeId)) continue;

                // A NEWER FILE IS LEFT OUT, not listed and not degraded: older and current ones are shown,
                // and one this build cannot read is the player's to update for, not a modal per file.
                CompositeShape shape;
                try
                {
                    (shape, _) = await _fileLoader.LoadEnvelope<CompositeShape>(directory, baseFileName, token);
                }
                catch (NewerGenerationException e)
                {
                    BHLogger.LogWarning($"Skipping {file.Name}: {e.Message}", null, nameof(ShapeLibraryService));
                    continue;
                }
                if (shape == null) continue;

                _byId[shapeId] = shape;
                _list.Add(shape);
                _entriesUpdated.OnNext(Unit.Default);
            }
        }

        /// <summary> Writes a shape to the device library. Throws if a file for this ShapeId already exists - no silent overwrite. </summary>
        public async UniTask SaveShape(CompositeShape shape, SerializationType format, CancellationToken token = default)
        {
            var directory = PathUtils.GetShapesDirectoryInfo();
            if (!directory.Exists) directory.Create();

            if (PathUtils.FindDataFile(directory, shape.ShapeId.value.ToString()) != null)
                throw new InvalidOperationException($"A shape library file for {shape.ShapeId} already exists.");

            await _fileLoader.SaveEnvelope(directory, shape.ShapeId.value.ToString(), shape, format, token);

            _byId[shape.ShapeId] = shape;
            _list.Add(shape);
            _entriesUpdated.OnNext(Unit.Default);
        }

        /// <summary> Deletes a shape's file from the device library, if present. No-op if it's already gone. </summary>
        public void DeleteShape(ShapeId shapeId)
        {
            var directory = PathUtils.GetShapesDirectoryInfo();
            var resolved = PathUtils.FindDataFile(directory, shapeId.value.ToString());
            resolved?.File.Delete();

            if (_byId.Remove(shapeId, out var shape))
                _list.Remove(shape);
            _entriesUpdated.OnNext(Unit.Default);
        }
    }
}
