using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.GameEditor.Base;
using BH.Shared.Utils;
using UnityEngine.Assertions;
using UnityEngine.Pool;

namespace BH.GameEditor.Services
{
    public class OperationPool : IDisposable
    {
        private readonly LevelStateBuilder _builder;
        private readonly Dictionary<Type, ObjectPool<LevelEditorOperation>> _pools;
        
        private static readonly Type[] OperationTypes;

        static OperationPool()
        {
            OperationTypes = ReflectionUtils.GetImplementations<LevelEditorOperation>().ToArray();
        }
        public OperationPool(LevelEditorSettings levelEditorSettings, LevelStateBuilder builder)
        {
            _builder = builder ?? throw new ArgumentNullException(nameof(builder));
            
            _pools = new Dictionary<Type, ObjectPool<LevelEditorOperation>>(OperationTypes.Length);
            foreach (var type in OperationTypes)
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

        public LevelEditorOperation Get(Type type) => _pools[type].Get();
        public TOperation Get<TOperation>() where TOperation : LevelEditorOperation
            => (TOperation)_pools[typeof(TOperation)].Get();

        public void Release(LevelEditorOperation operation)
        {
            var pool = _pools[operation.GetType()];
            pool.Release(operation);
        }
        
        private ObjectPool<LevelEditorOperation> CreatePool(Type type, int defaultCapacity = 10, int maxSize = 10000)
        {
            Assert.IsTrue(typeof(LevelEditorOperation).IsAssignableFrom(type));

            return new ObjectPool<LevelEditorOperation>(OnCreate, null, OnRelease, OnDestroy,
                DebugUtils.IsDebug(), defaultCapacity, maxSize);
            
            LevelEditorOperation OnCreate()
            {
                var operation = (LevelEditorOperation)Activator.CreateInstance(type);
                operation.Construct(_builder);
                return operation;
            }

            void OnRelease(LevelEditorOperation operation) => operation.Reset();
            void OnDestroy(LevelEditorOperation operation) => operation.Dispose();
        }
    }
}