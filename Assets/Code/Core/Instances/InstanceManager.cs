using System.Collections.Generic;
using UnityEngine;

namespace Core.Instances
{
    public class InstanceManager
    {
        public readonly int MaxInstances;
        private readonly InstanceHandle[] _handles;
        private readonly Queue<int> _freeIds;
        
        private int nextId;

        public InstanceManager(int maxInstances)
        {
            Debug.Assert(maxInstances > 0, "maxInstances must be positive");
            Debug.Assert(maxInstances <= 16777216, "maxInstances can't be larger than 16,777,216 (2^24), other 8 bytes for generation");
            
            MaxInstances = maxInstances;
            _handles = new InstanceHandle[MaxInstances];
            _freeIds = new Queue<int>(MaxInstances);
        }

        public int AllocateInstanceId(string tempObject = "temp object")
        {
            int id, generation;

            if (_freeIds.Count != 0)
            {
                id = _freeIds.Dequeue();

                ref var handleRef = ref _handles[id];
                handleRef.Generation++;
                handleRef.TempObject = tempObject;
                
                generation = handleRef.Generation;
            }
            else if (nextId < MaxInstances)
            {
                id = ++nextId; // 0 is not valid
                generation = 1;
                
                ref var handleRef = ref _handles[id];
                handleRef.Id = id;
                handleRef.Generation = 1;
                handleRef.TempObject = tempObject;
            }
            else
            {
                return -1;
            }

            var instanceId = EncodeInstanceId(id, generation);
            return instanceId;
        }
        public void ReleaseInstanceId(int instanceId)
        {
            var id = instanceId & 0xFFFFFF;
            ref var handleRef = ref _handles[id];
            
            if (!handleRef.IsValid()) return;
            // refCount--, next if == 0 - do next
            
            _freeIds.Enqueue(id);
            handleRef.TempObject = null;
        }

        public int EncodeInstanceId(int id, int generation)
        {
            // older bits: generation, smaller bits: id
            return (generation << 24) | (id & 0xFFFFFF);
        }

        public string GetInstance(int instanceId)
        {
            var id = instanceId & 0xFFFFFF;
            var generation = (instanceId >> 24) & 0xFF;

            if (id < 0 || id >= MaxInstances)
                return null;
            
            ref var handleRef = ref _handles[id];
            
            if (!handleRef.IsValid() || handleRef.Generation != generation)
                return null;
            
            return handleRef.TempObject;
        }
    }
}