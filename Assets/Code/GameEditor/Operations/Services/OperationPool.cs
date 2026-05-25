using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Interfaces;
using BH.Shared.Utils;
using UnityEngine;

using Pool = UnityEngine.Pool.ObjectPool<BH.Core.Interfaces.ILevelOperation>;

namespace BH.GameEditor.Operations.Services
{
    public class OperationPool
    {
        public static readonly Type[] Types = ReflectionUtils.GetImplementations<ILevelOperation>().ToArray();

        private readonly Dictionary<Type, Pool> _pools;

        public OperationPool()
        {
            _pools = new Dictionary<Type, Pool>(Types.Length);

            foreach (var type in Types)
            {
                var pool = CreatePool(type);
                _pools.Add(type, pool);
            }
        }

        public TOperation Get<TOperation>() where TOperation : class, ILevelOperation
            => (TOperation)_pools[typeof(TOperation)].Get();
        
        public void Release<TOperation>(TOperation operation) where TOperation : class, ILevelOperation
            => _pools[typeof(TOperation)].Release(operation);
        
        public object Get(Type type) => _pools[type].Get();
        public void Release(Type type, ILevelOperation value) => _pools[type].Release(value);

        private static Pool CreatePool(Type type, int defaultCapacity = 10, int maxSize = 10000)
        {
            Debug.Assert(typeof(ILevelOperation).IsAssignableFrom(type));
            
            var pool = new Pool(PoolCreate, null, PoolRelease, null, 
                DebugUtils.IsDebug(), defaultCapacity, maxSize);
            
            return pool;
            
            ILevelOperation PoolCreate() => Activator.CreateInstance(type) as ILevelOperation;
            void PoolRelease(ILevelOperation operation) => operation.Reset();
        }
    }
}