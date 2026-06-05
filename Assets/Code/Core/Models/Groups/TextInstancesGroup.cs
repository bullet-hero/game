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

        public TextInstancesGroup(int instanceCount, int keyframesCapacity)
        {
            TextInstances = new NativeHashMap<int, TextInstance>(instanceCount, Allocator.Persistent);
            Texts = new NativeHashMap<int, FixedString512Bytes>(instanceCount, Allocator.Persistent);
            ClrStates = new NativeListedHashMap<int, ColorKeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            FontSizeStates = new NativeListedHashMap<int, FloatKeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextInstances.Dispose();
            Texts.Dispose();
            ClrStates.Dispose();
            FontSizeStates.Dispose();
        }
    }
}