using System;
using System.Collections.Generic;
using UniRx;

namespace BH.Services.Shared.Localization
{
    // The contract lives here rather than beside its implementation because of an assembly fact:
    // UnityEngine.Localization is referenced by Core and Services.Root ALONE, and no screen assembly
    // (Services.Menu/Game/GameEditor, or this one) sees it. A screen that needs a string from code
    // asks for this instead, so Unity Localization stays behind one implementation in the root scope
    // rather than spreading across every layer that happens to draw text.
    //
    // TryGet is the primitive everything else is built on, because GetLocalizedString CANNOT report
    // a miss: LocalizedStringDatabase substitutes its NoTranslationFoundMessage for an absent key
    // and never returns null, so a caller testing for an empty string ships
    // "No translation found for '...'" to the player as if it were the text. The only honest check
    // is GetTableEntry(...).Entry == null, and it is made in exactly one place.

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

        /// <summary> Every key in the table starting with <paramref name="prefix"/>, ordered. Lets a
        /// consumer derive an index from the table itself rather than from a second list kept in
        /// step with it. </summary>
        IReadOnlyList<string> KeysWithPrefix(string prefix);

        // What the Settings screen offers has to be what the game can actually resolve. It used to
        // be a hardcoded list of fourteen BCP-47 codes against two shipped locales, so twelve of the
        // choices were a language the player could pick and never see. Asking the table removes the
        // second list entirely - adding a locale asset is the whole change.

        /// <summary> The language codes the project ships, in the order the locales are declared. </summary>
        IReadOnlyList<string> AvailableLanguages { get; }
    }
}