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
    // The one path from a key NAME to localized text in C# (UXML binds by id; code-built text cannot).
    // Nothing is cached: LanguageChanged tells whoever already put text on screen to re-resolve.

    /// <summary> Resolves localization keys against the project's one string table. </summary>
    public class LocalizationTextService : ILocalizedText, IDisposable
    {
        // Addressed by Guid, never by the "GUID:" string: that converts to a collection NAME and every key
        // returns null. Assets/Addressables/AGENTS.md.
        public const string TableGuid = "e8e08775e57045841a1ff26de2b75100";

        private static readonly TableReference Table = new Guid(TableGuid);

        // A hovered button asks repeatedly, so a missing key must warn once and then stay quiet.
        private readonly HashSet<string> _reportedMissing = new();

        private readonly Subject<Unit> _languageChanged = new();

        // The build's own answers come first, for keys a spec names: the table ships whole to every build.
        private readonly BuildSpecService _build;

        // The English table is the one synchronous load (TryGetTemplate): UserLogger writes English whatever
        // the player reads. The async load needs Unity.ResourceManager, which this assembly lacks.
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

            // An unselected locale may be unloaded: a null Entry is a miss, never a wait on a handle.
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

            // Both kinds of entry substitute here: a Smart entry without its arguments formats every
            // placeholder into nothing, and a plain entry is String.Format'ed from its raw value.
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

        // Pushed, not observed: the moment both halves agree is the end of SettingsApplier.UpdateLanguage,
        // not SelectedLocaleChanged, which fires while level text is still on the previous language.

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

            // GetTableEntry, not GetLocalizedString: the only call that can say "no such entry", and it is
            // synchronous (no Unity.ResourceManager reference needed).
            var result = LocalizationSettings.StringDatabase.GetTableEntry(Table, key);
            if (result.Entry == null)
            {
                ReportMissing(key);
                return false;
            }

            entry = result.Entry;
            return true;
        }

        // Says which empty it is: an absent key is an authoring mistake, a table that did not load fails
        // EVERY key and is an Addressables problem.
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
