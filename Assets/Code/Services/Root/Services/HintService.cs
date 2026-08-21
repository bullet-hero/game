using System;
using System.Collections.Generic;
using BH.Services.Root.Models;
using BH.Shared.Logging;
using BH.Shared.Utils;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace BH.Services.Root.Services
{
    // Resolves a hint's localization key to the text a hint surface shows. It lives in
    // Services.Root because this is the only layer that already reaches UnityEngine.Localization
    // (SettingsApplier, which mirrors the language into it), it outlives every screen swap, and
    // Menu/Game/GameEditor all reference it. It is also the project's FIRST path from a key NAME to
    // a localized string in C# at all - every other UI string is bound in UXML by numeric entry id,
    // which a hint chosen at runtime cannot be.
    //
    // GetTableEntry, NOT GetLocalizedString, and that is the whole reason this wrapper exists.
    // LocalizedStringDatabase substitutes its NoTranslationFoundMessage for a key it cannot find
    // and NEVER returns null, so a string.IsNullOrEmpty check would happily ship
    // "No translation found for 'hint_...' in ru" to the player as if it were the hint. Only
    // `result.Entry == null` is an honest miss. GetTableEntry is also synchronous and returns a
    // TableEntryResult rather than an AsyncOperationHandle, which is what keeps this compiling
    // without a Unity.ResourceManager reference this assembly deliberately does not have - see
    // SettingsApplier.ApplyUnityLocale for the same call being made about locales.
    //
    // Nothing is cached. A cache keyed by hint key would have to be invalidated whenever
    // SettingsApplier moves SelectedLocale, and the language dropdown sits on the very screen a
    // hint can be open over; resolving per open is one dictionary lookup once the table is warm.
    // The visible consequence is small and worth stating: change language with a hint window open
    // and its text stays in the old language until it is reopened.
    //
    // The service does NOT decide which surface a hint opens in. That is the button's type, carried
    // through HintRequestEvent.Kind - which is what keeps the tooltip and the window two separate
    // implementations rather than one that morphs.

    /// <summary> Turns a hint key into localized text. </summary>
    public class HintService
    {
        // The one string table collection in the project - the same GUID every UXML LocalizedString
        // binding names.
        //
        // IT IS ADDRESSED BY Guid, AND PASSING THE STRING WOULD BE A SILENT BUG. TableReference's
        // implicit conversion FROM STRING takes the whole string as a collection NAME; the "GUID:"
        // prefix that the uxml attribute carries is parsed by TableReferenceFromString, which is
        // internal and reachable only from the serialization path. So handing this the
        // "GUID:e8e0..." form looks right, compiles, and then looks up a collection literally named
        // "GUID:e8e0..." forever - every key resolves to nothing, hint or otherwise. The Guid
        // overload is public and unambiguous, so the id is stored raw and converted once.
        private const string TableGuid = "e8e08775e57045841a1ff26de2b75100";

        private static readonly TableReference Table = new Guid(TableGuid);

        /// <summary> The scope every hint key carries, and what the Guidelines index selects on. </summary>
        public const string HintKeyPrefix = "hint_";

        // A hovered button asks repeatedly, so a missing key must warn once and then stay quiet.
        private readonly HashSet<string> _reportedMissing = new();

        /// <summary> Text for a tooltip hint. False when the key resolves to nothing. </summary>
        public bool TryResolveTooltip(string key, out string body) => TryResolve(key, out body);

        /// <summary> Header and body for a window hint. False when NEITHER half resolves. </summary>
        public bool TryResolveWindow(string key, out string header, out string body)
        {
            var hasHeader = TryResolve(LocalizationKeyFormat.Header(key), out header);
            var hasBody = TryResolve(LocalizationKeyFormat.Body(key), out body);
            return hasHeader || hasBody;
        }

        // The Guidelines index is derived from the TABLE, never from a second list kept in step with
        // it. Every window hint is a key ending in the header suffix, so the table already knows the
        // whole set - and a hint added later shows up in the index by existing, with nobody having
        // to remember to register it anywhere.
        /// <summary> Every window hint, as (base key, area, header), ordered for display. </summary>
        public IReadOnlyList<HintIndexEntry> GetWindowHints()
        {
            var found = new List<HintIndexEntry>();
            if (!LocalizationSettings.HasSettings) return found;

            var table = LocalizationSettings.StringDatabase.GetTable(Table);
            if (table?.SharedData == null) return found;

            foreach (var entry in table.SharedData.Entries)
            {
                var key = entry.Key;
                if (string.IsNullOrEmpty(key)) continue;
                if (!key.StartsWith(HintKeyPrefix)) continue;
                if (!key.EndsWith(LocalizationKeyFormat.HeaderSuffix)) continue;

                var baseKey = key[..^LocalizationKeyFormat.HeaderSuffix.Length];
                if (!TryResolve(key, out var header)) continue;

                found.Add(new HintIndexEntry(baseKey, AreaOf(baseKey), header));
            }

            found.Sort(static (a, b) =>
            {
                var byArea = string.CompareOrdinal(a.Area, b.Area);
                return byArea != 0 ? byArea : string.CompareOrdinal(a.Header, b.Header);
            });
            return found;
        }

        // `hint_<area>_<name>`: the area is what the index groups by, and it is the second segment
        // rather than the first, since the first is always the `hint` scope itself.
        private static string AreaOf(string baseKey)
        {
            var parts = baseKey.Split(LocalizationKeyFormat.SegmentSeparator);
            return parts.Length > 1 ? parts[1] : string.Empty;
        }

        private bool TryResolve(string entryKey, out string text)
        {
            text = null;
            if (string.IsNullOrEmpty(entryKey)) return false;

            // The same guard ApplyUnityLocale uses: without a LocalizationSettings asset there is
            // no database to ask, and asking throws rather than returning nothing.
            if (!LocalizationSettings.HasSettings) return false;

            var result = LocalizationSettings.StringDatabase.GetTableEntry(Table, entryKey);
            if (result.Entry == null)
            {
                ReportMissing(entryKey);
                return false;
            }

            text = result.Entry.GetLocalizedString();
            return !string.IsNullOrEmpty(text);
        }

        // The two ways a hint comes back empty look identical from the outside and are fixed in
        // completely different places, so the message has to say which one happened: a key that is
        // genuinely absent is an authoring mistake, while a table that did not load is a loading or
        // Addressables problem in which EVERY key fails, hint or not. Reporting both as
        // "no entry for X" once sent a whole session looking for the wrong thing.
        private void ReportMissing(string entryKey)
        {
            if (!_reportedMissing.Add(entryKey)) return;

            if (LocalizationSettings.StringDatabase.GetTable(Table) == null)
            {
                BHLogger.LogWarning<HintService>(
                    $"The '{TableGuid}' string table did not load, so NO key resolves - " +
                    $"'{entryKey}' is a symptom, not the cause.");
                return;
            }

            var suffix = LocalizationKeyFormat.IsValid(entryKey, out var reason) ? string.Empty : $" ({reason})";
            BHLogger.LogWarning<HintService>($"No localization entry for '{entryKey}'{suffix}");
        }
    }
}
