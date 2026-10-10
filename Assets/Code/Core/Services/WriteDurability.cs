namespace BH.Core.Services
{
    // Every write is atomic (survives a dying process); Flushed also survives power loss, Buffered does not.
    // Chosen by what a loss costs the player to redo, not by size. Why: Docs/Architecture/FILE_IO.md

    /// <summary> How far a write has got by the time it returns. </summary>
    public enum WriteDurability
    {
        /// <summary> The OS has the bytes. Atomic against a crash, not against power loss. </summary>
        Buffered = 0,

        /// <summary> The drive has the bytes before the rename. Costs one fsync. </summary>
        Flushed = 1,
    }
}
