using System;
using BH.Core;
using BH.GamePlayer.Models;
using BH.Shared.Utils;
using Unity.Collections;

namespace BH.Services.GameEditor.Models
{
    public struct SelectionData : IDisposable
    {
        private NativeArray<CollisionResult> _results;
        private int _resultCount;
        
        private int _selectionIndex;

        public SelectionData(ResourceSettings resources)
        {
            _results = new NativeArray<CollisionResult>(resources.InstancesCapacity, Allocator.Persistent);
            _resultCount = 0;
            
            _selectionIndex = 0;
        }
        public void Dispose()
        {
            _results.Dispose();
        }
        
        public bool CompareAssign(NativeArray<CollisionResult> results, int resultCount)
        {
            var result = UnsafeUtils.Equals<CollisionResult,
                CollisionResult.ObjectIdComparer>(results, resultCount, _results, _resultCount);

            NativeArray<CollisionResult>.Copy(results, _results, resultCount);
            _resultCount = resultCount;
            return result;
        }

        public void ResetIndex()
        {
            _selectionIndex = 0;
        }
        public int NextIndex()
        {
            return _selectionIndex++;
        }
        
        public CollisionResult GetByIndex()
        {
            var index = _selectionIndex % _resultCount;
            var result = _results[index];
            return result;
        }
    }
}