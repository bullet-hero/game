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
        /// The credit as one line - "Music: Title - Author, Author". Empty when the record says
        /// nothing worth reading, and empty is the ANSWER rather than a placeholder: this screen
        /// hides a fact it does not have instead of writing "unknown". With <c>linked</c> the title is
        /// wrapped in the record's own url and each author in theirs, as rich-text link tags the label
        /// can open (see <see cref="Link"/>); with no title, an author without a url of their own
        /// carries the record's.
        /// </summary>
        public static string BuildMusicLine(ResourceMeta record, LocalizationService localization,
            ILocalizedText text, bool linked = false)
        {
            if (record == null || localization == null || text == null) return string.Empty;

            var title = localization.Resolve(record.ResourceTitle);
            var hasTitle = !string.IsNullOrWhiteSpace(title);

            var resourceUrl = linked ? record.ResourceUrl : null;
            var authors = BuildAuthors(record, localization, linked, hasTitle ? null : resourceUrl);
            var hasAuthors = authors.Length > 0;
            if (!hasTitle && !hasAuthors) return string.Empty;

            var role = text.Get(MusicRoleKey);
            var builder = new StringBuilder(role).Append(": ");

            if (hasTitle) builder.Append(Link(title, resourceUrl));
            if (hasTitle && hasAuthors) builder.Append(" - ");
            if (hasAuthors) builder.Append(authors);

            return builder.ToString();
        }

        // A LINK TAG ONLY AROUND AN ADDRESS A BROWSER CAN OPEN, and never around anything that could
        // close the tag early: the url is the author's own text, written into rich text. The tag
        // carries no colour on purpose - the credit keeps the look of the line it sits in, and
        // whoever draws the label listens for PointerUpLinkTagEvent to open linkID.

        /// <summary> <paramref name="label"/> wrapped in a rich-text link to <paramref name="url"/>, or
        /// the label as it is when the url is not an http(s) address a tag can safely carry. </summary>
        public static string Link(string label, string url)
        {
            if (!IsLinkable(url)) return label;
            return "<link=\"" + url.Trim() + "\">" + label + "</link>";
        }

        /// <summary> Whether <paramref name="url"/> is an http(s) address safe to put inside a link tag. </summary>
        public static bool IsLinkable(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;

            var trimmed = url.Trim();
            if (!trimmed.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase)
                && !trimmed.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase)) return false;

            foreach (var c in trimmed)
            {
                if (c == '"' || c == '<' || c == '>' || char.IsWhiteSpace(c)) return false;
            }

            return true;
        }

        // Blank names are skipped rather than written as empty slots, exactly as LevelView's own
        // authors line does - an author with no name is a record somebody started and left.
        private static string BuildAuthors(ResourceMeta record, LocalizationService localization,
            bool linked, string fallbackUrl)
        {
            if (record.ResourceAuthors == null || record.ResourceAuthors.Count == 0)
                return string.Empty;

            var builder = new StringBuilder();
            foreach (var author in record.ResourceAuthors)
            {
                var name = localization.Resolve(author?.Name);
                if (string.IsNullOrWhiteSpace(name)) continue;

                if (builder.Length > 0) builder.Append(", ");

                if (!linked)
                {
                    builder.Append(name);
                    continue;
                }

                builder.Append(Link(name, IsLinkable(author.Url) ? author.Url : fallbackUrl));
            }

            return builder.ToString();
        }
    }
}