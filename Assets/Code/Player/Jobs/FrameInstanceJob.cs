using BH.Player.Models;
using BH.Player.Models.Data;
using BH.Player.Utils;
using BH.Shared;
using BHSDK.Models.Base;
using Core.Models;
using Core.Models.Data;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile]
    public struct FrameInstanceJob : IJobParallelFor
    {
        [ReadOnly] public int Frame;
        [ReadOnly] public float Time;
        [ReadOnly] public float LayerCoefficient;
        
        [ReadOnly] public FrameIdsData IdsData;
        public FrameInstanceData InstanceData;
        public FrameTextureInstanceData TextureInstanceData;
        
        public CameraContext CameraContext;
        public ThemeMatrix ThemeMatrix;
        
        [ReadOnly] public NativeList<int> TextureIndex2MaterialId;
        public FastNoise Noise;
        
        [ReadOnly] public NativeHashMap<int, int> Id2ParentId;
        [ReadOnly] public ObjectsData ObjectsData;
        [ReadOnly] public TextureObjectsData TextureObjectsData;
        
        public void Execute(int index)
        {
            var id = IdsData.Ids[index];
            var pid = Id2ParentId[id];
            var pIndex = IdsData.Id2FrameIndex[pid];
            InstanceData.ParentFrameIndexes[index] = pIndex;
            
            var objectInstance = ObjectsData.Objects[id];
            var textureObjectInstance = TextureObjectsData.TextureObjects[id];
            var posSlice = ObjectsData.PosInstance.GetSlice(id);
            var rotSlice = ObjectsData.RotInstance.GetSlice(id);
            var scaSlice = ObjectsData.ScaInstance.GetSlice(id);
            var clrSlice = TextureObjectsData.ClrInstance.GetSlice(id);
            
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
            
            InstanceData.Transforms[index] = transform;
            InstanceData.VisibleMask[index] = objectInstance.Visible;
            TextureInstanceData.TexturesClr[index] = FrameInstanceMath.GetClr(Frame, Time, ref clrSlice, ref Noise, ref ThemeMatrix);
            TextureInstanceData.MaterialIds[index] = TextureIndex2MaterialId[textureObjectInstance.TextureIndex];
            
            #if DEBUG
            InstanceData.DebugNames[index] = objectInstance.DebugName;
            #endif
        }
    }
}