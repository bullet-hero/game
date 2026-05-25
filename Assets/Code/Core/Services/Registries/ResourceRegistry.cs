using System;
using System.Collections.Generic;
using BH.SDK.Models.Enum.Resources;
using BH.SDK.Rules;

namespace BH.Core.Services.Registries
{
    public class ResourceRegistry : IDisposable
    {
        private readonly Dictionary<int, ResourceDescriptor> _descriptors;
        
        private int _resourceIdCounter;
        
        public IReadOnlyDictionary<int, ResourceDescriptor> Descriptors => _descriptors;
        
        public ResourceRegistry(int initialCapacity = 16)
        {
            _descriptors = new Dictionary<int, ResourceDescriptor>(initialCapacity);
            _resourceIdCounter = IdRules.MinResourceIdCounter;
        }
        public void Dispose()
        {
            _descriptors.Clear();
        }

        public int Add(string uri, ResourceUriType uriType, ResourceType type, object obj)
        {
            var newResourceId = _resourceIdCounter++;
            var descriptor = new ResourceDescriptor(uri, uriType, type, obj);
            _descriptors.Add(newResourceId, descriptor);
            return newResourceId;
        }
        public bool Remove(int resourceId)
        {
            return _descriptors.Remove(resourceId);
        }
        public bool Remove(int resourceId, out ResourceDescriptor descriptor)
        {
            return _descriptors.Remove(resourceId, out descriptor);
        }
        public void Clear()
        {
            _descriptors.Clear();
        }
        
        public object Get(int resourceId) => _descriptors[resourceId].Object;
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