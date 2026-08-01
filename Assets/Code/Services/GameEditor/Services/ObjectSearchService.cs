using System;
using System.Collections.Generic;
using System.Threading;
using BH.GamePlayer;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    public readonly struct ObjectSearchEntry
    {
        public readonly ObjectId ObjectId;
        public readonly string Name;
        public readonly ObjectType Type;
        public readonly int StartFrame;
        public readonly int EndFrame;

        public ObjectSearchEntry(ObjectId objectId, string name, ObjectType type, int startFrame, int endFrame)
        {
            ObjectId = objectId;
            Name = name;
            Type = type;
            StartFrame = startFrame;
            EndFrame = endFrame;
        }
    }

    /// <summary>
    /// Search over objects in the CURRENTLY ACTIVE object scope (GameData.ActiveObjectScope - a
    /// level's GameLevel by default, or a Prefab template while Prefab Mode is open, see
    /// PrefabModeService). The two scopes search differently, not just over a different dictionary:
    ///
    /// - Level scope: objects present in the CURRENTLY SIMULATED frame
    ///   (LevelPlayer.LevelFrameState.FrameIds - the same "what's actually in-frame right now" set
    ///   InframeSelectionService/SelectionService already read), not every object in the level - this
    ///   existing behavior is unchanged.
    /// - Prefab scope: a template's objects are never simulated at all (see
    ///   BH.Core.Services.PrefabMaterializer's own doc comment - materialization is edit-time only,
    ///   there is no "currently in frame" concept for them), so every object in the template is
    ///   offered unconditionally instead.
    ///
    /// No caching — a single pass is cheap enough to just redo every call.
    ///
    /// Scoped to scene objects for now (SearchObjectsAsync), but meant to grow sideways: add more
    /// SearchX methods here for other searchable things (string/number values inside objects,
    /// presets, etc.) rather than generalizing prematurely — each kind of search tends to need
    /// its own filter/result shape anyway.
    /// </summary>
    public class ObjectSearchService : IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelPlayer _player;

        private CancellationTokenSource _searchCts = new();

        public ObjectSearchService(GameData gameData, LevelPlayer player)
        {
            _gameData = gameData;
            _player = player;
        }
        public void Dispose()
        {
            _searchCts.Cancel();
            _searchCts.Dispose();
        }

        /// <summary>
        /// Objects present in the active scope (see this type's own doc comment for the level-vs-
        /// prefab distinction), optionally filtered by a case-insensitive name substring, and
        /// optionally excluding a subtree (an object id and all of its descendants — e.g. so an
        /// object can't be offered as its own parent, directly or transitively).
        /// Async and supersedes any previous call still in flight — the superseded call's results
        /// are discarded once it resumes (never touches `results`).
        /// </summary>
        public async UniTask SearchObjectsAsync(List<ObjectSearchEntry> results, string filter,
            ObjectId excludeSubtreeRootId = default)
        {
            _searchCts.Cancel();
            _searchCts = new CancellationTokenSource();
            var token = _searchCts.Token;

            await UniTask.Yield(PlayerLoopTiming.Update);
            if (token.IsCancellationRequested) return; // superseded before we even started — discard

            results.Clear();
            var scope = _gameData.ActiveObjectScope;
            if (scope == null) return;

            if (scope == _gameData.Level?.Game)
            {
                if (!_gameData.LevelState.Initialized) return;

                var frameIds = _player.LevelFrameState.FrameIds;
                for (var i = 0; i < frameIds.InstanceCount; i++)
                {
                    var objectId = frameIds.Ids[i];
                    if (!objectId.IsValid()) continue;
                    if (!scope.Objects.TryGetValue(objectId, out var obj)) continue;

                    TryAdd(results, filter, excludeSubtreeRootId, obj);
                }
            }
            else
            {
                // Prefab template scope - no simulated-frame concept, just offer everything.
                foreach (var obj in scope.Objects.Values)
                {
                    if (!obj.ObjectId.IsValid()) continue;
                    TryAdd(results, filter, excludeSubtreeRootId, obj);
                }
            }
        }

        private void TryAdd(List<ObjectSearchEntry> results, string filter, ObjectId excludeSubtreeRootId,
            RectObject obj)
        {
            if (excludeSubtreeRootId != ObjectId.Null
                && IsSameOrDescendant(obj.ObjectId, excludeSubtreeRootId)) return;

            if (!string.IsNullOrEmpty(filter)
                && obj.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) return;

            results.Add(new ObjectSearchEntry(obj.ObjectId, obj.Name, obj.GetModelType(), obj.StartFrame, obj.EndFrame));
        }

        /// <summary>
        /// True if candidateId IS ancestorId, or has ancestorId somewhere above it in the parent
        /// chain — i.e. candidateId is ancestorId itself or one of its descendants. Used to keep
        /// an object from being parented under itself or under one of its own children (a cycle).
        /// Walks the active scope's own ParentObjectId chain directly (not
        /// LevelState.Ids.Id2ParentId) so this works identically for a Prefab template's objects,
        /// which have no LevelState entry at all.
        /// </summary>
        public bool IsSameOrDescendant(ObjectId candidateId, ObjectId ancestorId)
        {
            var scope = _gameData.ActiveObjectScope;
            if (scope == null) return false;

            var currentId = candidateId;
            var guard = scope.Objects.Count + 1; // cycle guard — should never trigger with valid data

            while (currentId.IsValid() && guard-- > 0)
            {
                if (currentId == ancestorId) return true;
                if (!scope.Objects.TryGetValue(currentId, out var obj)) break;
                currentId = obj.ParentObjectId;
            }
            return false;
        }
    }
}
