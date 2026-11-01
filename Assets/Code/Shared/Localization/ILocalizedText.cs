using System;
using System.Collections.Generic;
using UniRx;

namespace BH.Shared.Localization
{
    // Lives here because UnityEngine.Localization is referenced by Core and Services.Root alone.
    // TryGet is the primitive: GetLocalizedString cannot report a miss (Assets/Addressables/AGENTS.md).

    /// <summary> Turns a localization key into the text the UI shows. </summary>
    public interface ILocalizedText
    {
        /// <summary> Fires after the language changed, i.e. after every key resolves to something
        /// new. Whoever holds resolved text re-resolves it here. </summary>
        IObservable<Unit> LanguageChanged { get; }

        /// <summary> Text for <paramref name="key"/>. False when the table carries no such entry -
        /// the only honest way to learn that a key is missing. </summary>
        bool TryGet(string key, out string text);

        /// <summary> Text for <paramref name="key"/>, or the key itself when nothing resolves: a miss
        /// stays legible on screen instead of turning into a blank label. </summary>
        string Get(string key);

        /// <summary> Text for <paramref name="key"/>, or <paramref name="fallback"/> when the table
        /// carries no such entry. </summary>
        string GetOr(string key, string fallback);

        /// <summary> Text for <paramref name="key"/> with <paramref name="args"/> substituted into
        /// it. Substitution is Smart Format's, so the entry decides what it names. </summary>
        string Get(string key, params object[] args);

        // One key in a language other than the one on screen; the caller falls back to the current locale
        // when it does not resolve. The entry comes back as authored, placeholders unexpanded - the caller
        // substitutes the arguments. Docs/Issues/LOCALIZATION_HISTORY.md

        /// <summary> The raw entry for <paramref name="key"/> in one language, or in the language on
        /// screen when <paramref name="languageCode"/> is null. False when that language, or that
        /// entry within it, does not resolve. </summary>
        bool TryGetTemplate(string key, string languageCode, out string text);

        /// <summary> Every key in the table starting with <paramref name="prefix"/>, ordered. Lets a
        /// consumer derive an index from the table itself rather than from a second list kept in
        /// step with it. </summary>
        IReadOnlyList<string> KeysWithPrefix(string prefix);

        // What Settings offers must be what the game can resolve, so this asks the table instead of
        // keeping a second list: adding a locale asset is the whole change.

        /// <summary> The language codes the project ships, in the order the locales are declared. </summary>
        IReadOnlyList<string> AvailableLanguages { get; }

        /// <summary> The code of the locale the UI is drawn in right now, one of
        /// <see cref="AvailableLanguages"/>; null before any locale is selected. </summary>
        string CurrentLanguage { get; }
    }
}
