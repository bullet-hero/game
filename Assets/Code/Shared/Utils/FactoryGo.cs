using UnityEngine;

namespace BH.Shared.Utils
{
    public static class FactoryGo
    {
        public static Transform CreateContainer()
            => CreateContainer(null, Vector3.zero, Quaternion.identity, null);
        public static Transform CreateContainer(string name)
            => CreateContainer(name, Vector3.zero, Quaternion.identity, null);
        public static Transform CreateContainer(Transform parent)
            => CreateContainer(null, Vector3.zero, Quaternion.identity, parent);
        
        public static Transform CreateContainer(string name, Transform parent)
            => CreateContainer(name, Vector3.zero, Quaternion.identity, parent);
        public static Transform CreateContainer(Vector3 position, Transform parent)
            => CreateContainer(null, position, Quaternion.identity, parent);
        
        public static Transform CreateContainer(Vector3 position, Quaternion rotation, Transform parent) 
            => CreateContainer(null, position, rotation, parent);
        public static Transform CreateContainer(string name, Vector3 position, Transform parent) 
            => CreateContainer(name, position, Quaternion.identity, parent);
        public static Transform CreateContainer(string name, Vector3 position, Quaternion rotation) 
            => CreateContainer(name, position, rotation, null);
        
        public static Transform CreateContainer(string name, Vector3 position, Quaternion rotation, Transform parent)
        {
            var container = new GameObject(name);
            var transform = container.transform;
            transform.SetParent(parent);
            transform.position = position;
            transform.rotation = rotation;
            return transform;
        }
        
        
        public static Transform CreateLocalContainer()
            => CreateLocalContainer(null, Vector3.zero, Quaternion.identity, null);
        public static Transform CreateLocalContainer(string name)
            => CreateLocalContainer(name, Vector3.zero, Quaternion.identity, null);
        public static Transform CreateLocalContainer(Transform parent)
            => CreateLocalContainer(null, Vector3.zero, Quaternion.identity, parent);
        
        public static Transform CreateLocalContainer(string name, Transform parent)
            => CreateLocalContainer(name, Vector3.zero, Quaternion.identity, parent);
        public static Transform CreateLocalContainer(Vector3 position, Transform parent)
            => CreateLocalContainer(null, position, Quaternion.identity, parent);
        
        public static Transform CreateLocalContainer(Vector3 position, Quaternion rotation, Transform parent) 
            => CreateLocalContainer(null, position, rotation, parent);
        public static Transform CreateLocalContainer(string name, Vector3 position, Transform parent) 
            => CreateLocalContainer(name, position, Quaternion.identity, parent);
        public static Transform CreateLocalContainer(string name, Vector3 position, Quaternion rotation) 
            => CreateLocalContainer(name, position, rotation, null);
        
        public static Transform CreateLocalContainer(string name, Vector3 position, Quaternion rotation, Transform parent)
        {
            var container = new GameObject(name);
            var transform = container.transform;
            transform.SetParent(parent);
            transform.localPosition = position;
            transform.localRotation = rotation;
            return transform;
        }

        
        public static TComponent CreateComponent<TComponent>() where TComponent : Component
            => CreateComponent<TComponent>(null, Vector3.zero, Quaternion.identity, null);
        public static TComponent CreateComponent<TComponent>(string name) where TComponent : Component
            => CreateComponent<TComponent>(name, Vector3.zero, Quaternion.identity, null);
        public static TComponent CreateComponent<TComponent>(Transform parent) where TComponent : Component
            => CreateComponent<TComponent>(null, Vector3.zero, Quaternion.identity, parent);
        
        public static TComponent CreateComponent<TComponent>(string name, Transform parent) where TComponent : Component
            => CreateComponent<TComponent>(name, Vector3.zero, Quaternion.identity, parent);
        public static TComponent CreateComponent<TComponent>(Vector3 position, Transform parent) where TComponent : Component
            => CreateComponent<TComponent>(null, position, Quaternion.identity, parent);
        
        public static TComponent CreateComponent<TComponent>(Vector3 position, Quaternion rotation, Transform parent) where TComponent : Component 
            => CreateComponent<TComponent>(null, position, rotation, parent);
        public static TComponent CreateComponent<TComponent>(string name, Vector3 position, Transform parent) where TComponent : Component 
            => CreateComponent<TComponent>(name, position, Quaternion.identity, parent);
        public static TComponent CreateComponent<TComponent>(string name, Vector3 position, Quaternion rotation) where TComponent : Component 
            => CreateComponent<TComponent>(name, position, rotation, null);
        
        public static TComponent CreateComponent<TComponent>(string name, Vector3 position, Quaternion rotation, Transform parent) where TComponent : Component
        {
            var container = new GameObject(name);
            var transform = container.transform;
            transform.SetParent(parent);
            transform.position = position;
            transform.rotation = rotation;
            return container.AddComponent<TComponent>();
        }

        
        public static TComponent CreateLocalComponent<TComponent>() where TComponent : Component
            => CreateLocalComponent<TComponent>(null, Vector3.zero, Quaternion.identity, null);
        public static TComponent CreateLocalComponent<TComponent>(string name) where TComponent : Component
            => CreateLocalComponent<TComponent>(name, Vector3.zero, Quaternion.identity, null);
        public static TComponent CreateLocalComponent<TComponent>(Transform parent) where TComponent : Component
            => CreateLocalComponent<TComponent>(null, Vector3.zero, Quaternion.identity, parent);
        
        public static TComponent CreateLocalComponent<TComponent>(string name, Transform parent) where TComponent : Component
            => CreateLocalComponent<TComponent>(name, Vector3.zero, Quaternion.identity, parent);
        public static TComponent CreateLocalComponent<TComponent>(Vector3 position, Transform parent) where TComponent : Component
            => CreateLocalComponent<TComponent>(null, position, Quaternion.identity, parent);
        
        public static TComponent CreateLocalComponent<TComponent>(Vector3 position, Quaternion rotation, Transform parent) where TComponent : Component 
            => CreateLocalComponent<TComponent>(null, position, rotation, parent);
        public static TComponent CreateLocalComponent<TComponent>(string name, Vector3 position, Transform parent) where TComponent : Component 
            => CreateLocalComponent<TComponent>(name, position, Quaternion.identity, parent);
        public static TComponent CreateLocalComponent<TComponent>(string name, Vector3 position, Quaternion rotation) where TComponent : Component 
            => CreateLocalComponent<TComponent>(name, position, rotation, null);
        
        public static TComponent CreateLocalComponent<TComponent>(string name, Vector3 position, Quaternion rotation, Transform parent) where TComponent : Component
        {
            var container = new GameObject(name);
            var transform = container.transform;
            transform.SetParent(parent);
            transform.localPosition = position;
            transform.localRotation = rotation;
            return container.AddComponent<TComponent>();
        }
    }
}