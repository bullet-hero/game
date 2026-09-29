using System;
using System.Collections.Generic;

namespace BH.Specifics.Shared.Steam
{
    // TAGS DESCRIBE, KEY-VALUES IDENTIFY. A tag is what the Workshop's own browser filters on, so it
    // names what an item IS ("level", "collection") and, for a collection, which resource families are
    // inside it. A key-value tag is for machines: `bhid` is our own identity of the content (a LevelId
    // or a CollectionId), which is what turns a second publish into an update rather than a duplicate
    // with nothing stored in a file a copy of the level would carry; `mg` is the model generation the
    // content was written at, so a client can tell an item it cannot open before downloading it.
    //
    // THE VOCABULARY IS FIXED HERE AND DECLARED ON THE PARTNER SITE, and the two are edited together:
    // an undeclared tag is still accepted by the API, but only a declared one becomes a web filter.
    //
    // MEDIA IS NOT A WORKSHOP FAMILY. Textures, fonts and audio travel inside a collection as what its
    // prefabs, themes, shapes and effects use, and never as an item of their own: a collection holding
    // nothing but media is refused (WorkshopRequestProblem.MediaOnly), and media gets no tag, since a
    // filter for "audio" would list every collection whose prefab happens to play a sound.

    /// <summary> The Workshop tags and key-value tags of a published item. </summary>
    public static class WorkshopTags
    {
        /// <summary> The tag of a level item. </summary>
        public const string Level = "level";

        /// <summary> The tag of a collection item. </summary>
        public const string Collection = "collection";

        /// <summary> Every resource-family tag a collection may carry, in listing order. Media is not
        /// one of them. </summary>
        public static IReadOnlyList<string> ContentKinds { get; } = new[]
        {
            "prefabs", "themes", "shapes", "effects",
        };

        /// <summary> The key-value key holding our own identity of the content. </summary>
        public const string KeyBhid = "bhid";

        /// <summary> The key-value key holding the model generation the content was written at. </summary>
        public const string KeyGeneration = "mg";

        /// <summary> The key-value key holding what the item is, `level` or `collection`. </summary>
        public const string KeyKind = "kind";

        /// <summary> The tags of an item: its kind, then the families a collection carries, in listing
        /// order. A family this build does not know is dropped rather than invented as a filter. </summary>
        public static List<string> For(bool isCollection, IEnumerable<string> contentKinds)
        {
            var tags = new List<string> { isCollection ? Collection : Level };
            if (!isCollection || contentKinds == null) return tags;

            var present = new HashSet<string>(contentKinds, StringComparer.Ordinal);
            foreach (var kind in ContentKinds)
                if (present.Contains(kind)) tags.Add(kind);
            return tags;
        }

        /// <summary> The key-value tags of an item, in a fixed order. </summary>
        public static List<KeyValuePair<string, string>> KeyValues(bool isCollection, string bhid, int generation)
            => new()
            {
                new(KeyBhid, bhid ?? string.Empty),
                new(KeyGeneration, generation.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new(KeyKind, isCollection ? Collection : Level),
            };
    }
}
