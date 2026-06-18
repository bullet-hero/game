using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Interfaces;
using BH.Shared.Utils;
using UnityEngine;

using Pool = UnityEngine.Pool.ObjectPool<BH.Core.Interfaces.ILevelOperation>;

namespace BH.GameEditor.Services
{
    public class OperationPool : IDisposable
    {
        public static readonly Type[] Types = ReflectionUtils.GetImplementations<ILevelOperation>().ToArray();

        private readonly Dictionary<Type, Pool> _pools;

        public OperationPool(LevelEditorSettings levelEditorSettings)
        {
            var types = Types;
            _pools = new Dictionary<Type, Pool>(types.Length);

            foreach (var type in types)
            {
                var pool = CreatePool(type, levelEditorSettings.OperationPoolCapacity);
                _pools.Add(type, pool);
            }
        }
        public void Dispose()
        {
            foreach (var pool in _pools.Values)
                pool.Clear();
            _pools.Clear();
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
            
            var pool = new Pool(PoolCreate, null, PoolRelease, PoolDestroy, 
                DebugUtils.IsDebug(), defaultCapacity, maxSize);
            
            return pool;
            
            ILevelOperation PoolCreate() => (ILevelOperation)Activator.CreateInstance(type);
            void PoolRelease(ILevelOperation operation) => operation.Reset();
            void PoolDestroy(ILevelOperation operation) => operation.Dispose();
        }
    }
}