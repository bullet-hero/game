using System;
using System.Collections.Generic;
using BHSDK.Models.Base;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Resources;

namespace Core.Services
{
    public class ResourceRegistry : IDisposable
    {
        private readonly Dictionary<string, ResourceDescriptor> _descriptors;
        
        public ResourceRegistry(int initialCapacity = 16)
        {
            _descriptors = new Dictionary<string, ResourceDescriptor>(initialCapacity);
        }
        public void Dispose()
        {
            
        }

        public void Add(ResourceKey resourceKey, object obj)
        {
            var descriptor = new ResourceDescriptor(resourceKey, obj);
            _descriptors.Add(resourceKey.Uri, descriptor);
        }
        public bool Remove(ResourceKey resourceKey)
        {
            return _descriptors.Remove(resourceKey.Uri);
        }
        public bool Remove(ResourceKey resourceKey, out object obj)
        {
            if (_descriptors.Remove(resourceKey.Uri, out var descriptor))
            {
                obj = descriptor.Object;
                return true;
            }
            obj = null;
            return false;
        }
        public void Clear()
        {
            _descriptors.Clear();
        }
        
        public object Get(ResourceKey resourceKey) => _descriptors[resourceKey.Uri].Object;
    }

    public struct ResourceDescriptor
    {
        public string Uri;
        public ResourceType Type;
        public ResourceUriType UriType;
        public object Object;

        public ResourceDescriptor(ResourceKey resourceKey, object obj)
        {
            Uri = resourceKey.Uri;
            Type = resourceKey.Type;
            UriType = resourceKey.UriType;
            Object = obj;
        }
    }
}