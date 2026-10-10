using System;
using System.Collections.Generic;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;

namespace BH.Services.GameEditor.Agent.Read
{
    /// <summary> The one place a list's <c>offset</c> and <c>limit</c> are read and clamped. </summary>
    public static class AgentPaging
    {
        /// <summary> A negative offset is zero; a missing limit is the default; a limit is at least one and at
        /// most <see cref="AgentRules.MaxPageSize"/>. </summary>
        public static void Resolve(AgentPagedRequest request, out int offset, out int limit)
        {
            offset = Math.Max(0, request?.Offset ?? 0);
            limit = request?.Limit ?? AgentRules.DefaultPageSize;
            limit = Math.Min(Math.Max(1, limit), AgentRules.MaxPageSize);
        }

        /// <summary> The page of <paramref name="all"/> the request asks for, as a result carrying the total.
        /// </summary>
        public static AgentPagedResult Page(AgentPagedRequest request, IReadOnlyList<string> all)
        {
            Resolve(request, out var offset, out var limit);

            var result = new AgentPagedResult { Total = all.Count, Offset = offset };
            for (var i = offset; i < all.Count && result.Lines.Count < limit; i++) result.Lines.Add(all[i]);
            return result;
        }

        /// <summary> The window <c>[offset, offset + limit)</c> of a list of <paramref name="count"/> items, as
        /// start and end indexes. </summary>
        public static void Window(AgentPagedRequest request, int count, out int start, out int end)
        {
            Resolve(request, out var offset, out var limit);
            start = Math.Min(offset, count);
            end = Math.Min(count, start + limit);
        }
    }
}
