using System;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct TextInstancesGroup : IDisposable
    {
        public NativeHashMap<int, TextInstance> TextInstances;
        public NativeHashMap<int, FixedString512Bytes> Texts;
        public NativeListedHashMap<int, ColorKeyState> ClrStates;
        public NativeListedHashMap<int, FloatKeyState> FontSizeStates;
        
        public void Dispose()
        {
            TextInstances.Dispose();
            Texts.Dispose();
            ClrStates.Dispose();
            FontSizeStates.Dispose();
        }
    }
}