using System;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace Core.Models.Groups
{
    public struct IdsGroup : IDisposable
    {
        public NativeQuickIntervalTree<int, int> Frame2Id;
        public NativeQuickIntervalTree<int, int> Frame2AudioId;
        public NativeHashMap<int, int> Id2ParentId;
        
        public void Dispose()
        {
            Frame2Id.Dispose();
            Frame2AudioId.Dispose();
            Id2ParentId.Dispose();
        }
    }
}