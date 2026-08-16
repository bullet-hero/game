using System;
using BH.Services.GameEditor.Models.Search;

namespace BH.Services.GameEditor.Utils
{
    // Typed text -> a SearchQuery, and nothing else: no collections are read, no services are
    // touched, so every rule below is decidable from the string alone and pinned by a test.
    //
    // The rule that matters most is that a LOCK ONLY NARROWS. A picker opens with its domain locked,
    // and typing "@" inside it must not turn a shape picker into an object picker - the caller asked
    // for a ShapeId and would be handed an ObjectId. So a prefix, like every inline token here, is
    // intersected with the lock rather than assigned over it, and a prefix that leaves nothing is
    // simply ignored (the query keeps the locked domains) rather than producing an empty result list
    // that reads as "nothing found".

    /// <summary> Parses the palette's input line into a SearchQuery. </summary>
    public static class SearchQueryParser
    {
        private const string TagToken = "tag:";
        private const string OriginToken = "origin:";
        private const char NegationChar = '!';

        /// <summary> What one input line asked for. </summary>
        public readonly struct Result
        {
            public readonly SearchQuery Query;

            /// <summary>Set when the line was ":123" - the author asked to go to a frame, not to search.</summary>
            public readonly int? FrameJump;

            public Result(SearchQuery query, int? frameJump)
            {
                Query = query;
                FrameJump = frameJump;
            }
        }

        /// <summary>
        /// Applies <paramref name="input"/> on top of <paramref name="baseQuery"/> - the caller's
        /// starting point, which carries the locks. Every rule here can only narrow those.
        /// </summary>
        public static Result Parse(string input, SearchQuery baseQuery)
        {
            var text = input ?? string.Empty;
            var query = baseQuery;
            int? frameJump = null;

            if (text.Length > 0)
            {
                var prefix = text[0];

                if (prefix == SearchPrefixes.Frame)
                {
                    // ":123" is a jump, not a filter. ":" alone is an author mid-typing, not an error.
                    var rest = text[1..].Trim();
                    if (int.TryParse(rest, out var frame) && frame >= 0) frameJump = frame;
                    return new Result(query.WithText(string.Empty), frameJump);
                }

                var prefixDomains = SearchPrefixes.ToDomains(prefix);
                if (prefixDomains != SearchDomainMask.None)
                {
                    var narrowed = query.Narrow(prefixDomains);

                    // A prefix the lock forbids is ignored rather than obeyed - see this file's header.
                    if (narrowed != SearchDomainMask.None) query = query.WithDomains(prefixDomains);
                    text = text[1..];
                }
            }

            query = ParseInlineTokens(text, query, out var remainingText);
            return new Result(query.WithText(remainingText), frameJump);
        }

        // Tokens are stripped from the text so they never reach the matcher - "tag:unused" left in
        // place would go on to be matched against every title and find nothing.
        private static SearchQuery ParseInlineTokens(string text, SearchQuery query, out string remainingText)
        {
            var required = query.RequiredTags;
            var excluded = query.ExcludedTags;
            var origins = query.Origins;
            var hasOriginToken = false;

            var builder = new System.Text.StringBuilder(text.Length);
            var start = 0;

            while (start < text.Length)
            {
                var end = text.IndexOf(' ', start);
                if (end < 0) end = text.Length;

                var token = text[start..end];
                if (!TryApplyToken(token, ref required, ref excluded, ref origins, ref hasOriginToken))
                {
                    if (builder.Length > 0) builder.Append(' ');
                    builder.Append(token);
                }

                start = end + 1;
            }

            remainingText = builder.ToString();

            query = query.WithTags(required, excluded);

            // Same rule as the prefix: an origin the lock forbids is ignored rather than obeyed. The
            // alternative narrows to nothing, and an empty list reads as "no results" when what
            // actually happened is that the author asked for something this picker cannot offer.
            if (hasOriginToken && query.Narrow(origins) != SearchOrigin.None)
                query = query.WithOrigins(origins);

            return query;
        }

        private static bool TryApplyToken(string token, ref SearchTag required, ref SearchTag excluded,
            ref SearchOrigin origins, ref bool hasOriginToken)
        {
            if (token.Length == 0) return true; // collapse runs of spaces

            var negated = token[0] == NegationChar;
            var body = negated ? token[1..] : token;

            if (body.StartsWith(TagToken, StringComparison.OrdinalIgnoreCase))
            {
                if (!TryParseTag(body[TagToken.Length..], out var tag)) return false;

                if (negated) excluded |= tag;
                else required |= tag;
                return true;
            }

            if (body.StartsWith(OriginToken, StringComparison.OrdinalIgnoreCase))
            {
                if (!TryParseOrigin(body[OriginToken.Length..], out var origin)) return false;

                // Several origin tokens union, so "origin:game origin:user" reads as "either", which
                // is what typing both plainly means. A negated one removes instead.
                origins = hasOriginToken ? origins : SearchOrigin.None;
                hasOriginToken = true;

                if (negated) origins &= ~origin;
                else origins |= origin;
                return true;
            }

            return false;
        }

        // A switch rather than Enum.TryParse: no reflection, no allocation, and the vocabulary an
        // author may type stays a deliberate list instead of "whatever the enum happens to contain".

        /// <summary> The tag one "tag:xxx" token names. </summary>
        public static bool TryParseTag(string name, out SearchTag tag)
        {
            switch (name.ToLowerInvariant())
            {
                case "unused": tag = SearchTag.Unused; return true;
                case "inactive": tag = SearchTag.Inactive; return true;
                case "overrides": tag = SearchTag.HasOverrides; return true;
                case "opaque": tag = SearchTag.Opaque; return true;
                case "transparent": tag = SearchTag.Transparent; return true;
                case "disabled": tag = SearchTag.Disabled; return true;
                case "inframe": tag = SearchTag.InFrame; return true;
                case "placement": tag = SearchTag.Placement; return true;
                default: tag = SearchTag.None; return false;
            }
        }

        /// <summary> The origin one "origin:xxx" token names. </summary>
        public static bool TryParseOrigin(string name, out SearchOrigin origin)
        {
            switch (name.ToLowerInvariant())
            {
                case "game": origin = SearchOrigin.Game; return true;
                case "user": origin = SearchOrigin.User; return true;
                case "level": origin = SearchOrigin.User; return true;
                default: origin = SearchOrigin.None; return false;
            }
        }
    }
}
