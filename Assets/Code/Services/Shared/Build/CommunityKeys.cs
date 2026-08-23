using BH.Shared.Utils;

namespace BH.Services.Shared.Build
{
    // A community link's texts are DERIVED from its id rather than stored beside it, the same shape
    // a generator's hint key has ("hint_" + NameKey). One id is what the asset carries, and the
    // title, the description and the row's own identity cannot then drift apart.
    //
    // The cost is the one every derived key pays: LocalizationKeyAudit scans source TEXT, so a key
    // assembled at runtime is invisible to it and its entries read as orphans in
    // `Audit Orphan Entries`. That report deletes nothing and is explicitly documented as
    // lower-confidence than the missing-entry one, which is why the trade is worth taking here -
    // the alternative is two hand-typed key strings per link inside a `.asset` file, where neither
    // the compiler nor the audit can see them either.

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

        // The separator check is not redundant against the grammar: an underscore inside an id would
        // produce a key with one MORE segment, which the grammar accepts as valid. It would resolve
        // fine and quietly file the link under a domain nobody wrote, so the id is what has to be
        // one segment, not the key that is built from it.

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