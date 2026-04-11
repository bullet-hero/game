using System;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace Core.Models.Data
{
    public struct IdsData : IDisposable
    {
        public NativeQuickIntervalTree<int, int> Frame2Id;
        public NativeHashMap<int, int> Id2ParentId;
        
        public void Dispose()
        {
            Frame2Id.Dispose();
            Id2ParentId.Dispose();
        }
    }
}