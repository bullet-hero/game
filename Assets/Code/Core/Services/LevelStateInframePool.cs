using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using UnityEngine;
using UnityEngine.Assertions;

namespace BH.Core.Services
{
    public class LevelStateInframePool
    {
        private int _inframeIdCounter;
        private readonly HashSet<ObjectId> _used;
        private readonly Queue<ObjectId> _free;
        
        public LevelStateInframePool(ResourceSettings resourceSettings)
        {
            _inframeIdCounter = ObjectId.MaxInframeValue;
            _used = new HashSet<ObjectId>(resourceSettings.InframeCapacity);
            _free = new Queue<ObjectId>(resourceSettings.InframeCapacity);
        }

        public ObjectId Get()
        {
            if (_free.Count > 0)
            {
                var objectId = _free.Dequeue();
                _used.Add(objectId);
                return objectId;
            }
            {
                var objectId = new ObjectId(_inframeIdCounter--);
                _used.Add(objectId);
                return objectId;
            }
        }
        public void Return(ObjectId objectId)
        {
            Assert.IsTrue(objectId.IsInframe());
            if (_used.Remove(objectId))
            {
                _free.Enqueue(objectId);
            }
        }
    }
}