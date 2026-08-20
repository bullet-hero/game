namespace BH.Services.GameEditor.Models.Search
{
    // The two questions an author actually arrives with, and they are separate BUTTONS rather than one
    // palette with a filter because the choice is already made before the palette opens: nobody types
    // a name without knowing whether they are looking for a thing on the timeline or for an action.
    // The single mixed list this replaced made them re-state that decision as a prefix, in a list
    // where a shape preset could outrank the object they were looking for.
    //
    // One view serves both (SearchPaletteView) - what differs is the base query, the title, the hint
    // and which filter chips are offered, all of which are arguments rather than code paths.

    /// <summary> Which half of the editor the palette is searching. </summary>
    public enum SearchPaletteMode : byte
    {
        /// <summary>Objects of the active scope and the level's audio tracks.</summary>
        Content = 0,

        /// <summary>Registered editor commands, and nothing else.</summary>
        Commands = 1,
    }
}
