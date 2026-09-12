using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models.SettingGroups;
using BH.Shared.Utils;
using UnityEngine.Assertions;
using UnityEngine.Pool;

namespace BH.GameEditor.Services
{
    public class OperationPool : IDisposable
    {
        private readonly LevelStateBuilder _builder;
        private readonly PrefabMaterializer _prefabMaterializer;
        private readonly GameEditorSettings _settings;
        private readonly Dictionary<Type, ObjectPool<LevelEditorOperation>> _pools;

        private static readonly Type[] OperationTypes;

        static OperationPool()
        {
            OperationTypes = ReflectionUtils.GetImplementations<LevelEditorOperation>().ToArray();
        }
        // TWO SETTINGS OBJECTS AND THEY ANSWER DIFFERENT QUESTIONS. The asset says how much this
        // pool allocates up front; the user's own say what the operations it hands out do - what a
        // new object measures, today. The second is passed straight through to every instance and is
        // never read here.
        public OperationPool(LevelEditorSettings levelEditorSettings, LevelStateBuilder builder,
            PrefabMaterializer prefabMaterializer, GameEditorSettings editorSettings)
        {
            _builder = builder ?? throw new ArgumentNullException(nameof(builder));
            _prefabMaterializer = prefabMaterializer ?? throw new ArgumentNullException(nameof(prefabMaterializer));
            _settings = editorSettings;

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

        // Children FIRST, and that ordering is the whole point: pool.Release runs OnRelease ->
        // operation.Reset(), and OpGroup.Reset() clears its child list, so anything read after that
        // point is empty and every child leaks out of the pool permanently. Depth-first, so a
        // nested group returns its own children before it is itself reset.
        public void Release(LevelEditorOperation operation)
        {
            if (operation is ICompositeOperation composite)
            {
                var children = composite.Children;
                for (var i = 0; i < children.Count; i++)
                    Release(children[i]);
            }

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
                operation.Construct(_builder, _prefabMaterializer, _settings);
                return operation;
            }

            void OnRelease(LevelEditorOperation operation) => operation.Reset();
            void OnDestroy(LevelEditorOperation operation) => operation.Dispose();
        }
    }
}