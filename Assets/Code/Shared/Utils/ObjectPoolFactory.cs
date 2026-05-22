using System;
using UnityEngine;
using UnityEngine.Pool;
using Object = UnityEngine.Object;

namespace BH.Shared.Utils
{
    public static class ObjectPoolFactory
    {
        public static ObjectPool<T> CreateDefault<T>(int defaultCapacity = 10, 
            int maxSize = 10000, bool collectionCheck = true) where T : class, new()
        {
            var pool = new ObjectPool<T>(Create, null, null,
                null, collectionCheck, defaultCapacity, maxSize);
            return pool;
            
            T Create() => new();
        }
        public static ObjectPool<T> CreateDefault<T>(Func<T> onCreate, int defaultCapacity = 10, 
            int maxSize = 10000, bool collectionCheck = true) where T : class
        {
            var pool = new ObjectPool<T>(onCreate, null, null,
                null, collectionCheck, defaultCapacity, maxSize);
            return pool;
        }
        public static ObjectPool<T> CreateDefault<T>(Func<T> onCreate, Action<T> onGet = null, Action<T> onRelease = null,
            int defaultCapacity = 10, int maxSize = 10000, bool collectionCheck = true) where T : class
        {
            var pool = new ObjectPool<T>(onCreate, onGet, onRelease, null,
                collectionCheck, defaultCapacity, maxSize);
            return pool;
        }
        
        public static ObjectPool<T> CreateComponentOnlyCreate<T>(T prefab, 
            int defaultCapacity = 10, int maxSize = 10000, bool collectionCheck = true) 
            where T : Component
        {
            var pool = new ObjectPool<T>(Create, null, null,
                null, collectionCheck, defaultCapacity, maxSize);
            return pool;

            T Create() => Object.Instantiate(prefab);
        }
        public static ObjectPool<T> CreateComponentToggleGo<T>(T prefab, 
            int defaultCapacity = 10, int maxSize = 10000, bool collectionCheck = true) 
            where T : Component
        {
            var pool = new ObjectPool<T>(Create, EnableGo, DisableGo,
                null, collectionCheck, defaultCapacity, maxSize);
            return pool;

            T Create() => Object.Instantiate(prefab);
            void EnableGo(T component) => component.gameObject.SetActive(true);
            void DisableGo(T component) => component.gameObject.SetActive(false);
        }
        public static ObjectPool<T> CreateComponentToggleGoAndDestroy<T>(T prefab, 
            int defaultCapacity = 10, int maxSize = 10000, bool collectionCheck = true) 
            where T : Component
        {
            var pool = new ObjectPool<T>(Create, EnableGo, DisableGo,
                DestroyGo, collectionCheck, defaultCapacity, maxSize);
            return pool;

            T Create() => Object.Instantiate(prefab);
            void EnableGo(T component) => component.gameObject.SetActive(true);
            void DisableGo(T component) => component.gameObject.SetActive(false);
            void DestroyGo(T component)
            {
                if (!component || !component.gameObject) return;
                Object.Destroy(component.gameObject);
            }
        }
    }
}