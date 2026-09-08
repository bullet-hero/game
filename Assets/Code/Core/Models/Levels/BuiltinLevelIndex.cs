using System;
using System.Collections.Generic;
using BH.SDK.Serialization.Serializers;
using BH.Shared.Logging;
using Newtonsoft.Json;

namespace BH.Core.Models.Levels
{
    // THE CATALOGUE OF LEVELS THE GAME SHIPS, and it is a catalogue rather than an optimisation.
    // StreamingAssets on Android is a set of zip entries inside the APK: Directory.GetFiles throws
    // there and File.Exists answers false for files that load perfectly well over UnityWebRequest.
    // Measured on a clean release install - see docs/issues/BUILTIN_LEVELS_HISTORY.md. So without a
    // shipped list, not one builtin level is discoverable at all.
    //
    // IT ALSO CARRIES EACH LEVEL'S DOCUMENT FORMATS, and that is the second thing it exists for:
    // PathUtils.FindDataFile learns whether a level is .json or .blob by probing both with
    // File.Exists, which cannot work here. Stating the formats removes the probe rather than porting
    // it - the alternative was a wasted request per level to find out which of the two is present.
    //
    // TWO formats, not one: LevelMetaInfo has always distinguished MetaFormat from LevelFormat, and
    // a level whose metadata.json sits beside a level.blob is ordinary authored data.
    //
    // The formats are STRINGS on the wire, not the enum's numbers. This file is written by a baker
    // and read by a person; "json" survives a renumbering of SerializationType and reads correctly
    // in a diff, which an integer does neither of.

    /// <summary> What Assets/StreamingAssets/levels/index.json holds. </summary>
    public class BuiltinLevelIndex
    {
        [JsonProperty("levels")]
        public List<BuiltinLevelEntry> Levels { get; set; } = new();

        // READ PLAINLY, NOT THROUGH SerializationService. That path is for VERSIONED documents and
        // refuses a type with no [ModelGeneration] attribute outright - which this deliberately has
        // none of: an envelope would wrap the catalogue in {"version":...,"value":...}, and this is
        // a file a baker writes and a person reads in a diff. Parsing lives here rather than in the
        // source so it can be tested without an assembly reference to the json library.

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
