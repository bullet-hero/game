using BH.Player.Models;
using BH.Player.Models.Groups;
using BH.Player.Utils;
using BH.Shared;
using BHSDK.Models.Base;
using Core.Models;
using Core.Models.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile]
    public struct BuildInstancesJob : IJobParallelFor
    {
        [ReadOnly] public int Frame;
        [ReadOnly] public float Time;
        [ReadOnly] public float LayerCoefficient;
        
        [ReadOnly] public FrameIdsGroup IdsGroup;
        public FrameInstancesGroup InstancesGroup;
        public FrameTextureInstancesGroup TextureInstancesGroup;
        
        public CameraContext CameraContext;
        public ThemeMatrix ThemeMatrix;
        
        [ReadOnly] public NativeList<int> TextureIndex2MaterialId;
        public FastNoise Noise;
        
        [ReadOnly] public NativeHashMap<int, int> Id2ParentId;
        [ReadOnly] public ObjectsGroup ObjectsGroup;
        [ReadOnly] public TextureObjectsGroup TextureObjectsGroup;
        
        public void Execute(int index)
        {
            var id = IdsGroup.Ids[index];
            var pid = Id2ParentId[id];
            var pIndex = IdsGroup.Id2FrameIndex[pid];
            InstancesGroup.ParentFrameIndexes[index] = pIndex;
            
            var objectInstance = ObjectsGroup.Instances[id];
            var textureObjectInstance = TextureObjectsGroup.TextureInstances[id];
            var posSlice = ObjectsGroup.PosStates.GetSlice(id);
            var rotSlice = ObjectsGroup.RotStates.GetSlice(id);
            var scaSlice = ObjectsGroup.ScaStates.GetSlice(id);
            var clrSlice = TextureObjectsGroup.ClrStates.GetSlice(id);
            
            var transform = new InstanceTransform
            {
                Rot = FrameInstanceMath.GetRot(Frame, Time, ref rotSlice, ref Noise),
                Sca = FrameInstanceMath.GetSca(Frame, Time, ref scaSlice, ref Noise),
                LayerZ = objectInstance.Layer * LayerCoefficient,
            };
            
            FrameInstanceMath.GetPos(Frame, Time, objectInstance.Pivot, transform.Sca,
                ref posSlice, ref Noise, out transform.Pos, out transform.Anchor);
            
            if (pid == Object.CameraObjectId) // camera applied to transform here, it's faster
                transform.Pos += CameraContext.GetCameraOffset(transform.Anchor);
            
            InstancesGroup.Transforms[index] = transform;
            InstancesGroup.VisibleMask[index] = objectInstance.Visible;
            TextureInstancesGroup.TexturesClr[index] = FrameInstanceMath.GetClr(Frame, Time, ref clrSlice, ref Noise, ref ThemeMatrix);
            TextureInstancesGroup.MaterialIds[index] = TextureIndex2MaterialId[textureObjectInstance.TextureIndex];
            
            #if DEBUG
            InstancesGroup.DebugNames[index] = objectInstance.DebugName;
            #endif
        }
    }
}