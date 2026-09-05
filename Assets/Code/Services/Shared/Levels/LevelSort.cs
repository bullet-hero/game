namespace BH.Services.Shared.Levels
{
    // WHAT A LIST OF LEVELS IS ORDERED BY, and the reason it is a choice at all: the browser has
    // always ranked by search score and fallen back to the title, which is exactly right while
    // something is typed and says nothing at all when the field is empty - which is how the screen
    // opens. A folder of two hundred levels then reads as one alphabetical wall.
    //
    // FOUR ORDERS, AND NO DIRECTION FLAG. Each member already names the direction that is useful:
    // nobody asks for the levels they are worst at, or for the longest level first. A reversed
    // order would double the menu to serve a case that has not come up.
    //
    // Relevance is the DEFAULT and stays what it was, so nothing about a typed search changed.

    /// <summary> The order a level list is drawn in. </summary>
    public enum LevelSort : byte
    {
        /// <summary>Search score first, then the title - what a typed query wants.</summary>
        Relevance = 0,

        /// <summary>By name, A to Z.</summary>
        Title = 1,

        /// <summary>Shortest first. A level with no authored duration sorts last.</summary>
        Duration = 2,

        /// <summary>Furthest progress first. Needs a progress source, so the editor never offers it.</summary>
        Progress = 3,
    }
}
