using System;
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
        
        public void Dispose()
        {
            Frame2Id.Dispose();
            InframeIds.Dispose();
            Audio2Id.Dispose();
            Id2ParentId.Dispose();
        }
    }
}