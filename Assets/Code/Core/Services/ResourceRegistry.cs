using System;
using System.Collections.Generic;
using BHSDK.Models.Base;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Resources;
using UnityEngine;

namespace Core.Services
{
    public class ResourceRegistry : IDisposable
    {
        private readonly Dictionary<int, ResourceDescriptor> _descriptors;
        
        private int _resourceIdCounter;
        
        public ResourceRegistry(int initialCapacity = 16)
        {
            _descriptors = new Dictionary<int, ResourceDescriptor>(initialCapacity);
        }
        public void Dispose()
        {
            
        }

        public int Add(ResourceKey resourceKey, object obj)
        {
            var newResourceId = ++_resourceIdCounter;
            var descriptor = new ResourceDescriptor(resourceKey, obj);
            _descriptors.Add(newResourceId, descriptor);
            return newResourceId;
        }
        public bool Remove(int resourceId)
        {
            return _descriptors.Remove(resourceId);
        }
        public bool Remove(int resourceId, out ResourceDescriptor obj)
        {
            if (_descriptors.Remove(resourceId, out var descriptor))
            {
                obj = descriptor;
                return true;
            }
            obj = default;
            return false;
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