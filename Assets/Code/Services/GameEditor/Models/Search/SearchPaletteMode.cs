namespace BH.Services.GameEditor.Models.Search
{
    // The two questions an author arrives with, as separate BUTTONS: the choice is made before the palette
    // opens. One view (SearchPaletteView) serves both; base query, title, hint and chips are arguments.

    /// <summary> Which half of the editor the palette is searching. </summary>
    public enum SearchPaletteMode : byte
    {
        /// <summary>Objects of the active scope and the level's audio tracks.</summary>
        Content = 0,

        /// <summary>Registered editor commands, and nothing else.</summary>
        Commands = 1,
    }
}
