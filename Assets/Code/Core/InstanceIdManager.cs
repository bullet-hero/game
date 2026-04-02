using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Core
{
    public class InstanceIdManager
    {
        public readonly int MaxInstances;
        private readonly BitArray _activeMask;
        private readonly Queue<int> _freeIds;

        private int _nextId;

        public InstanceIdManager(int maxInstances)
        {
            Debug.Assert(maxInstances > 0, "maxInstances must be positive and at least 1");

            MaxInstances = maxInstances;
            _activeMask = new BitArray(MaxInstances);
            _freeIds = new Queue<int>(MaxInstances);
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
                instanceId = _nextId++; // return new id (0 is also valid id)
            }
            else
            {
                throw new OutOfMemoryException($"Can't allocate instanceId larger than maxInstances {MaxInstances}");
            }
            
            Debug.Assert(!_activeMask.Get(instanceId), $"InstanceId {instanceId} must be inactive");
            
            _activeMask.Set(instanceId, true);
            return instanceId;
        }
        public void ReleaseInstanceId(int instanceId)
        {
            Debug.Assert(instanceId >= 0, "instanceId must be non-negative");
            Debug.Assert(_activeMask.Get(instanceId), $"InstanceId {instanceId} must be active");
            
            _activeMask.Set(instanceId, false);
            _freeIds.Enqueue(instanceId);
        }
    }
}