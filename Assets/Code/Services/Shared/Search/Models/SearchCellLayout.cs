namespace BH.Services.Shared.Search.Models
{
    // Chosen by what the entries ARE: a grid for things recognised by picture, a list for things recognised
    // by name (an object domain also has to virtualise).

    /// <summary> How one domain's results are arranged. </summary>
    public enum SearchCellLayout : byte
    {
        /// <summary>Wrapping grid of picture-first cells, split into game-defined and user-defined.</summary>
        Grid = 0,

        /// <summary>Virtualised vertical list of name-first rows.</summary>
        List = 1,
    }
}
