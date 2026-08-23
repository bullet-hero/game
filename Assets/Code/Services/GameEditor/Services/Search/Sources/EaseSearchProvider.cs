using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Views.Search;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // The one domain whose origin never varies: eases are an SDK enum with a preset asset each, not a
    // resource collection a level can add to, so every entry is game-defined and always will be.
    //
    // Points are looked up by ease rather than carried on the entry, because a SearchEntry holds an id
    // and not a payload of curve data - the alternative is a per-domain entry type, which is exactly
    // what one generic index exists to avoid. The preset list is a couple of dozen items, so the scan
    // costs nothing at the bind rate a list can produce.

    /// <summary> Ease presets, previewed as their own curve. </summary>
    public class EaseSearchProvider : BaseSearchProvider
    {
        private readonly GameResources _gameResources;
        private readonly EditorSettings _editorSettings;
        private readonly SearchNavigationService _navigation;

        public override SearchDomain Domain => SearchDomain.Ease;
        public override string PickerTitleKey => "editor_search-title_ease";
        public override string ActionLabelKey => "editor_search-action_open";
        public override SearchOriginMask OfferedOrigins => SearchOriginMask.Game;

        public EaseSearchProvider(GameResources gameResources, EditorSettings editorSettings,
            SearchNavigationService navigation)
        {
            _gameResources = gameResources;
            _editorSettings = editorSettings;
            _navigation = navigation;
        }

        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            // The preset list's own order is the order an author reads these in - Linear first, the
            // In/Out pair of one curve family together - so it is carried as Order rather than left to
            // fall back to sorting by name, which would interleave the families.
            var order = 0;

            foreach (var preset in _gameResources.EasePresets)
            {
                output.Add(SearchEntry.Of(Domain, SearchPayload.FromInt((int)preset.Ease),
                    preset.Ease.ToString(), order: order++, origin: SearchOrigin.Game));
            }

            return Completed;
        }

        protected override void BindPreview(SearchCell cell, in SearchEntry entry)
        {
            var points = FindPoints(entry.Payload.Int);
            if (points == null)
            {
                cell.Preview.SetEmpty();
                return;
            }

            cell.Preview.SetCanvas(() => new EasePreviewCanvas(_editorSettings),
                canvas => canvas.SetPoints(points));
        }

        private IEnumerable<Vector2> FindPoints(int ease)
        {
            foreach (var preset in _gameResources.EasePresets)
            {
                if ((int)preset.Ease == ease) return preset.Points;
            }
            return null;
        }

        public override void Activate(in SearchEntry entry) => _navigation.GoToResource(SearchDomain.Ease);
    }
}
