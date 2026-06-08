using System;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace BH.Core.Models.Groups
{
    public struct IdsGroup : IDisposable
    {
        public NativeQuickIntervalTree<int, int> Frame2Id;
        public NativeHashSet<int> InframeIds;
        public NativeHashMap<int, int> Id2ParentId;
        
        public NativeQuickIntervalTree<int, int> Audio2Id;

        public void AddDefault(int objectId, int parentObjectId, int startFrame, int endFrame)
        {
            Frame2Id.Add(startFrame, endFrame, objectId);
            Id2ParentId[objectId] = parentObjectId;
        }
        public void RemoveDefault(int objectId)
        {
            Frame2Id.Remove(objectId);
            Id2ParentId.Remove(objectId);
        }
        public void AddInframe(int objectId, int parentObjectId)
        {
            InframeIds.Add(objectId);
            Id2ParentId[objectId] = parentObjectId;
        }
        public void RemoveInframe(int objectId)
        {
            InframeIds.Remove(objectId);
            Id2ParentId.Remove(objectId);
        }
        public void AddAudio(int audioId, int startFrame, int endFrame)
        {
            Audio2Id.Add(startFrame, endFrame, audioId);
        }
        public void RemoveAudio(int audioId)
        {
            Audio2Id.Remove(audioId);
        }

        // TODO optimize 2 both calls for each Add call, need some kind of "partially build"
        public void RebuildObjects()
        {
            Frame2Id.Build();
        }
        public void RebuildAudios()
        {
            Audio2Id.Build();
        }

        public IdsGroup(int instanceCount, int inframeCapacity)
        {
            Frame2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
            InframeIds = new NativeHashSet<int>(inframeCapacity, Allocator.Persistent);
            Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent);
            Audio2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
        }
        public void Dispose()
        {
            Frame2Id.Dispose();
            InframeIds.Dispose();
            Id2ParentId.Dispose();
            Audio2Id.Dispose();
        }
    }
}