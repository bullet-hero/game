using System;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace BH.Core.Models.Groups
{
    public struct IdsGroup : IDisposable
    {
        public NativeQuickIntervalTree<int, int> Frame2Id;
        public NativeHashMap<int, int> Id2ParentId;
        public NativeHashSet<int> InframeIds;
        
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
        public void ClearDefault()
        {
            Frame2Id.Clear();
            Id2ParentId.Clear();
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
        public void ClearAudio()
        {
            Audio2Id.Clear();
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

        public IdsGroup(int instancesCapacity, int inframeCapacity, int audioCapacity)
        {
            var allCapacity = instancesCapacity + inframeCapacity;
            Frame2Id = new NativeQuickIntervalTree<int, int>(instancesCapacity, Allocator.Persistent);
            Id2ParentId = new NativeHashMap<int, int>(allCapacity, Allocator.Persistent);
            InframeIds = new NativeHashSet<int>(inframeCapacity, Allocator.Persistent);
            Audio2Id = new NativeQuickIntervalTree<int, int>(audioCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Frame2Id.Dispose();
            Id2ParentId.Dispose();
            InframeIds.Dispose();
            Audio2Id.Dispose();
        }
    }
}