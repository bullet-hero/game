using System;
using System.Collections.Generic;
using System.Linq;
using BH.GameEditor.Base;
using BH.Shared.Utils;
using UnityEngine;

using Pool = UnityEngine.Pool.ObjectPool<BH.GameEditor.Base.ILevelOperation>;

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
                pool.Dispose();
            _pools.Clear();
        }

        public object Get(Type type) => _pools[type].Get();
        public TOperation Get<TOperation>() where TOperation : class, ILevelOperation
            => (TOperation)_pools[typeof(TOperation)].Get();
        
        public void Release(Type type, ILevelOperation value) => _pools[type].Release(value);
        public void Release(ILevelOperation operation) => _pools[operation.GetType()].Release(operation);
        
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