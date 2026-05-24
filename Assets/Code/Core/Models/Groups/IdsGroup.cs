using System;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace Core.Models.Groups
{
    public struct IdsGroup : IDisposable
    {
        public NativeQuickIntervalTree<int, int> Frame2Id;
        public NativeQuickIntervalTree<int, int> Audio2Id;
        public NativeHashMap<int, int> Id2ParentId;
        public NativeHashSet<int> InframeIds;
        
        public void Dispose()
        {
            Frame2Id.Dispose();
            Audio2Id.Dispose();
            Id2ParentId.Dispose();
            InframeIds.Dispose();
        }
    }
}