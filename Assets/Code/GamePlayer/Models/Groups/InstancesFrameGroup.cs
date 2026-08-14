using System;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Rules;
using BH.Shared.Transforms;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    public struct InstancesFrameGroup : IDisposable
    {
        public NativeArray<ObjectType> FrameObjectTypes;
        public NativeArray<bool> LocalActiveMasks;
        public NativeArray<bool> GlobalActiveMasks;
        
        // 2 array, 2 jobs, parenting requires precalculation in 1 job
        public NativeArray<RectTransform2D> LocalTransforms;
        public NativeArray<RectTransform2D> GlobalTransforms;

        public RectTransform2D CameraTransform
        {
            get => LocalTransforms[FrameIndex.Camera];
            set => LocalTransforms[FrameIndex.Camera] = value;
        }
        public bool CameraActive
        {
            get => LocalActiveMasks[FrameIndex.Camera];
            set => LocalActiveMasks[FrameIndex.Camera] = value;
        }

        public InstancesFrameGroup(int maxInstances)
        {
            FrameObjectTypes = new NativeArray<ObjectType>(maxInstances, Allocator.Persistent);
            LocalActiveMasks = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            GlobalActiveMasks = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            LocalTransforms = new NativeArray<RectTransform2D>(maxInstances, Allocator.Persistent);
            GlobalTransforms = new NativeArray<RectTransform2D>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            FrameObjectTypes.Dispose();
            LocalActiveMasks.Dispose();
            GlobalActiveMasks.Dispose();
            LocalTransforms.Dispose();
            GlobalTransforms.Dispose();
        }
    }
}