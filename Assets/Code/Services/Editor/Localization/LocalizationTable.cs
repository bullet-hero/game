using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace BH.Services.Editor.Localization
{
    // Every localization tool here goes through this one accessor rather than reaching for
    // LocalizationEditorSettings itself, for the same reason LocalizationTextService is the only
    // runtime path: the collection is addressed ONCE, so a tool cannot quietly operate on a
    // different one, and the "no collection" case is reported in words instead of throwing a null
    // reference somewhere deeper.
    //
    // Entries are created here and NEVER deleted. The collection has RemoveMissingPulledKeys = true,
    // so the Google sheet is what deletes entries during a pull - a tool that also deleted would
    // make a half-finished sheet and a half-finished scan indistinguishable, and both destructive.

    /// <summary> The project's one string table collection, and the writes tools make to it. </summary>
    public static class LocalizationTable
    {
        public const string CollectionName = "Strings";

        /// <summary> The collection, or null with an error already logged. </summary>
        public static StringTableCollection Find()
        {
            foreach (var collection in LocalizationEditorSettings.GetStringTableCollections())
                if (collection.TableCollectionName == CollectionName)
                    return collection;

            Debug.LogError($"[Localization] No string table collection named '{CollectionName}'.");
            return null;
        }

        /// <summary> Every key the collection carries, for set arithmetic against a scan. </summary>
        public static HashSet<string> Keys(StringTableCollection collection)
        {
            var keys = new HashSet<string>();
            foreach (var entry in collection.SharedData.Entries)
                if (!string.IsNullOrEmpty(entry.Key))
                    keys.Add(entry.Key);
            return keys;
        }

        /// <summary> One locale's table, or null when the collection does not ship that locale. </summary>
        public static StringTable GetTable(StringTableCollection collection, string localeCode)
        {
            foreach (var table in collection.StringTables)
                if (table != null && table.LocaleIdentifier.Code == localeCode)
                    return table;
            return null;
        }

        /// <summary> The entry for <paramref name="key"/>, adding it when it is new. Returns its
        /// numeric id, which is what a UXML binding names. </summary>
        public static long GetOrAddEntry(StringTableCollection collection, string key)
        {
            var shared = collection.SharedData;
            var entry = shared.GetEntry(key) ?? shared.AddKey(key);
            return entry.Id;
        }

        /// <summary> Writes <paramref name="value"/> into one locale, leaving the others alone.
        /// Existing text is never overwritten - a harvest fills blanks, it does not re-translate. </summary>
        public static void SetValueIfEmpty(StringTableCollection collection, long entryId,
            string localeCode, string value)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != localeCode) continue;

                var entry = table.GetEntry(entryId) ?? table.AddEntry(entryId, value);
                if (string.IsNullOrEmpty(entry.Value)) entry.Value = value;

                // Smart Format is opt-in per entry and off by default, so text carrying a
                // placeholder would otherwise reach the screen with the braces still in it.
                if (value != null && value.Contains('{') && value.Contains('}')) entry.IsSmart = true;
                return;
            }
        }

        // The authored counterpart of SetValueIfEmpty, and the reason both exist: a DERIVED English
        // value is a placeholder and must lose to a written one, while a TRANSLATION must never be
        // overwritten by either. So this writes one locale unconditionally and is called only for a
        // key whose text a human actually wrote.

        /// <summary> Writes <paramref name="value"/> into one locale, replacing what is there. </summary>
        public static void SetValue(StringTableCollection collection, long entryId,
            string localeCode, string value)
        {
            foreach (var table in collection.StringTables)
            {
                if (table.LocaleIdentifier.Code != localeCode) continue;

                var entry = table.GetEntry(entryId) ?? table.AddEntry(entryId, value);
                entry.Value = value;
                if (value != null && value.Contains('{') && value.Contains('}')) entry.IsSmart = true;
                return;
            }
        }

        /// <summary> Marks every table in the collection dirty and saves. Call once per tool run,
        /// not per entry. </summary>
        public static void Save(StringTableCollection collection)
        {
            EditorUtility.SetDirty(collection.SharedData);
            foreach (var table in collection.StringTables)
                if (table != null)
                    EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
        }
    }
}