using System;
using BHSDK.Models.SaveData;
using Unity.Collections;

namespace BH.Player.Models.Groups
{
    public struct TextInstancesFrameGroup : IDisposable
    {
        // access by textIndex (objectId => instanceIndex => textInstanceIndex)

        public NativeArray<FixedString512Bytes> TextData;
        public NativeArray<TextFrameData> FrameData;
        
        public TextInstancesFrameGroup(int maxInstances)
        {
            TextData = new NativeArray<FixedString512Bytes>(maxInstances, Allocator.Persistent);
            FrameData = new NativeArray<TextFrameData>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextData.Dispose();
            FrameData.Dispose();
        }
    }
}