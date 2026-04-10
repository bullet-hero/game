using System;
using BHSDK.Models.Objects;
using Core.Models.Interfaces;
using Core.Models.Keyframes;
using Unity.Collections;

namespace Core.Models.Objects
{
    public struct TextureObjectInstance : IObjectInstance, IDisposable
    {
        public bool Collider;
        public int TextureIndex;
        public NativeList<ClrInstance> Clr;
        
        public TextureObjectInstance(TextureObject textureObject, int framerate)
        {
            Collider = textureObject.Collider;
            TextureIndex = textureObject.TextureIndex;
            
            Clr = new NativeList<ClrInstance>(textureObject.Clr.Count, Allocator.Persistent);
            
            foreach (var clr in textureObject.Clr)
                Clr.Add(new ClrInstance(clr, framerate));
        }

        public void Dispose()
        {
            Clr.Dispose();
        }
    }
}