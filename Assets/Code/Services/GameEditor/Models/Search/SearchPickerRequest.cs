using System;
using System.Collections.Generic;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Models.Search
{
    // What one "pick a value" modal was opened for. The query carries its own lock (SearchQuery.Locked), so
    // a shape picker stays one whatever is typed. OnPicked fires AT MOST ONCE and never on cancel, which is
    // why callers commit an operation straight from it.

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

        // A picker that can also MAKE one: a delegate, not a fixed option, since it is not an ANSWER to the
        // picker's question and SearchFixedOption holds no callback. Pick still hides first, invokes once.
        // Offered by the caller, who knows whether the field may mint a new resource.

        /// <summary>Creates a new value and returns it to be picked. Null offers no such button.</summary>
        public readonly Func<SearchPayload> OnCreate;

        /// <summary>Label of the create button. Required whenever <see cref="OnCreate"/> is set.</summary>
        public readonly string CreateLabelKey;

        public SearchPickerRequest(SearchQuery query, SearchPayload current,
            Action<SearchPayload> onPicked, string titleKey = null,
            IReadOnlyList<SearchFixedOption> extraOptions = null,
            Func<SearchPayload> onCreate = null, string createLabelKey = null)
        {
            Query = query;
            Current = current;
            OnPicked = onPicked;
            TitleKey = titleKey;
            ExtraOptions = extraOptions;
            OnCreate = onCreate;
            CreateLabelKey = createLabelKey;
        }

        /// <summary>Whether this opening offers a "create a new one" button.</summary>
        public bool CanCreate => OnCreate != null && !string.IsNullOrEmpty(CreateLabelKey);

        // A LIBRARY ENTRY IS NOT IN THE LEVEL YET, so picking one is only safe where the caller imports
        // it in the same step (LibraryPickStaging). A caller that writes the id straight through - a
        // draft editor, a generator form - passes offerLibrary: false and the tier is never listed.

        /// <summary> The common case - one locked domain, a current value, a callback. </summary>
        public static SearchPickerRequest For(SearchDomain domain, SearchPayload current,
            Action<SearchPayload> onPicked, string titleKey = null,
            IReadOnlyList<SearchFixedOption> extraOptions = null,
            Func<SearchPayload> onCreate = null, string createLabelKey = null, bool offerLibrary = true)
            => new(offerLibrary
                    ? SearchQuery.Locked(domain)
                    : SearchQuery.Locked(domain).WithOrigins(SearchOriginMask.Game | SearchOriginMask.Level),
                current, onPicked, titleKey, extraOptions, onCreate, createLabelKey);
    }
}
