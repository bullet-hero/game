using System;
using System.Collections.Generic;
using BH.SDK.Serialization.Serializers;
using BH.Shared.Logging;
using Newtonsoft.Json;

namespace BH.Core.Models.Levels
{
    // The catalogue of shipped levels (StreamingAssets on Android is zip entries: no listing, File.Exists
    // lies). Formats are STRINGS on the wire so a diff reads. Docs/Architecture/LEVEL_BROWSER.md, "Level
    // sources"

    /// <summary> What Assets/StreamingAssets/levels/index.json holds. </summary>
    public class BuiltinLevelIndex
    {
        [JsonProperty("levels")]
        public List<BuiltinLevelEntry> Levels { get; set; } = new();

        // Read plainly, NOT through SerializationService: that path refuses a type with no [ModelGeneration],
        // and an envelope would wrap a file a baker writes and a person reads in a diff.

        /// <summary> Writes a catalogue the way the baker ships it - indented, since it is read in
        /// diffs. </summary>
        public static string Write(BuiltinLevelIndex index)
            => JsonConvert.SerializeObject(index, Formatting.Indented);

        /// <summary> Reads a catalogue, or null when the text is not one. </summary>
        public static BuiltinLevelIndex Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;

            try
            {
                return JsonConvert.DeserializeObject<BuiltinLevelIndex>(json);
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Can't read the builtin level index ({e.Message})", null,
                    nameof(BuiltinLevelIndex));
                return null;
            }
        }
    }

    /// <summary> One builtin level, as the index names it. </summary>
    public class BuiltinLevelEntry
    {
        /// <summary> Folder name under levels/. A NAME, never a LevelId - a guid is unreadable in a
        /// build, in a report and to a person, and identity already lives in metadata.json. </summary>
        [JsonProperty("slug")]
        public string Slug { get; set; }

        [JsonProperty("meta")]
        public string MetaFormat { get; set; } = "json";

        [JsonProperty("level")]
        public string LevelFormat { get; set; } = "json";

        /// <summary> Whether this entry names a level at all. </summary>
        public bool IsValid() => !string.IsNullOrWhiteSpace(Slug);

        public SerializationType ResolveMetaFormat() => ParseFormat(MetaFormat);
        public SerializationType ResolveLevelFormat() => ParseFormat(LevelFormat);

        // An unknown word is JSON rather than a refusal, for the reason every other degrade in this
        // project takes: a catalogue this build does not fully understand should still list the
        // levels it does, and JSON is what a level written by anything else will be.
        private static SerializationType ParseFormat(string format) => format?.ToLowerInvariant() switch
        {
            "blob" => SerializationType.Blob,
            _ => SerializationType.Json,
        };
    }
}
