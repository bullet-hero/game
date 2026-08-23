using System;
using BH.SDK.Models.Primitives;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    // This used to carry a FixedString512Bytes per slot, refilled by BuildInstancesJob every frame
    // from LevelState. That was 512 bytes of copying per text per frame for a value that changes only
    // when the author types, and it capped a text at what fitted in UTF-8 rather than at what the
    // format allows. Now the job writes only WHICH object owns the slot; the string itself lives in
    // LevelState's TextsGroup and is copied into TextsProvider's own paged buffer on the main thread,
    // only for slots whose owner or version actually changed.

    public struct TextInstancesFrameGroup : IDisposable
    {
        // access by textIndex (objectId => instanceIndex => textInstanceIndex)

        /// <summary> Which object owns each slot this frame - the key TextsProvider resolves against
        /// TextsGroup. ObjectId.Null for a slot the frame doesn't use. </summary>
        public NativeArray<ObjectId> TextObjectIds;

        public NativeArray<TextFrameData> FrameTextData;

        public TextInstancesFrameGroup(int maxInstances)
        {
            TextObjectIds = new NativeArray<ObjectId>(maxInstances, Allocator.Persistent);
            FrameTextData = new NativeArray<TextFrameData>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextObjectIds.Dispose();
            FrameTextData.Dispose();
        }
    }
}
