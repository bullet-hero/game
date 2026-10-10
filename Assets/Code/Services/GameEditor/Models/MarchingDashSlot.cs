using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models
{
    // The four *Index fields index the flat storage behind LevelState's NativeListedHashMaps, so
    // MarchingDashesJob writes without hash lookups, in parallel. Valid only while the map's DataVersion
    // is unchanged; MarchingLinesPool re-resolves the table when any of the four moves.

    /// <summary> One dash of one marching-ants line. ObjectId is Null on a free slot. </summary>
    public struct MarchingDashSlot
    {
        public ObjectId ObjectId;
        public int DashIndex;

        public int PositionIndex;
        public int RotationIndex;
        public int SizeIndex;
        public int ColorIndex;

        public const int UnresolvedIndex = -1;

        public bool IsResolved => PositionIndex >= 0;
    }
}
