namespace BH.Services.Shared.Search
{
    // Not an int constructor argument: VContainer resolves by TYPE, so an int needs WithParameter at every
    // registration and breaks silently when a second int joins it. Why it exists: Docs/Architecture/SEARCH.md

    /// <summary> What bounds a search on this host. </summary>
    public interface ISearchLimits
    {
        /// <summary> Most results one query may collect. The engine keeps the BEST this many rather
        /// than the first, so lowering it costs relevance rather than correctness. </summary>
        int MaxResults { get; }
    }
}
