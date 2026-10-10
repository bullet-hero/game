namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// Pure-data handle to one marching-ants line in MarchingLinesPool: a row index into the pool's line
    /// table, valid across table growth. Every operation goes through the pool.
    /// </summary>
    public readonly struct MarchingLineChildrenHandle
    {
        // Biased by one so default(MarchingLineChildrenHandle) reads as invalid: holders start at default
        // and Destroy resets to it, and line 0 belongs to the first overlay of the session.
        private readonly int _lineIndexPlusOne;

        public MarchingLineChildrenHandle(int lineIndex)
        {
            _lineIndexPlusOne = lineIndex + 1;
        }

        public bool IsValid => _lineIndexPlusOne > 0;
        public int LineIndex => _lineIndexPlusOne - 1;
    }
}
