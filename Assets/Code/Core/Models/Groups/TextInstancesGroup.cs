using System;
using BH.Shared.Collections;
using Core.Models.Instances;
using Core.Models.Keyframes;
using Core.Models.Values;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct TextInstancesGroup : IDisposable
    {
        public NativeHashMap<int, TextInstance> TextInstances;
        public NativeHashMap<int, FixedString512Bytes> Texts;
        public NativeListedHashMap<int, ScaState> SizeStates;
        public NativeListedHashMap<int, ClrState> ClrStates;
        public NativeListedHashMap<int, FloatKeyState> FontSizeStates;
        
        public void Dispose()
        {
            TextInstances.Dispose();
            Texts.Dispose();
            SizeStates.Dispose();
            ClrStates.Dispose();
            FontSizeStates.Dispose();
        }
    }
}