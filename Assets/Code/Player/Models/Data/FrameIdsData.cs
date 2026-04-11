using System;
using Core;
using Core.Models.Data;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;
using Object = BHSDK.Models.Base.Object;

namespace BH.Player.Models.Data
{
    public struct FrameIdsData : IDisposable
    {
        /// <summary>Ids in current frame, build before everything</summary>
        public NativeList<int> Ids;
        
        /// <summary>Converter from objectId to frameIndex for frame, build before everything</summary>
        public NativeHashMap<int, int> Id2FrameIndex;

        public int FrameCount => Ids.Length;
        public bool HasIds => Ids.Length > 0;

        public FrameIdsData(int maxInstances)
        {
            Ids = new NativeList<int>(maxInstances, Allocator.Persistent);
            Id2FrameIndex = new NativeHashMap<int, int>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            Ids.Dispose();
            Id2FrameIndex.Dispose();
        }

        public void Build(ref IdsData idsData, int frame)
        {
            // necessary sync point, can't parallel this into job
            idsData.Frame2Id.Query(frame, ref Ids);
            
            Id2FrameIndex.Clear();
            
            // reserved objects by game
            Id2FrameIndex.Add(Object.UndefinedObjectId, Object.UndefinedFrameIndex);
            Id2FrameIndex.Add(Object.CameraObjectId, Object.CameraObjectId);
            
            for (var frameIndex = 0; frameIndex < FrameCount; frameIndex++)
                Id2FrameIndex.Add(Ids[frameIndex], frameIndex);
        }
    }
}