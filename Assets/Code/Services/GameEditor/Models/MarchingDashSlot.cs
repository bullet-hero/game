using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Models
{
    // The four *Index fields are direct indices into the flat storage behind LevelState's
    // NativeListedHashMaps (see NativeListedHashMap.AsDataArray), resolved once per structural
    // change instead of per frame. That is what lets MarchingDashesJob write a dash's transform with
    // four plain indexed stores rather than the eight hash lookups LevelStateBuilder's
    // SetInframe path costs - and what lets those writes run in parallel at all, since a hash lookup
    // per write would serialize on the map.
    //
    // They are only valid while the owning map's DataVersion is unchanged; MarchingLinesPool
    // re-resolves the whole table when any of the four versions moves.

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
