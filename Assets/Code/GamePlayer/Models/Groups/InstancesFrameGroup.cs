using System;
using BH.SDK.Rules;
using BH.Shared.Transforms;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    public struct InstancesFrameGroup : IDisposable
    {
        public NativeArray<bool> LocalVisibleMasks;
        public NativeArray<bool> GlobalVisibleMasks;
        
        // 2 array, 2 jobs, parenting requires precalculation in 1 job
        public NativeArray<RectTransform2D> LocalTransforms;
        public NativeArray<RectTransform2D> GlobalTransforms;

        public RectTransform2D CameraTransform
        {
            get => LocalTransforms[IdRules.CameraInstanceIndex];
            set => LocalTransforms[IdRules.CameraInstanceIndex] = value;
        }
        public bool CameraVisible
        {
            get => LocalVisibleMasks[IdRules.CameraInstanceIndex];
            set => LocalVisibleMasks[IdRules.CameraInstanceIndex] = value;
        }

        public InstancesFrameGroup(int maxInstances)
        {
            LocalVisibleMasks = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            GlobalVisibleMasks = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            LocalTransforms = new NativeArray<RectTransform2D>(maxInstances, Allocator.Persistent);
            GlobalTransforms = new NativeArray<RectTransform2D>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            LocalVisibleMasks.Dispose();
            GlobalVisibleMasks.Dispose();
            LocalTransforms.Dispose();
            GlobalTransforms.Dispose();
        }
    }
}