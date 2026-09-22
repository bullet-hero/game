using System;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using Unity.Collections;
using BH.Core.Utils;

namespace BH.Core.Models.Groups
{
    public struct RectInstancesGroup : IDisposable
    {
        public NativeHashMap<ObjectId, RectInstance> Instances;
        public NativeHashMap<ObjectId, ObjectType> ObjectTypes;
        public NativeHashMap<ObjectId, bool> Actives;
        public NativeHashMap<ObjectId, float> Layers;
        
        public NativeListedHashMap<ObjectId, Float2KeyState> Positions;
        public NativeListedHashMap<ObjectId, FloatKeyState> Rotations;
        public NativeListedHashMap<ObjectId, Float2KeyState> Scales;
        public NativeListedHashMap<ObjectId, Float2KeyState> Sizes;
        public NativeListedHashMap<ObjectId, Float2KeyState> AnchorsMin;
        public NativeListedHashMap<ObjectId, Float2KeyState> AnchorsMax;
        public NativeListedHashMap<ObjectId, Float2KeyState> Pivots;

        public void AddDefault(RectObject rectObject, ObjectType objectType, int framerate)
        {
            var instance = new RectInstance(rectObject, framerate);
            
            var positions = rectObject.Positions.Select(key => new Float2KeyState(key, framerate));
            var rotations = rectObject.Rotations.Select(key => new FloatKeyState(key, framerate));
            var scales = rectObject.Scales.Select(key => new Float2KeyState(key, framerate));
            var sizes = rectObject.Sizes.Select(key => new Float2KeyState(key, framerate));
            var anchorsMin = rectObject.AnchorsMin.Select(key => new Float2KeyState(key, framerate));
            var anchorsMax = rectObject.AnchorsMax.Select(key => new Float2KeyState(key, framerate));
            var pivots = rectObject.Pivots.Select(key => new Float2KeyState(key, framerate));
            
            Instances.Add(rectObject.ObjectId, instance);
            ObjectTypes.Add(rectObject.ObjectId, objectType);
            Actives.Add(rectObject.ObjectId, rectObject.Active);
            Layers.Add(rectObject.ObjectId, rectObject.Layer);
            
            Positions.AddRange(rectObject.ObjectId, positions, rectObject.Positions.Count);
            Rotations.AddRange(rectObject.ObjectId, rotations, rectObject.Rotations.Count);
            Scales.AddRange(rectObject.ObjectId, scales, rectObject.Scales.Count);
            Sizes.AddRange(rectObject.ObjectId, sizes, rectObject.Sizes.Count);
            AnchorsMin.AddRange(rectObject.ObjectId, anchorsMin, rectObject.AnchorsMin.Count);
            AnchorsMax.AddRange(rectObject.ObjectId, anchorsMax, rectObject.AnchorsMax.Count);
            Pivots.AddRange(rectObject.ObjectId, pivots, rectObject.Pivots.Count);
        }
        public void AddInframe(ObjectId objectId, ObjectType type, bool visible, RectTransform2D transform)
        {
            Instances.Add(objectId, RectInstance.DefaultInframe);
            ObjectTypes.Add(objectId, type);
            Actives.Add(objectId, visible);
            Layers.Add(objectId, transform.layer);
            
            Positions.Add(objectId, new Float2KeyState(transform.position));
            Rotations.Add(objectId, new FloatKeyState(transform.rotation));
            Scales.Add(objectId, new Float2KeyState(transform.scale));
            Sizes.Add(objectId, new Float2KeyState(transform.size));
            AnchorsMin.Add(objectId, new Float2KeyState(transform.anchorMin));
            AnchorsMax.Add(objectId, new Float2KeyState(transform.anchorMax));
            Pivots.Add(objectId, new Float2KeyState(transform.pivot));
        }
        public void SetInframe(ObjectId objectId, RectTransform2D transform)
        {
            Layers[objectId] = transform.layer;
            
            Positions.SetElement(objectId, 0, new Float2KeyState(transform.position));
            Rotations.SetElement(objectId, 0, new FloatKeyState(transform.rotation));
            Scales.SetElement(objectId, 0, new Float2KeyState(transform.scale));
            Sizes.SetElement(objectId, 0, new Float2KeyState(transform.size));
            AnchorsMin.SetElement(objectId, 0, new Float2KeyState(transform.anchorMin));
            AnchorsMax.SetElement(objectId, 0, new Float2KeyState(transform.anchorMax));
            Pivots.SetElement(objectId, 0, new Float2KeyState(transform.pivot));
        }
        // RectInstance.startFrame/endFrame/startTime/endTime is a standalone cache, set once at
        // AddDefault - FrameMath.GetGlobalFloat2 reads it (instance.GetStartFrame()) instead of
        // RectObject.Span directly, so any operation that moves or resizes an object's span (drag on
        // LevelTimelineView, the inspector's span field) must call this to keep the cache in sync -
        // otherwise the simulation keeps evaluating keyframes against the OLD range, which can
        // compute an out-of-range local frame (ToLocalFrame asserts >= FrameRules.MinFrame) the moment the object is
        // dragged to start earlier than its stale cached startFrame.
        public void SetFrameRange(ObjectId objectId, in FrameSpan span, int framerate)
        {
            Instances[objectId] = new RectInstance(span.StartFrame, span.EndFrame,
                FrameUtils.ToTime(span.StartFrame, framerate), FrameUtils.ToTime(span.EndFrame, framerate));
        }
        public void Remove(ObjectId objectId)
        {
            Instances.Remove(objectId);
            ObjectTypes.Remove(objectId);
            Actives.Remove(objectId);
            Layers.Remove(objectId);
            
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
            Instances = new NativeHashMap<ObjectId, RectInstance>(instancesCapacity, Allocator.Persistent);
            ObjectTypes = new NativeHashMap<ObjectId, ObjectType>(instancesCapacity, Allocator.Persistent);
            Actives = new NativeHashMap<ObjectId, bool>(instancesCapacity, Allocator.Persistent);
            Layers = new NativeHashMap<ObjectId, float>(instancesCapacity, Allocator.Persistent);
            
            Positions = new NativeListedHashMap<ObjectId, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            Rotations = new NativeListedHashMap<ObjectId, FloatKeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            Scales = new NativeListedHashMap<ObjectId, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            Sizes = new NativeListedHashMap<ObjectId, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            AnchorsMin = new NativeListedHashMap<ObjectId, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            AnchorsMax = new NativeListedHashMap<ObjectId, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            Pivots = new NativeListedHashMap<ObjectId, Float2KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
        }
        // The mirror of Shrink, and the reason the estimate is measured rather than guessed: these
        // eleven collections are keyed by the same ObjectIds and grow together, so one pass over
        // the model sizes all of them at once - see Core's LevelCapacityEstimate.

