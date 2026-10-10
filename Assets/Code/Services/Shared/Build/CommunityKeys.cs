using BH.Shared.Utils;

namespace BH.Services.Shared.Build
{
    // Texts are DERIVED from the id, so title, description and row identity cannot drift apart. The cost:
    // LocalizationKeyAudit scans source text, so these keys read as orphans in `Audit Orphan Entries`.

    /// <summary> The localization keys a community link resolves its texts from. </summary>
    public static class CommunityKeys
    {
        /// <summary> The scope and domain every community link key carries. </summary>
        public const string Prefix = "editor-settings_community_";

        public const string TitleSuffix = "-title";
        public const string DescriptionSuffix = "-description";

        /// <summary> The row's caption - the service or site's own name. </summary>
        public static string Title(string id) => Prefix + id + TitleSuffix;

        /// <summary> The one line under the caption saying what is behind the link. </summary>
        public static string Description(string id) => Prefix + id + DescriptionSuffix;

        // The separator check is not redundant against the grammar: an underscore in an id adds a segment
        // the grammar still accepts, and the link would be filed under a domain nobody wrote.

        /// <summary> True when <paramref name="id"/> produces keys the grammar accepts. An id is a
        /// single kebab-case segment, so this is what an asset is checked against. </summary>
        public static bool IsValidId(string id, out string reason)
        {
            if (!string.IsNullOrEmpty(id) && id.IndexOf(LocalizationKeyFormat.SegmentSeparator) >= 0)
            {
                reason = $"id '{id}' must be a single segment - it carries an underscore";
                return false;
            }

            return LocalizationKeyFormat.IsValid(Title(id), out reason);
        }
    }
}