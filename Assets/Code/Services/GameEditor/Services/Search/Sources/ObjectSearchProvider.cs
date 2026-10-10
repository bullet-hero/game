using System.Collections.Generic;
using System.Threading;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using UnityEngine;
using UnityEngine.UIElements;
using Cysharp.Threading.Tasks;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // Offers EVERY object in the active scope, not only the simulated frame (what you search for is usually
    // off screen); InFrame is a per-query tag and SearchQuery.SpanFilter narrows by timeline. Spans are
    // stored AUTHORED (RectObject.Span), never resolved (FrameSpanFitMath): that makes patching sound.

    /// <summary> Objects of the active object scope - a level's own, or a Prefab template's. </summary>
    public class ObjectSearchProvider : BaseSearchProvider, IPatchableSearchSource, ISearchLiveTagSource,
        ISearchScopedFilter
    {
        private readonly GameData _gameData;
        private readonly LevelPlayer _player;
        private readonly EditorSettings _editorSettings;
        private readonly SearchNavigationService _navigation;

        private readonly HashSet<int> _inFrame = new();

        private ObjectId _depthFitRoot;
        private int _depthFitHeight;

        public override SearchDomain Domain => SearchDomain.Object;
        public override string PickerTitleKey => "editor_search-title_object";

        // The only domain that can reach LevelRules.MaxObjects, so the only one that must virtualise.
        public override SearchCellLayout Layout => SearchCellLayout.List;
        public override string ActionLabelKey => "editor_search-action_select";

        public ObjectSearchProvider(GameData gameData, LevelPlayer player, EditorSettings editorSettings,
            SearchNavigationService navigation)
        {
            _gameData = gameData;
            _player = player;
            _editorSettings = editorSettings;
            _navigation = navigation;
        }

        public override async UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            var scope = _gameData.ActiveObjectScope;
            if (scope == null) return;

            var chunk = _editorSettings.Search.IndexChunkSize;
            var sinceYield = 0;

            foreach (var obj in scope.Objects.Values)
            {
                if (token.IsCancellationRequested) return;
                if (!obj.ObjectId.IsValid()) continue;

                output.Add(Build(obj));

                if (++sinceYield < chunk) continue;

                sinceYield = 0;
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }

        public bool TryBuild(ObjectId objectId, out SearchEntry entry)
        {
            var scope = _gameData.ActiveObjectScope;
            if (scope != null && objectId.IsValid() && scope.Objects.TryGetValue(objectId, out var obj))
            {
                entry = Build(obj);
                return true;
            }

            entry = default;
            return false;
        }

        private static SearchEntry Build(RectObject obj)
        {
            var tags = SearchTag.None;
            if (!obj.Active) tags |= SearchTag.Inactive;
            if (obj is PrefabObject) tags |= SearchTag.Placement;

            var type = obj.GetModelType();

            return SearchEntry.OfSpanned(SearchDomain.Object, SearchPayload.Of(obj.ObjectId),
                obj.Name, obj.Span, type.ToString(), tags,
                kind: SearchContentKindExtensions.FromObjectType(type));
        }

        // InFrame is a fact about NOW, answered per query (baking it in would invalidate the index every
        // tick). The set is built ONCE per query: probing FrameIds per entry is a scan per indexed object,
        // which could hang the editor.
        public void PrepareLiveTags()
        {
            _inFrame.Clear();

            if (!_gameData.LevelState.Initialized) return;
            if (_gameData.ActiveObjectScope != _gameData.Level?.Game) return;

            var frameIds = _player.LevelFrameState.FrameIds;
            for (var i = 0; i < frameIds.InstanceCount; i++)
            {
                var objectId = frameIds.Ids[i];
                if (objectId.IsValid()) _inFrame.Add(objectId.value);
            }
        }

        public SearchTag ResolveLiveTags(in SearchEntry entry)
            => _inFrame.Contains(entry.Payload.Int) ? SearchTag.InFrame : SearchTag.None;

        public override void Activate(in SearchEntry entry)
            => _navigation.GoToObject(entry.Payload.AsObjectId(), entry.Span);

        // No badge: the subtitle already carries the type and the id, and there is no second tier an
        // object could belong to - a level ships none of its own.
        public override void BindCell(SearchCell cell, in SearchEntry entry, in SearchMatchRanges ranges)
        {
            cell.SetTitle(entry.Title, ranges);
            cell.SetType(entry.Subtitle); // the object's own type, resolved while collecting
            cell.SetSubtitle(Text.Get("editor_search_object-id", entry.Payload.Int));
            cell.SetBadge(null);
            cell.SetActionLabel(Text.Get(ActionLabelKey));
            cell.Preview.SetImage(TypeLogo(entry));
        }

        private VectorImage TypeLogo(in SearchEntry entry)
        {
            var scope = _gameData.ActiveObjectScope;
            if (scope == null || !scope.Objects.TryGetValue(entry.Payload.AsObjectId(), out var obj))
                return null;

            var logos = _editorSettings.Icons.ObjectTypeLogos;
            var index = (int)FrameHierarchyEntry.ConvertObject(obj.GetModelType());

            return index >= 0 && index < logos.Length ? logos[index] : null;
        }

        // The subtree height is measured ONCE per query (HierarchyMath.GetSubtreeHeight walks the scope); per
        // candidate only the parent's own depth, at most MaxObjectDepth steps.

        /// <summary> Measures the moved subtree a depth-fit query asks about. </summary>
        public void PrepareScopedFilter(in SearchQuery query)
        {
            _depthFitRoot = query.DepthFitRoot;
            if (!_depthFitRoot.IsValid()) return;

            var scope = _gameData.ActiveObjectScope;
            _depthFitHeight = scope == null ? 0 : HierarchyMath.GetSubtreeHeight(scope, _depthFitRoot);
        }

        /// <summary>
        /// Drops the reparented object and its subtree, then every parent too deep for it (MaxObjectDepth).
        /// OpLevelObjectParent refuses both anyway: this is an affordance, not the rule.
        /// </summary>
        public bool Accepts(in SearchEntry entry, in SearchQuery query)
        {
            var candidateId = entry.Payload.AsObjectId();

            if (query.ExcludeSubtreeRoot.IsValid() &&
                IsSameOrDescendant(candidateId, query.ExcludeSubtreeRoot)) return false;

            if (!_depthFitRoot.IsValid()) return true;

            var scope = _gameData.ActiveObjectScope;
            return scope != null && !HierarchyMath.WouldExceedDepth(scope, candidateId, _depthFitHeight);
        }

        /// <summary>
        /// True if candidateId IS ancestorId or has it above it. Walks the active scope's ParentObjectId
        /// chain, so it also works for a template's objects (no LevelState entry).
        /// </summary>
        public bool IsSameOrDescendant(ObjectId candidateId, ObjectId ancestorId)
        {
            var scope = _gameData.ActiveObjectScope;
            if (scope == null) return false;

            var currentId = candidateId;
            var guard = scope.Objects.Count + 1; // cycle guard - should never trigger with valid data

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