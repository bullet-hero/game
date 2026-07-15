using System;
using BH.SDK.Models.Primitives;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace BH.Core.Models.Groups
{
    public struct IdsGroup : IDisposable
    {
        public NativeQuickIntervalTree<int, ObjectId> Frame2Id;
        public NativeHashMap<ObjectId, ObjectId> Id2ParentId;
        public NativeHashSet<ObjectId> InframeIds;
        
        public NativeQuickIntervalTree<int, AudioId> Audio2Id;

        public void AddDefault(ObjectId objectId, ObjectId parentObjectId, int startFrame, int endFrame)
        {
            Frame2Id.Add(startFrame, endFrame, objectId);
            Id2ParentId[objectId] = parentObjectId;
        }
        public void RemoveDefault(ObjectId objectId)
        {
            Frame2Id.Remove(objectId);
            Id2ParentId.Remove(objectId);
        }
        public void ClearDefault()
        {
            Frame2Id.Clear();
            Id2ParentId.Clear();
        }
        
        public void AddInframe(ObjectId objectId, ObjectId parentObjectId)
        {
            InframeIds.Add(objectId);
            Id2ParentId[objectId] = parentObjectId;
        }
        public void RemoveInframe(ObjectId objectId)
        {
            InframeIds.Remove(objectId);
            Id2ParentId.Remove(objectId);
        }
        
        public void AddAudio(AudioId audioId, int startFrame, int endFrame)
        {
            Audio2Id.Add(startFrame, endFrame, audioId);
        }
        public void RemoveAudio(AudioId audioId)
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
            Frame2Id = new NativeQuickIntervalTree<int, ObjectId>(instancesCapacity, Allocator.Persistent);
            Id2ParentId = new NativeHashMap<ObjectId, ObjectId>(allCapacity, Allocator.Persistent);
            InframeIds = new NativeHashSet<ObjectId>(inframeCapacity, Allocator.Persistent);
            Audio2Id = new NativeQuickIntervalTree<int, AudioId>(audioCapacity, Allocator.Persistent);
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