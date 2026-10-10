namespace BH.Services.Shared.Search.Models
{
    // A choice that is not a search result ("None", "No Parent", "Camera"): always offered, never ranked.
    // It carries a PAYLOAD, not a callback: choosing one must end in the picker's single Pick, which hides
    // the modal and then calls back once - the callback commits an operation that can reopen the picker.

    /// <summary> A choice offered above the results, filtered by nothing. </summary>
    public readonly struct SearchFixedOption
    {
        public readonly string LabelKey;

        /// <summary>KEY of the secondary line - what picking this option means ("the shape is drawn
        /// unpainted"). A key rather than the text, for the reason <see cref="LabelKey"/> is one: the
        /// picker that draws it is what holds the localization contract.</summary>
        public readonly string SubtitleKey;

        /// <summary>What picking this hands back to the caller.</summary>
        public readonly SearchPayload Payload;

        /// <summary>Whether this is the value the caller is currently editing.</summary>
        public readonly bool IsCurrent;

        /// <summary>Smart Format arguments for <see cref="SubtitleKey"/>, for the one subtitle that
        /// names numbers - a parent option says which frames the object itself covers.</summary>
        public readonly object[] SubtitleArgs;

        public SearchFixedOption(string labelKey, SearchPayload payload, bool isCurrent = false,
            string subtitleKey = null, params object[] subtitleArgs)
        {
            LabelKey = labelKey;
            Payload = payload;
            IsCurrent = isCurrent;
            SubtitleKey = subtitleKey;
            SubtitleArgs = subtitleArgs is { Length: 0 } ? null : subtitleArgs;
        }

        public bool IsValid => !string.IsNullOrEmpty(LabelKey);
    }
}