using System;
using Core.Models.Objects;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct AudioGroup : IDisposable
    {
        public NativeHashMap<int, AudioTrackInstance> Instances;
        
        public void Dispose()
        {
            Instances.Dispose();
        }
    }
}