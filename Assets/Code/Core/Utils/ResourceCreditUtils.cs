using System.Text;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.Shared.Localization;

namespace BH.Core.Utils
{
    // WHICH RESOURCE A LEVEL CARD NAMES, answered from metadata.json ALONE. That constraint is the
    // whole shape of this file: which track is "the music" is a fact of level.json, and presenting a
    // level may never open that file - a browser lists hundreds of them and the meta/level split
    // exists so it can. So the record says it about itself (ResourceMeta.ResourceFeatured) and this
    // picks the one that does.
    //
    // THE SINGLE-AUDIO FALLBACK IS NOT A CONVENIENCE. Every metadata.json written before the flag
    // existed reads it back as false, silently - that is the stated cost of changing the format in
    // place (.claude/rules/sdk-format.md). Without the fallback the feature would be invisible until
    // somebody reopened each level and ticked a box, which for a level that has exactly one audio
    // resource is asking the author to state something the file already says.
    //
    // TWO FEATURED RECORDS IS AUTHORED DATA, NOT AN ERROR. The card has one line, so the first in
    // list order wins, deterministically. There is deliberately no validation rule about it and no
    // repair - GraphIssue carries none by design.

    /// <summary> Picking the resource a level card credits, and writing that credit as one line. </summary>
    public static class ResourceCreditUtils
    {
        /// <summary> Localization key for the word in front of the music credit. </summary>
        public const string MusicRoleKey = "level_credit_music";

        /// <summary>
        /// The audio record this level's card should name: the first featured one, or - when the
        /// level holds exactly one audio record at all - that one. False when there is nothing to
        /// name, which is the ordinary answer for a level with no user-defined audio.
        /// </summary>
        public static bool TryGetFeaturedMusic(LevelMeta meta, out ResourceMeta record)
        {
            record = null;
            if (meta?.ResourcesMeta == null) return false;

            ResourceMeta onlyAudio = null;
            var audioCount = 0;

            foreach (var candidate in meta.ResourcesMeta)
            {
                if (candidate == null || candidate.ResourceType != ResourceType.Audio) continue;

                if (candidate.ResourceFeatured)
                {
                    record = candidate;
                    return true;
                }

                audioCount++;
                onlyAudio = candidate;
            }

            if (audioCount != 1) return false;

            record = onlyAudio;
            return true;
        }

        /// <summary>
        /// The credit as one line - "Music: Title — Author, Author". Empty when the record says
        /// nothing worth reading, and empty is the ANSWER rather than a placeholder: this screen
        /// hides a fact it does not have instead of writing "unknown".
        /// </summary>
        public static string BuildMusicLine(ResourceMeta record, LocalizationService localization,
            ILocalizedText text)
        {
            if (record == null || localization == null || text == null) return string.Empty;

            var title = localization.Resolve(record.ResourceTitle);
            var authors = BuildAuthors(record, localization);

            var hasTitle = !string.IsNullOrWhiteSpace(title);
            var hasAuthors = authors.Length > 0;
            if (!hasTitle && !hasAuthors) return string.Empty;

            var role = text.Get(MusicRoleKey);
            var builder = new StringBuilder(role).Append(": ");

            if (hasTitle) builder.Append(title);
            if (hasTitle && hasAuthors) builder.Append(" - ");
            if (hasAuthors) builder.Append(authors);

            return builder.ToString();
        }

        // Blank names are skipped rather than written as empty slots, exactly as LevelView's own
        // authors line does - an author with no name is a record somebody started and left.
        private static string BuildAuthors(ResourceMeta record, LocalizationService localization)
        {
            if (record.ResourceAuthors == null || record.ResourceAuthors.Count == 0)
                return string.Empty;

            var builder = new StringBuilder();
            foreach (var author in record.ResourceAuthors)
            {
                var name = localization.Resolve(author?.Name);
                if (string.IsNullOrWhiteSpace(name)) continue;

                if (builder.Length > 0) builder.Append(", ");
                builder.Append(name);
            }

            return builder.ToString();
        }
    }
}
