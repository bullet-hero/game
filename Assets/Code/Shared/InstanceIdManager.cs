using System;
using Unity.Collections;
using UnityEngine;

namespace BH.Shared
{
    public class InstanceIdManager : IDisposable
    {
        public int MaxInstances { get; private set; }
        private int _nextId;
        
        private NativeBitArray _validMask;
        private NativeQueue<int> _freeIds;

        public InstanceIdManager(int maxInstances = 0)
        {
            Debug.Assert(maxInstances >= 0, "maxInstances can't be negative");

            MaxInstances = maxInstances;
            _validMask = new NativeBitArray(MaxInstances + 1, Allocator.Persistent);
            _freeIds = new NativeQueue<int>(Allocator.Persistent);
            _nextId = 1; // 0 is invalid id
        }
        public void Dispose()
        {
            _validMask.Dispose();
            _freeIds.Dispose();
        }

        public void Resize(int maxInstances)
        {
            if (MaxInstances <= maxInstances) return;
            
            _validMask.Resize(maxInstances + 1);
            MaxInstances = maxInstances;
        }

        public int AllocateInstanceId()
        {
            int instanceId;

            if (_freeIds.Count != 0)
            {
                instanceId = _freeIds.Dequeue(); // return free id
            }
            else if (_nextId < MaxInstances)
            {
                instanceId = _nextId++; // return new id (0 is invalid)
            }
            else
            {
                throw new OutOfMemoryException($"Can't allocate instanceId larger than maxInstances {MaxInstances}");
            }
            
            Debug.Assert(!_validMask.IsSet(instanceId), $"InstanceId {instanceId} must be inactive");
            
            _validMask.Set(instanceId, true);
            return instanceId;
        }
        public void ReleaseInstanceId(int instanceId)
        {
            Debug.Assert(instanceId > 0, "instanceId must be positive and at least 1 (0 is invalid)");
            Debug.Assert(_validMask.IsSet(instanceId), $"InstanceId {instanceId} must be active");
            
            _validMask.Set(instanceId, false);
            _freeIds.Enqueue(instanceId);
        }

        public bool IsValid(int instanceId)
        {
            Debug.Assert(instanceId > 0, "instanceId must be positive and at least 1 (0 is invalid)");
            return _validMask.IsSet(instanceId);
        }
    }
}