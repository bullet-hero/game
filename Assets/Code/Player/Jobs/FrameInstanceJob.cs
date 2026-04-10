using BH.Player.Math;
using BH.Player.Models;
using BH.Player.Models.Data;
using BH.Shared;
using BHSDK.Models.Base;
using Core.Models;
using Core.Models.Objects;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct FrameInstanceJob : IJobParallelFor
    {
        [ReadOnly] public FrameIdData IdData;
        public FrameInstanceData InstanceData;
        public FrameTextureInstanceData TextureInstanceData;
        
        [ReadOnly] public NativeHashMap<int, int> Id2ParentId;
        [ReadOnly] public int Frame;
        [ReadOnly] public float Time;
        [ReadOnly] public float LayerCoefficient;
        
        public FastNoise Noise;
        public CameraContext CameraContext;
        public ThemeMatrix ThemeMatrix;
        
        [ReadOnly] public NativeHashMap<int, ObjectInstance> Objects;
        [ReadOnly] public NativeHashMap<int, TextureObjectInstance> TextureObjects;
        [ReadOnly] public NativeList<int> TextureIndex2MaterialId;
        
        public void Execute(int index)
        {
            var id = IdData.Ids[index];
            var pid = Id2ParentId[id];
            var pIndex = IdData.Id2FrameIndex[pid];
            InstanceData.ParentFrameIndexes[index] = pIndex;
            
            var objectInstance = Objects[id];
            var textureObjectInstance = TextureObjects[id];
            
            var transform = new InstanceTransform
            {
                Rot = FrameMath.GetRot(Frame, Time, ref objectInstance.Rot, ref Noise),
                Sca = FrameMath.GetSca(Frame, Time, ref objectInstance.Sca, ref Noise),
                LayerZ = objectInstance.Layer * LayerCoefficient,
            };
            
            FrameInstanceMath.GetPos(Frame, Time, objectInstance.Pivot, transform.Sca,
                ref objectInstance.Pos, ref Noise, out transform.Pos, out transform.Anchor);
            if (pid == Object.CameraId) // camera applied to transform here
                transform.Pos += CameraContext.GetCameraOffset(transform.Anchor); // TODO remove and make camera as InstanceTransform
            
            InstanceData.Transforms[index] = transform;
            InstanceData.VisibleMask[index] = objectInstance.Visible;
            TextureInstanceData.TexturesClr[index] = FrameMath.GetClr(Frame, Time, ref textureObjectInstance.Clr, ref Noise, ref ThemeMatrix);
            TextureInstanceData.MaterialIds[index] = TextureIndex2MaterialId[textureObjectInstance.TextureIndex];
        }
    }
}