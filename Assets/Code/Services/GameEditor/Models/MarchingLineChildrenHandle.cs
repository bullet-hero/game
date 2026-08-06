namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// Pure-data handle to one marching-ants line inside MarchingLinesPool. Holds no reference to
    /// the pool and no pointer/slice into its storage - just a row index into the pool's line table,
    /// which stays valid even if that table grows/reallocates. The dash slots the line owns hang off
    /// its MarchingLine row, so a caller never sees them. Every operation goes through
    /// MarchingLinesPool (Create/UpdateTransform/Destroy).
    /// </summary>
    public readonly struct MarchingLineChildrenHandle
    {
        // Biased by one so that default(MarchingLineChildrenHandle) reads as invalid. Every holder's
        // field starts out as that default and Destroy resets it back to it, so a plain index would
        // make "not created yet" and "line 0" the same value - and line 0 belongs to whoever created
        // the first overlay of the session.
        private readonly int _lineIndexPlusOne;

        public MarchingLineChildrenHandle(int lineIndex)
        {
            _lineIndexPlusOne = lineIndex + 1;
        }

        public bool IsValid => _lineIndexPlusOne > 0;
        public int LineIndex => _lineIndexPlusOne - 1;
    }
}
