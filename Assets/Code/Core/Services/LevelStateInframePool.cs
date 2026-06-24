using System.Collections.Generic;
using BH.SDK.Rules;
using UnityEngine;
using UnityEngine.Assertions;

namespace BH.Core.Services
{
    public class LevelStateInframePool
    {
        private int _inframeIdCounter;
        private readonly HashSet<int> _used;
        private readonly Queue<int> _free;
        
        public LevelStateInframePool(ResourceSettings resourceSettings)
        {
            _inframeIdCounter = IdRules.MaxInframeObjectIdCounter;
            _used = new HashSet<int>(resourceSettings.InframeCapacity);
            _free = new Queue<int>(resourceSettings.InframeCapacity);
        }

        public int Get()
        {
            if (_free.Count > 0)
            {
                var objectId = _free.Dequeue();
                _used.Add(objectId);
                return objectId;
            }
            {
                var objectId = _inframeIdCounter--;
                _used.Add(objectId);
                return objectId;
            }
        }
        public void Return(int objectId)
        {
            Assert.IsTrue(objectId <= IdRules.MaxInframeObjectIdCounter);
            if (_used.Remove(objectId))
            {
                _free.Enqueue(objectId);
            }
        }
    }
}