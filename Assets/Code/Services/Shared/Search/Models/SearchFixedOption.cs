namespace BH.Services.Shared.Search.Models
{
    // A choice that is not a search result: always offered, never filtered, never competing for rank.
    // "None", "No Parent", "Prefab Root", "Camera" - answers to the picker's question that do not name
    // anything in a collection.
    //
    // One mechanism replaces three shapes the old pickers each invented separately: Shape, Texture and
    // Audio drew a full-width "None" Button above their grid and hid it unless the caller passed
    // allowNone; Prefab always built a "None" CELL as the grid's first item; Theme built a "Null" cell
    // inside its game-defined section; Parent built three fixed Buttons, two of them mutually exclusive
    // by whether Prefab Mode is open.
    //
    // It carries a PAYLOAD rather than a callback, and that is what keeps one exit path through the
    // picker: choosing a fixed option and choosing a result both end in the same Pick, which hides the
    // modal and then invokes the caller's callback exactly once. An option holding its own delegate
    // would run outside that, and the ordering it skips is load-bearing - the callback commits an
    // operation, which can reopen this very picker.
    //
    // WHICH options a picker offers stays the CALLER's decision, exactly as ShapeSelectorView's own
    // header argued: Null is real authored data for a collider (decoration that is drawn and never hit)
    // and illegal for a field that must reference a resource, and a picker cannot tell those apart. A
    // provider may still contribute its own always-present ones - Prefab's and Theme's were never a
    // caller's choice to begin with.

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