namespace BH.Core.Services
{
    // WHAT A WRITE PROMISES ONCE IT RETURNS, and the two answers are genuinely different failures
    // rather than two settings of one dial. Every write here is ATOMIC - it lands under a temporary
    // name and is renamed over the document, so no reader ever sees half of one - and atomicity
    // survives a process that dies. It does not survive the machine losing power: the rename only
    // reorders metadata, so the new name can end up pointing at bytes the drive never took, which
    // most filesystems read back as an empty file.
    //
    // WHICH ONE A DOCUMENT GETS IS DECIDED BY HOW EXPENSIVE IT IS TO LOSE, never by how big it is.
    // The question to ask is what the player would have to redo: a level or a backup is work nobody
    // can reproduce, and the last statistics write of a session is the only moment those numbers are
    // complete, so those are Flushed. A settings file is one slider away from correct again and is
    // rewritten on every drag, and the statistics tick runs every thirty seconds with the next one
    // already coming - both are Buffered, because an fsync there buys a guarantee against a power
    // cut in a window that is about to be overwritten anyway.

    /// <summary> How far a write has got by the time it returns. </summary>
    public enum WriteDurability
    {
        /// <summary> The OS has the bytes. Atomic against a crash, not against power loss. </summary>
        Buffered = 0,

        /// <summary> The drive has the bytes before the rename. Costs one fsync. </summary>
        Flushed = 1,
    }
}
