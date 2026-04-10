using System;
using Core;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;
using Object = BHSDK.Models.Base.Object;

namespace BH.Player.Models.Data
{
    public struct FrameIdData : IDisposable
    {
        /// <summary>Ids in current frame, build before everything</summary>
        public NativeList<int> Ids;
        
        /// <summary>Converter from objectId to frameIndex for frame, build before everything</summary>
        public NativeHashMap<int, int> Id2FrameIndex;

        public int FrameCount => Ids.Length;
        public bool HasIds => Ids.Length > 0;

        public FrameIdData(int maxInstances)
        {
            Ids = new NativeList<int>(maxInstances, Allocator.Persistent);
            Id2FrameIndex = new NativeHashMap<int, int>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            Ids.Dispose();
            Id2FrameIndex.Dispose();
        }

        public void BuildIds(LevelInstance levelInstance, int frame)
        {
            levelInstance.Frame2Id.Query(frame, ref Ids);
        }
        public void BuildId2FrameIndex()
        {
            Id2FrameIndex.Clear();
            
            // reserved objects by game
            Id2FrameIndex.Add(Object.CameraId, Object.CameraId);
            
            for (var i = 0; i < FrameCount; i++)
                Id2FrameIndex.Add(i, Ids[i]);
        }
    }
}