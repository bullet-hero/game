using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.Root.Services
{
    /// <summary>
    /// Device-wide (not per-level) shared library of reusable CompositeColliders, backed by
    /// PersistentData/resources/colliders/&lt;ColliderId&gt;.json|bson - see ThemeLibraryService, same
    /// shape for the Collider side (including the incremental List/EntriesUpdated-per-item design).
    /// </summary>
    public class ColliderLibraryService
    {
        private readonly FileLoaderService _fileLoader;

        private readonly Dictionary<ColliderId, CompositeCollider> _byId = new();
        public IReadOnlyDictionary<ColliderId, CompositeCollider> Colliders => _byId;

        // Exposed as the concrete mutable List (same as LevelsCache.List) so a ListView can bind
        // itemsSource directly to it - UI Toolkit's ListView requires a non-generic IList, which
        // List<T> already implements.
        private readonly List<CompositeCollider> _list = new();
        public List<CompositeCollider> List => _list;

        private readonly Subject<Unit> _entriesUpdated = new();
        public IObservable<Unit> EntriesUpdated => _entriesUpdated;

        public ColliderLibraryService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        public async UniTask Fetch(CancellationToken token = default)
        {
            _byId.Clear();
            _list.Clear();
            _entriesUpdated.OnNext(Unit.Default);

            var directory = PathUtils.GetCollidersDirectoryInfo();
            if (!directory.Exists)
            {
                directory.Create();
                return;
            }

            foreach (var file in directory.EnumerateFiles())
            {
                if (!SerializationTypeExtensions.TryFromFileExtension(file.Extension, out _)) continue;

                var baseFileName = Path.GetFileNameWithoutExtension(file.Name);

                ColliderId colliderId;
                try
                {
                    colliderId = new ColliderId(baseFileName);
                }
                catch (FormatException)
                {
                    BHLogger.LogWarning($"Skipping non-guid collider library file: {file.Name}", null, nameof(ColliderLibraryService));
                    continue;
                }
                // A duplicate id under two extensions (e.g. manually placed by the player) is only
                // ever loaded once per Fetch - SaveCollider itself never lets that happen.
                if (_byId.ContainsKey(colliderId)) continue;

                var (collider, _) = await _fileLoader.LoadEnvelope<CompositeCollider>(directory, baseFileName, token);
                if (collider == null) continue;

                _byId[colliderId] = collider;
                _list.Add(collider);
                _entriesUpdated.OnNext(Unit.Default);
            }
        }

        /// <summary> Writes a collider to the device library. Throws if a file for this ColliderId already exists - no silent overwrite. </summary>
        public async UniTask SaveCollider(CompositeCollider collider, SerializationType format, CancellationToken token = default)
        {
            var directory = PathUtils.GetCollidersDirectoryInfo();
            if (!directory.Exists) directory.Create();

            if (PathUtils.FindDataFile(directory, collider.ColliderId.value.ToString()) != null)
                throw new InvalidOperationException($"A collider library file for {collider.ColliderId} already exists.");

            await _fileLoader.SaveEnvelope(directory, collider.ColliderId.value.ToString(), collider, format, token);

            _byId[collider.ColliderId] = collider;
            _list.Add(collider);
            _entriesUpdated.OnNext(Unit.Default);
        }

        /// <summary> Deletes a collider's file from the device library, if present. No-op if it's already gone. </summary>
        public void DeleteCollider(ColliderId colliderId)
        {
            var directory = PathUtils.GetCollidersDirectoryInfo();
            var resolved = PathUtils.FindDataFile(directory, colliderId.value.ToString());
            resolved?.File.Delete();

            if (_byId.Remove(colliderId, out var collider))
                _list.Remove(collider);
            _entriesUpdated.OnNext(Unit.Default);
        }
    }
}
