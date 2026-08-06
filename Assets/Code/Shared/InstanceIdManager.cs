using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Assertions;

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
            Assert.IsTrue(maxInstances >= 0, "maxInstances can't be negative");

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
            // Grow-only: shrinking would truncate the bit array under already-allocated ids.
            if (MaxInstances >= maxInstances) return;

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
            
            // Literal, not interpolated: [Conditional("UNITY_ASSERTIONS")] only elides the argument
            // evaluation when the symbol is undefined, so an interpolated message allocates a string
            // on every single Get/Release in the Editor - and these are called per overlay object
            // the in-game editor creates or destroys.
            Assert.IsTrue(!_validMask.IsSet(instanceId), "InstanceId must be inactive before it is handed out");

            _validMask.Set(instanceId, true);
            return instanceId;
        }
        public void ReleaseInstanceId(int instanceId)
        {
            Assert.IsTrue(instanceId > 0, "instanceId must be positive and at least 1 (0 is invalid)");
            Assert.IsTrue(_validMask.IsSet(instanceId), "InstanceId must be active before it is released");
            
            _validMask.Set(instanceId, false);
            _freeIds.Enqueue(instanceId);
        }

        public bool IsValid(int instanceId)
        {
            Assert.IsTrue(instanceId > 0, "instanceId must be positive and at least 1 (0 is invalid)");
            return _validMask.IsSet(instanceId);
        }
    }
}