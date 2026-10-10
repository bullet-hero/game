using System;
using BH.SDK.Models.Primitives;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    // The job writes only WHICH object owns the slot; the string lives in LevelState's TextsGroup and is
    // copied into TextsProvider's paged buffer on the main thread, for slots whose owner or version changed.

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