        /// <summary> Reserves what one level's objects will occupy, on top of what is held now. </summary>
        public void EnsureCapacity(in LevelCapacityEstimate estimate)
        {
            var objects = Instances.Count + estimate.Objects;

            EnsureMapCapacity(ref Instances, objects);
            EnsureMapCapacity(ref ObjectTypes, objects);
            EnsureMapCapacity(ref Actives, objects);
            EnsureMapCapacity(ref Layers, objects);

            Positions.EnsureCapacity(objects, Positions.TotalElements + estimate.Positions);
            Rotations.EnsureCapacity(objects, Rotations.TotalElements + estimate.Rotations);
            Scales.EnsureCapacity(objects, Scales.TotalElements + estimate.Scales);
            Sizes.EnsureCapacity(objects, Sizes.TotalElements + estimate.Sizes);
            AnchorsMin.EnsureCapacity(objects, AnchorsMin.TotalElements + estimate.AnchorsMin);
            AnchorsMax.EnsureCapacity(objects, AnchorsMax.TotalElements + estimate.AnchorsMax);
            Pivots.EnsureCapacity(objects, Pivots.TotalElements + estimate.Pivots);
        }

        internal static void EnsureMapCapacity<TKey, TValue>(ref NativeHashMap<TKey, TValue> map, int capacity)
            where TKey : unmanaged, System.IEquatable<TKey> where TValue : unmanaged
        {
            if (capacity > map.Capacity) map.Capacity = capacity;
        }

        // THE ONE GROUP WHERE THIS IS WORTH ANYTHING, and the measurement says so: 54 754 objects
        // cost ~17.6 MB of Persistent allocations across these eleven collections, and none of it
        // came back when the level closed. Called at a lifetime boundary only - see LevelState.Shrink.
        public void Shrink()
        {
            Instances.TrimExcess();
            ObjectTypes.TrimExcess();
            Actives.TrimExcess();
            Layers.TrimExcess();

            Positions.TrimExcess();
            Rotations.TrimExcess();
            Scales.TrimExcess();
            Sizes.TrimExcess();
            AnchorsMin.TrimExcess();
            AnchorsMax.TrimExcess();
            Pivots.TrimExcess();
        }

        public void Dispose()
        {
            Instances.Dispose();
            ObjectTypes.Dispose();
            Actives.Dispose();
            Layers.Dispose();
            
            Positions.Dispose();
            Rotations.Dispose();
            Scales.Dispose();
            Sizes.Dispose();
            AnchorsMin.Dispose();
            AnchorsMax.Dispose();
            Pivots.Dispose();
        }
    }
}