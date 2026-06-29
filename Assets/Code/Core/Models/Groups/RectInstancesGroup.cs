using System;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.Shared.Collections;
using BH.Shared.Transforms;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct RectInstancesGroup : IDisposable
    {
        public NativeHashMap<int, RectInstance> RectInstances;
        public NativeHashMap<int, ObjectType> ObjectTypes;
        public NativeHashMap<int, bool> Visibles;
        
        public NativeListedHashMap<int, Float2KeyState> Positions;
        public NativeListedHashMap<int, FloatKeyState> Layers;
        public NativeListedHashMap<int, FloatKeyState> Rotations;
        public NativeListedHashMap<int, Float2KeyState> Scales;
        public NativeListedHashMap<int, Float2KeyState> Sizes;
        public NativeListedHashMap<int, Float2KeyState> AnchorsMin;
        public NativeListedHashMap<int, Float2KeyState> AnchorsMax;
        public NativeListedHashMap<int, Float2KeyState> Pivots;

        public void AddDefault(RectObject rectObject, ObjectType objectType, int framerate)
        {
            var instance = new RectInstance(rectObject, framerate);
            
            var positions = rectObject.Positions.Select(key => new Float2KeyState(key, framerate));
            var layers = rectObject.Layers.Select(key => new FloatKeyState(key, framerate));
            var rotations = rectObject.Rotations.Select(key => new FloatKeyState(key, framerate));
            var scales = rectObject.Scales.Select(key => new Float2KeyState(key, framerate));
            var sizes = rectObject.Sizes.Select(key => new Float2KeyState(key, framerate));
            var anchorsMin = rectObject.AnchorsMin.Select(key => new Float2KeyState(key, framerate));
            var anchorsMax = rectObject.AnchorsMax.Select(key => new Float2KeyState(key, framerate));
            var pivots = rectObject.Pivots.Select(key => new Float2KeyState(key, framerate));
            
            RectInstances.Add(rectObject.ObjectId, instance);
            ObjectTypes.Add(rectObject.ObjectId, objectType);
            Visibles.Add(rectObject.ObjectId, rectObject.Visible);
            
            Positions.AddRange(rectObject.ObjectId, positions, rectObject.Positions.Count);
            Layers.AddRange(rectObject.ObjectId, layers, rectObject.Layers.Count);
            Rotations.AddRange(rectObject.ObjectId, rotations, rectObject.Rotations.Count);
            Scales.AddRange(rectObject.ObjectId, scales, rectObject.Scales.Count);
            Sizes.AddRange(rectObject.ObjectId, sizes, rectObject.Sizes.Count);
            AnchorsMin.AddRange(rectObject.ObjectId, anchorsMin, rectObject.AnchorsMin.Count);
            AnchorsMax.AddRange(rectObject.ObjectId, anchorsMax, rectObject.AnchorsMax.Count);
            Pivots.AddRange(rectObject.ObjectId, pivots, rectObject.Pivots.Count);
        }
        public void AddInframe(int objectId, ObjectType type, bool visible, RectTransform2D transform)
        {
            RectInstances.Add(objectId, RectInstance.DefaultInframe);
            ObjectTypes.Add(objectId, type);
            Visibles.Add(objectId, visible);
            
            Positions.Add(objectId, new Float2KeyState(transform.position));
            Layers.Add(objectId, new FloatKeyState(transform.layer));
            Rotations.Add(objectId, new FloatKeyState(transform.rotation));
            Scales.Add(objectId, new Float2KeyState(transform.scale));
            Sizes.Add(objectId, new Float2KeyState(transform.size));
            AnchorsMin.Add(objectId, new Float2KeyState(transform.anchorMin));
            AnchorsMax.Add(objectId, new Float2KeyState(transform.anchorMax));
            Pivots.Add(objectId, new Float2KeyState(transform.pivot));
        }
        public void SetInframe(int objectId, RectTransform2D transform)
        {
            Positions.SetElement(objectId, 0, new Float2KeyState(transform.position));
            Layers.SetElement(objectId, 0, new FloatKeyState(transform.layer));
            Rotations.SetElement(objectId, 0, new FloatKeyState(transform.rotation));
            Scales.SetElement(objectId, 0, new Float2KeyState(transform.scale));
            Sizes.SetElement(objectId, 0, new Float2KeyState(transform.size));
            AnchorsMin.SetElement(objectId, 0, new Float2KeyState(transform.anchorMin));
            AnchorsMax.SetElement(objectId, 0, new Float2KeyState(transform.anchorMax));
            Pivots.SetElement(objectId, 0, new Float2KeyState(transform.pivot));
        }
        public void Remove(int objectId)
        {
            RectInstances.Remove(objectId);
            ObjectTypes.Remove(objectId);
            Visibles.Remove(objectId);
            
            Positions.Remove(objectId);
            Layers.Remove(objectId);
            Rotations.Remove(objectId);
            Scales.Remove(objectId);
            Sizes.Remove(objectId);
            AnchorsMin.Remove(objectId);
            AnchorsMax.Remove(objectId);
            Pivots.Remove(objectId);
        }
        
        public RectInstancesGroup(int instancesCapacity, int keyframesCapacity)
        {
            RectInstances = new NativeHashMap<int, RectInstance>(instancesCapacity, Allocator.Persistent);
            ObjectTypes = new NativeHashMap<int, ObjectType>(instancesCapacity, Allocator.Persistent);
            Visibles = new NativeHashMap<int, bool>(instancesCapacity, Allocator.Persistent);
            
            Positions = new NativeListedHashMap<int, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            Layers = new NativeListedHashMap<int, FloatKeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            Rotations = new NativeListedHashMap<int, FloatKeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            Scales = new NativeListedHashMap<int, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            Sizes = new NativeListedHashMap<int, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            AnchorsMin = new NativeListedHashMap<int, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            AnchorsMax = new NativeListedHashMap<int, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            Pivots = new NativeListedHashMap<int, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            RectInstances.Dispose();
            ObjectTypes.Dispose();
            Visibles.Dispose();
            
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