using System.Text;
using BH.Services.Shared.Search.Models;

namespace BH.Services.Shared.Search.Utils
{
    // Match mask -> rich text, pure. Bold, not a colour: it reads on the light and dark sheets and every
    // per-level theme. The input is escaped: a name like "<boss>" would be eaten as a UI Toolkit tag.

    /// <summary> Builds the rich-text form of a title with its matched characters emphasised. </summary>
    public static class SearchHighlight
    {
        private const string OpenTag = "<b>";
        private const string CloseTag = "</b>";

        /// <summary>
        /// <paramref name="title"/> with every highlighted run wrapped in bold, and every literal
        /// '&lt;' escaped so an author's own angle bracket is not read as markup.
        /// </summary>
        public static string Build(string title, in SearchMatchRanges ranges)
        {
            if (string.IsNullOrEmpty(title)) return string.Empty;
            if (ranges.IsEmpty) return Escape(title);

            var builder = new StringBuilder(title.Length + 16);
            var inside = false;

            for (var i = 0; i < title.Length; i++)
            {
                var highlighted = ranges.IsHighlighted(i);

                if (highlighted && !inside) builder.Append(OpenTag);
                else if (!highlighted && inside) builder.Append(CloseTag);
                inside = highlighted;

                Append(builder, title[i]);
            }

            if (inside) builder.Append(CloseTag);
            return builder.ToString();
        }

        /// <summary> The same escaping, for a string with nothing to emphasise. </summary>
        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.IndexOf('<') < 0) return text;

            var builder = new StringBuilder(text.Length + 8);
            for (var i = 0; i < text.Length; i++) Append(builder, text[i]);
            return builder.ToString();
        }

        private static void Append(StringBuilder builder, char character)
        {
            if (character == '<') builder.Append("<noparse><</noparse>");
            else builder.Append(character);
        }
    }
}
