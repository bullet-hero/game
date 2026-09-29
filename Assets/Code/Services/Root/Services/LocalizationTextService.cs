using System;
using System.Collections.Generic;
using BH.Services.Shared.Build;
using BH.Shared.Localization;
using BH.Shared.Logging;
using BH.Shared.Utils;
using UniRx;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace BH.Services.Root.Services
{
    // The one path from a key NAME to localized text in C#. It lives in Services.Root because this
    // is the layer that already reaches UnityEngine.Localization (SettingsApplier mirrors the
    // language into it), it outlives every screen swap, and Menu/Game/GameEditor all reference the
    // interface it implements. HintService was this path for hints alone and is now one caller
    // among many.
    //
    // UXML binds by numeric entry id and needs nothing from here. Everything a screen builds in code
    // does: a generator's NameKey, an operation's OperationNameKey, a validation rule's message, a
    // dropdown whose choices are enum values - none of them can be an id written into markup,
    // because the string chosen is decided at runtime.
    //
    // Nothing is cached. A cache would have to be invalidated on every SelectedLocale move, and a
    // resolve is one dictionary lookup once the table is warm; what changes with a language is
    // instead announced through LanguageChanged, so whoever already PUT text on screen re-resolves
    // it. That announcement is the whole reason this is a service rather than a static helper.

    /// <summary> Resolves localization keys against the project's one string table. </summary>
    public class LocalizationTextService : ILocalizedText, IDisposable
    {
        // The one string table collection in the project - the same GUID every UXML LocalizedString
        // binding names.
        //
        // IT IS ADDRESSED BY Guid, AND PASSING THE STRING WOULD BE A SILENT BUG. TableReference's
        // implicit conversion FROM STRING takes the whole string as a collection NAME; the "GUID:"
        // prefix the uxml attribute carries is parsed by TableReferenceFromString, which is internal
        // and reachable only from the serialization path. So the string form compiles, looks exactly
        // like the markup, and then searches forever for a collection literally named "GUID:e8e0...".
        // Every key returns null - which reads as "the table did not load", because that is what
        // happened. The Guid overload is public and unambiguous.
        public const string TableGuid = "e8e08775e57045841a1ff26de2b75100";

        private static readonly TableReference Table = new Guid(TableGuid);

        // A hovered button asks repeatedly, so a missing key must warn once and then stay quiet.
        private readonly HashSet<string> _reportedMissing = new();

        private readonly Subject<Unit> _languageChanged = new();

        // The build's own answers come FIRST, and only for the handful of keys a spec names. A key
        // that belongs to the BUILD - a store's wording, a line one channel demands - cannot live in
        // the string table and still be kept out of the other builds, since the table is Addressable
        // and ships whole; so it lives in the spec asset and is consulted here, in the one place
        // every code path already goes through.
        private readonly BuildSpecService _build;

        // THE ENGLISH TABLE IS THE ONE EXCEPTION TO "NOTHING HERE WAITS ON A LOAD" (TryGetTemplate).
        // UserLogger writes every line to the Unity console and the log file in English whatever the
        // player reads (UserLogger.Entry.ResolveEnglish), and with another language on screen that
        // table is cold. It is loaded once, synchronously, on the first English miss: one table, once a
        // session, against a log nobody can grep. The async load would need Unity.ResourceManager,
        // which this assembly does not reference. Every other language keeps answering a miss.
        private const string LogLanguage = "en";
        private bool _logLanguageLoaded;

        public LocalizationTextService(BuildSpecService build)
        {
            _build = build;
        }

        private bool TryLoadLogLanguage(string key, UnityEngine.Localization.Locale locale)
        {
            if (_logLanguageLoaded) return false;
            _logLanguageLoaded = true;
            try
            {
                LocalizationSettings.StringDatabase.GetLocalizedString(Table, key, locale);
                return true;
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning<LocalizationTextService>($"The English table did not load: {exception.Message}");
                return false;
            }
        }

        /// <inheritdoc/>
        public IObservable<Unit> LanguageChanged => _languageChanged;

        /// <inheritdoc/>
        public bool TryGet(string key, out string text)
        {
            if (_build != null && _build.TryGetText(key, out text)) return true;

            text = null;
            if (!TryGetEntry(key, out var entry)) return false;

            text = entry.GetLocalizedString();
            return !string.IsNullOrEmpty(text);
        }

        /// <inheritdoc/>
        public bool TryGetTemplate(string key, string languageCode, out string text)
        {
            text = null;
            if (string.IsNullOrEmpty(key)) return false;

            // A build spec's own text has no language dimension - it answers for the build, not for
            // a locale - so it is deliberately NOT consulted here. This member exists for level
            // content, and a level's own strings never come from a spec.
            if (!LocalizationSettings.HasSettings) return false;

            var locale = string.IsNullOrEmpty(languageCode)
                ? LocalizationSettings.SelectedLocale
                : LocalizationSettings.AvailableLocales?.GetLocale(languageCode);
            if (locale == null) return false;

            // Asking for an unselected locale can reach a table that is not loaded. GetTableEntry
            // answers with a null Entry rather than throwing, and that is read as a miss - the
            // caller falls back to the current language, which is always loaded. Nothing here waits
            // on a load: blocking the main thread on an Addressables handle to suffix a name is a
            // trade nobody would make.
            var result = LocalizationSettings.StringDatabase.GetTableEntry(Table, key, locale);
            if (result.Entry == null && languageCode == LogLanguage && TryLoadLogLanguage(key, locale))
                result = LocalizationSettings.StringDatabase.GetTableEntry(Table, key, locale);
            if (result.Entry == null) return false;

            // Value, NOT GetLocalizedString: the entry is Smart, and formatting it with no arguments
            // would empty every placeholder the caller is about to fill.
            text = result.Entry.Value;
            return !string.IsNullOrEmpty(text);
        }

        /// <inheritdoc/>
        public string Get(string key) => TryGet(key, out var text) ? text : key;

        /// <inheritdoc/>
        public string GetOr(string key, string fallback) => TryGet(key, out var text) ? text : fallback;

        /// <inheritdoc/>
        public string Get(string key, params object[] args)
        {
            // An override is plain text, so the arguments are dropped rather than substituted: Smart
            // Format is a property of a table ENTRY, and a spec asset carries none.
            if (_build != null && _build.TryGetText(key, out var overridden)) return overridden;

            if (!TryGetEntry(key, out var entry)) return key;

            // BOTH KINDS OF ENTRY SUBSTITUTE HERE, and that is the one way a caller gets it right. A
            // Smart entry resolved WITHOUT its arguments formats every placeholder into nothing, so
            // the old pattern - string.Format(Get(key), name) - showed `Удалить ""?` and a copy named
            // " (копия)". A plain entry (a CSV import leaves IsSmart false) is String.Format'ed from
            // its raw value instead, and one written with no placeholders comes back unchanged.
            string text;
            if (entry.IsSmart)
                text = entry.GetLocalizedString(args);
            else
            {
                try
                {
                    text = args is { Length: > 0 } ? string.Format(entry.Value, args) : entry.Value;
                }
                catch (FormatException)
                {
                    text = entry.Value;
                }
            }

            return string.IsNullOrEmpty(text) ? key : text;
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> AvailableLanguages
        {
            get
            {
                var found = new List<string>();
                if (!LocalizationSettings.HasSettings) return found;

                var locales = LocalizationSettings.AvailableLocales;
                if (locales?.Locales == null) return found;

                foreach (var locale in locales.Locales)
                    if (locale != null)
                        found.Add(locale.Identifier.Code);

                return found;
            }
        }

        /// <inheritdoc/>
        public string CurrentLanguage
            => LocalizationSettings.HasSettings ? LocalizationSettings.SelectedLocale?.Identifier.Code : null;

        /// <inheritdoc/>
        public IReadOnlyList<string> KeysWithPrefix(string prefix)
        {
            var found = new List<string>();
            if (string.IsNullOrEmpty(prefix)) return found;
            if (!LocalizationSettings.HasSettings) return found;

            var table = LocalizationSettings.StringDatabase.GetTable(Table);
            if (table?.SharedData == null) return found;

            foreach (var entry in table.SharedData.Entries)
            {
                var key = entry.Key;
                if (string.IsNullOrEmpty(key)) continue;
                if (!key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                found.Add(key);
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }

        // Pushed rather than observed: Unity Localization raises SelectedLocaleChanged, but this
        // project's language is owned by Core's LocalizationService and MIRRORED outwards by
        // SettingsApplier.ApplyUnityLocale - so the moment both halves agree is the end of
        // SettingsApplier.UpdateLanguage, not the moment SelectedLocale moved. Announcing on the
        // Unity event would fire while level text was still on the previous language.

        /// <summary> Announces that the language changed. Called by <c>SettingsApplier</c>, which
        /// owns the moment both localization systems agree. </summary>
        public void NotifyLanguageChanged() => _languageChanged.OnNext(Unit.Default);

        public void Dispose() => _languageChanged.Dispose();

        private bool TryGetEntry(string key, out StringTableEntry entry)
        {
            entry = null;
            if (string.IsNullOrEmpty(key)) return false;

            // Without a LocalizationSettings asset there is no database to ask, and asking throws
            // rather than returning nothing - the same guard ApplyUnityLocale makes.
            if (!LocalizationSettings.HasSettings) return false;

            // GetTableEntry, NOT GetLocalizedString: it is the only call that can say "no such
            // entry", and it is synchronous, returning a TableEntryResult rather than an
            // AsyncOperationHandle. That is what keeps this compiling without a reference to
            // Unity.ResourceManager, which this assembly deliberately does not have.
            var result = LocalizationSettings.StringDatabase.GetTableEntry(Table, key);
            if (result.Entry == null)
            {
                ReportMissing(key);
                return false;
            }

            entry = result.Entry;
            return true;
        }

        // The two ways a key comes back empty look identical from the outside and are fixed in
        // completely different places, so the message has to say which one happened: a key that is
        // genuinely absent is an authoring mistake, while a table that did not load is a loading or
        // Addressables problem in which EVERY key fails. Reporting both as "no entry for X" once
        // sent a whole session looking for the wrong thing.
        private void ReportMissing(string key)
        {
            if (!_reportedMissing.Add(key)) return;

            if (LocalizationSettings.StringDatabase.GetTable(Table) == null)
            {
                BHLogger.LogWarning<LocalizationTextService>(
                    $"The '{TableGuid}' string table did not load, so NO key resolves - " +
                    $"'{key}' is a symptom, not the cause.");
                return;
            }

            var suffix = LocalizationKeyFormat.IsValid(key, out var reason) ? string.Empty : $" ({reason})";
            BHLogger.LogWarning<LocalizationTextService>($"No localization entry for '{key}'{suffix}");
        }
    }
}