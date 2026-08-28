using System;
using System.Collections.Generic;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Models.Search
{
    // What one "pick a value" modal was opened for. This is the shape nine separate Open(current,
    // onPicked[, allowNone][, title]) overloads collapse into, and the reason a picker can be built on
    // the palette's engine at all.
    //
    // The query carries its own lock (SearchQuery.Locked), which is what keeps a shape picker a shape
    // picker whatever the author types into it - the caller asked for a ShapeId and must not be handed
    // an ObjectId. Everything else here is presentation: what the modal is called, which value it
    // should mark as current, and which extra fixed options this particular caller offers.
    //
    // OnPicked fires AT MOST ONCE, and never on cancel - the same contract every old picker
    // documented, and the reason its callers can commit an operation straight from it.

    /// <summary> One opening of the generic picker. </summary>
    public readonly struct SearchPickerRequest
    {
        public readonly SearchQuery Query;

        /// <summary>The value being edited, marked as current in the results. </summary>
        public readonly SearchPayload Current;

        /// <summary>Header key. Null keeps the provider's own PickerTitleKey.</summary>
        public readonly string TitleKey;

        /// <summary>This caller's own fixed options, on top of the provider's unconditional ones.</summary>
        public readonly IReadOnlyList<SearchFixedOption> ExtraOptions;

        public readonly Action<SearchPayload> OnPicked;

        public SearchPickerRequest(SearchQuery query, SearchPayload current,
            Action<SearchPayload> onPicked, string titleKey = null,
            IReadOnlyList<SearchFixedOption> extraOptions = null)
        {
            Query = query;
            Current = current;
            OnPicked = onPicked;
            TitleKey = titleKey;
            ExtraOptions = extraOptions;
        }

        /// <summary> The common case - one locked domain, a current value, a callback. </summary>
        public static SearchPickerRequest For(SearchDomain domain, SearchPayload current,
            Action<SearchPayload> onPicked, string titleKey = null,
            IReadOnlyList<SearchFixedOption> extraOptions = null)
            => new(SearchQuery.Locked(domain), current, onPicked, titleKey, extraOptions);
    }
}
