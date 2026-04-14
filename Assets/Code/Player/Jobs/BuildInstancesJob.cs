using BH.Player.Models;
using BH.Player.Utils;
using BH.Shared;
using BH.Shared.Extensions;
using BHSDK.Models.Base;
using Core.Models.Groups;
using Unity.Collections;
using Unity.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct BuildInstancesJob : IJobParallelFor
    {
        [ReadOnly] public LevelFrameData Data;
        [ReadOnly] public float LayerCoefficient;
        
        public LevelFrameState State;
        
        [ReadOnly] public FastNoise Noise;
        [ReadOnly] public NativeHashMap<int, int> Id2ParentId;
        [ReadOnly] public ObjectsGroup ObjectsGroup;
        [ReadOnly] public TextureObjectsGroup TextureObjects;
        
        public void Execute(int index)
        {
            var id = State.FrameIds.Ids[index];
            var pid = Id2ParentId[id];
            var pIndex = State.FrameIds.Id2FrameIndex[pid];
            State.FrameInstances.ParentFrameIndexes[index] = pIndex;
            
            var objectInstance = ObjectsGroup.Instances[id];
            var textureObjectInstance = TextureObjects.TextureInstances[id];
            var posSlice = ObjectsGroup.PosStates.GetSlice(id);
            var rotSlice = ObjectsGroup.RotStates.GetSlice(id);
            var scaSlice = ObjectsGroup.ScaStates.GetSlice(id);
            var clrSlice = TextureObjects.ClrStates.GetSlice(id);
            
            var transform = new InstanceTransform
            {
                Rot = FrameInstanceMath.GetRot(Data.Frame, Data.Time, ref rotSlice, ref Noise),
                Sca = FrameInstanceMath.GetSca(Data.Frame, Data.Time, ref scaSlice, ref Noise),
                LayerZ = objectInstance.Layer * LayerCoefficient,
            };
            
            FrameInstanceMath.GetPos(Data.Frame, Data.Time, objectInstance.Pivot, transform.Sca,
                ref posSlice, ref Noise, out transform.Pos, out transform.Anchor);
            
            if (pid == Object.CameraObjectId) // camera applied to transform here, it's faster
                transform.Pos += State.Camera.Value.GetCameraOffset(transform.Anchor);
            
            State.FrameInstances.LocalTransforms[index] = transform;
            State.FrameInstances.VisibleMask[index] = objectInstance.Visible;

            // Yes, very bad code, but if use it only in readonly, it's kinda safe
            ref var themeThemeRef = ref State.FrameTheme.GetUnsafeReadOnlyRef();
            State.FrameTextureInstances.TexturesClr[index] = 
                FrameInstanceMath.GetClr(Data.Frame, Data.Time, ref clrSlice, ref Noise, ref themeThemeRef);
            State.FrameTextureInstances.MaterialIds[index] = 
                TextureObjects.TextureIndex2MaterialId[textureObjectInstance.TextureIndex];
            
            #if DEBUG
            State.FrameInstances.DebugNames[index] = objectInstance.DebugName;
            #endif
        }
    }
}