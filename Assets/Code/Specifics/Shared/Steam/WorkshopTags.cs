using System;
using System.Collections.Generic;

namespace BH.Specifics.Shared.Steam
{
    // Tags DESCRIBE (the Workshop's own filters), key-values IDENTIFY: `bhid` makes a second publish an
    // update, `mg` lets a client refuse an item before downloading it. The vocabulary is declared on the
    // partner site too - edit together. Media is no family: a media-only collection is refused (MediaOnly).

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
