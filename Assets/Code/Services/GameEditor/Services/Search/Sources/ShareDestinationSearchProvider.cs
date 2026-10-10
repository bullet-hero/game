using System.Collections.Generic;
using System.Threading;
using BH.Services.GameEditor.Services.Share;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Views;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services.Search.Sources
{
    // The share destinations as a picker domain. What it lists depends on the SUBJECT and the index caches a
    // domain, so the share view sets Subject and invalidates before every opening. The payload is the
    // registry position; no palette mask.

    /// <summary> The ways to share the current subject, for the destination picker. </summary>
    public sealed class ShareDestinationSearchProvider : BaseSearchProvider
    {
        private readonly ShareDestinationRegistry _registry;

        public ShareDestinationSearchProvider(ShareDestinationRegistry registry) => _registry = registry;

        /// <summary> What is being shared; set before the picker opens. </summary>
        public ShareSubject Subject { get; set; }

        public override SearchDomain Domain => SearchDomain.ShareDestination;
        public override string PickerTitleKey => "editor_share_pick-title";
        public override string ActionLabelKey => "editor_search-action_select";
        public override SearchCellLayout Layout => SearchCellLayout.List;

        // One tier, so the picker shows no origin chips and no badge.
        public override SearchOriginMask OfferedOrigins => SearchOriginMask.Game;

        public override UniTask CollectAsync(List<SearchEntry> output, CancellationToken token)
        {
            if (Subject == null) return Completed;

            var order = 0;
            foreach (var destination in _registry.For(Subject))
            {
                output.Add(SearchEntry.Of(Domain, SearchPayload.FromInt(_registry.IndexOf(destination)),
                    Text.Get(destination.NameKey), Text.Get(destination.DescriptionKey), order: order++,
                    origin: SearchOrigin.Game));
            }

            return Completed;
        }

        public override void Activate(in SearchEntry entry)
        {
        }
    }
}
