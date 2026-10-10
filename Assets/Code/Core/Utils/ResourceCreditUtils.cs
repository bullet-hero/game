using System.Text;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.Shared.Localization;

namespace BH.Core.Utils
{
    // Answered from metadata.json ALONE: a browser never opens level.json. The single-audio FALLBACK is
    // needed (older metadata.json reads the flag false); two featured records is data: first wins, no rule,
    // no repair.

    /// <summary> Picking the resource a level card credits, and writing that credit as one line. </summary>
    public static class ResourceCreditUtils
    {
        /// <summary> Localization key for the word in front of the music credit. </summary>
        public const string MusicRoleKey = "level_credit_music";

        /// <summary>
        /// The audio record the level card names: the first featured one, or the only audio record there is.
        /// False when there is nothing to name.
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
        /// The credit as one line, "Music: Title - Author, Author"; empty is the ANSWER (no placeholder).
        /// With <c>linked</c> title and authors carry their urls as rich-text links (<see cref="Link"/>).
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

        // A link tag only around an address a browser can open and that cannot close the tag early (the url
        // is the author's text). No colour on purpose: the credit keeps its line's look; listen for
        // PointerUpLinkTagEvent.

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