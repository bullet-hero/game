using System;
using BH.Core.Models.Instances;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace BH.Core.Models.Groups
{
    public struct IdsGroup : IDisposable
    {
        public NativeQuickIntervalTree<int, int> Frame2Id;
        public NativeHashSet<int> InframeIds;
        public NativeQuickIntervalTree<int, int> Audio2Id;
        public NativeHashMap<int, int> Id2ParentId;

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

        public IdsGroup(int instanceCount, int inframeCapacity)
        {
            Frame2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
            Audio2Id = new NativeQuickIntervalTree<int, int>(instanceCount, Allocator.Persistent);
            Id2ParentId = new NativeHashMap<int, int>(instanceCount, Allocator.Persistent);
            InframeIds = new NativeHashSet<int>(inframeCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Frame2Id.Dispose();
            InframeIds.Dispose();
            Audio2Id.Dispose();
            Id2ParentId.Dispose();
        }
    }
}