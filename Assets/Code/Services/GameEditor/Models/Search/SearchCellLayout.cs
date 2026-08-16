namespace BH.Services.GameEditor.Models.Search
{
    // Two arrangements, chosen by what the domain's entries ARE rather than by taste. A grid is right
    // for things recognised by their picture (a shape, a texture, a theme's colours) and wrong for
    // things recognised by their name (an object out of a level holding hundreds of thousands of
    // them, which additionally has to virtualise).
    //
    // Nine hand-written pickers had made the same split already - six built wrapping grids of cells,
    // three built vertical lists of rows - so this only names a distinction that was already there.

    /// <summary> How one domain's results are arranged. </summary>
    public enum SearchCellLayout : byte
    {
        /// <summary>Wrapping grid of picture-first cells, split into game-defined and user-defined.</summary>
        Grid = 0,

        /// <summary>Virtualised vertical list of name-first rows.</summary>
        List = 1,
    }
}
