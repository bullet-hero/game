using System;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Shared.Collections;
using BH.Shared.Transforms;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct InstancesGroup : IDisposable
    {
        public NativeHashMap<int, Instance> Instances;
        public NativeListedHashMap<int, Float2KeyState> Positions;
        public NativeListedHashMap<int, IntKeyState> Layers;
        public NativeListedHashMap<int, FloatKeyState> Rotations;
        public NativeListedHashMap<int, Float2KeyState> Scales;
        public NativeListedHashMap<int, Float2KeyState> Sizes;
        public NativeListedHashMap<int, Float2KeyState> AnchorsMin;
        public NativeListedHashMap<int, Float2KeyState> AnchorsMax;
        public NativeListedHashMap<int, Float2KeyState> Pivots;

        public void SetInframe(int objectId, RectTransform2D transform)
        {
            Positions.SetElement(objectId, 0, new Float2KeyState(transform.position));
            Layers.SetElement(objectId, 0, new IntKeyState((int)transform.layer));
            Rotations.SetElement(objectId, 0, new FloatKeyState(transform.rotation));
            Scales.SetElement(objectId, 0, new Float2KeyState(transform.scale));
            Sizes.SetElement(objectId, 0, new Float2KeyState(transform.size));
            AnchorsMin.SetElement(objectId, 0, new Float2KeyState(transform.anchorMin));
            AnchorsMax.SetElement(objectId, 0, new Float2KeyState(transform.anchorMax));
            Pivots.SetElement(objectId, 0, new Float2KeyState(transform.pivot));
        }
        
        public void Dispose()
        {
            Instances.Dispose();
            Positions.Dispose();
            Layers.Dispose();
            Rotations.Dispose();
            Scales.Dispose();
            Sizes.Dispose();
            AnchorsMin.Dispose();
            AnchorsMax.Dispose();
            Pivots.Dispose();
        }
    }
}