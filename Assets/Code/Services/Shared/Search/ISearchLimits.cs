namespace BH.Services.Shared.Search
{
    // ONE NUMBER, BEHIND AN INTERFACE, and the interface is what let the search engine leave the
    // editor's assembly. SearchService used to take EditorSettings whole to read
    // `Search.MaxResults` off it - a ScriptableObject in Services.GameEditor, which Services.Shared
    // cannot see and must not, since the level browser in the menu has no editor settings at all.
    //
    // It is deliberately not a plain int constructor argument: VContainer resolves by TYPE, so an
    // int parameter would have to be wired with WithParameter at every registration and would break
    // silently the day a second int joined it. An interface is one registration and one compiler
    // check.

    /// <summary> What bounds a search on this host. </summary>
    public interface ISearchLimits
    {
        /// <summary> Most results one query may collect. The engine keeps the BEST this many rather
        /// than the first, so lowering it costs relevance rather than correctness. </summary>
        int MaxResults { get; }
    }
}
