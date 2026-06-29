using System;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    public struct TextInstancesFrameGroup : IDisposable
    {
        // access by textIndex (objectId => instanceIndex => textInstanceIndex)

        public NativeArray<FixedString512Bytes> TextData;
        public NativeArray<TextFrameData> FrameTextData;
        
        public TextInstancesFrameGroup(int maxInstances)
        {
            TextData = new NativeArray<FixedString512Bytes>(maxInstances, Allocator.Persistent);
            FrameTextData = new NativeArray<TextFrameData>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextData.Dispose();
            FrameTextData.Dispose();
        }
    }
}