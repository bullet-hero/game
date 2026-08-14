using System;
using System.Collections.Generic;
using BH.Core.Models.Primitives;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Rules;

namespace BH.Core.Services.Registries
{
    public class ResourceRegistry : IDisposable
    {
        private readonly Dictionary<ResourceId, ResourceDescriptor> _descriptors;
        
        private int _resourceIdCounter;
        
        public IReadOnlyDictionary<ResourceId, ResourceDescriptor> Descriptors => _descriptors;
        
        public ResourceRegistry(int initialCapacity = 16)
        {
            _descriptors = new Dictionary<ResourceId, ResourceDescriptor>(initialCapacity);
            _resourceIdCounter = ResourceId.MinValueCounter;
        }
        public void Dispose()
        {
            _descriptors.Clear();
        }

        public ResourceId Add(string uri, ResourceUriType uriType, ResourceType type, object obj)
        {
            var newResourceId = new ResourceId(_resourceIdCounter++);
            var descriptor = new ResourceDescriptor(uri, uriType, type, obj);
            _descriptors.Add(newResourceId, descriptor);
            return newResourceId;
        }
        public bool Remove(ResourceId resourceId)
        {
            return _descriptors.Remove(resourceId);
        }
        public bool Remove(ResourceId resourceId, out ResourceDescriptor descriptor)
        {
            return _descriptors.Remove(resourceId, out descriptor);
        }
        public void Clear()
        {
            _descriptors.Clear();
        }
        
        public ResourceDescriptor GetDescriptor(ResourceId resourceId) => _descriptors[resourceId];
        
        public object Get(ResourceId resourceId) => _descriptors[resourceId].Object;
        public string GetUri(ResourceId resourceId) => _descriptors[resourceId].Uri;
        public ResourceUriType GetUriType(ResourceId resourceId) => _descriptors[resourceId].UriType;
        public ResourceType GetType(ResourceId resourceId) => _descriptors[resourceId].Type;
    }

    public struct ResourceDescriptor
    {
        public string Uri;
        public ResourceUriType UriType;
        public ResourceType Type;
        public object Object;

        public ResourceDescriptor(string uri, ResourceUriType uriType, ResourceType type, object obj)
        {
            Uri = uri;
            UriType = uriType;
            Type = type;
            Object = obj;
        }
    }
}