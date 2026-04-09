using BH.Player.Components;
using BH.Player.Math;
using BH.Shared;
using BH.Shared.Collections;
using Core;
using Core.Models;
using Core.Models.Interfaces;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct FrameInstancesJob : IJobParallelFor
    {
        [ReadOnly] public NativeList<int> FrameIds;
        [ReadOnly] public NativeHashMap<int, int> Id2Index;
        [ReadOnly] public readonly int Frame;
        [ReadOnly] public readonly float Time;
        [ReadOnly] public readonly float LayerCoefficient;
        
        public FastNoise Noise;
        public CameraContext CameraContext;
        public ThemeMatrix ThemeMatrix;
        
        [ReadOnly] public NativeList<ObjectInstance> Objects;
        public NativeArray<bool> VisibleMask;
        
        [ReadOnly] public FlattenedList<PosInstance> PosInstances;
        [ReadOnly] public FlattenedList<RotInstance> RotInstances;
        [ReadOnly] public FlattenedList<ScaInstance> ScaInstances;
        public NativeArray<InstanceTransform> Transforms;
        
        [ReadOnly] public NativeList<TextureObjectInstance> TextureObjects;
        [ReadOnly] public NativeList<int> TextureIndex2MaterialId;
        public NativeArray<int> MaterialIds;
        
        [ReadOnly] public FlattenedList<ClrInstance> ClrInstances;
        public NativeArray<float4> TexturesClr;
        
        public FrameInstancesJob(LevelPlayerData data, LevelPlayerInstanceData instanceData,
            LevelInstance level, LevelPlayerSettings settings, int frame, float time)
        {
            FrameIds = instanceData.FrameIds;
            Id2Index = level.Id2Index;
            Frame = frame;
            Time = time;
            LayerCoefficient = settings.LayerCoefficient;
            
            Noise = data.Noise;
            CameraContext = data.CameraContext;
            ThemeMatrix = data.ThemeMatrix;
            
            Objects = level.Objects;
            VisibleMask = instanceData.VisibleMask;
            
            PosInstances = level.Pos;
            RotInstances = level.Rot;
            ScaInstances = level.Sca;
            Transforms = instanceData.Transforms;
            
            TextureObjects = level.TextureObjects;
            TextureIndex2MaterialId = data.TextureIndex2MaterialId;
            MaterialIds = instanceData.MaterialIds;

            ClrInstances = level.Clr;
            TexturesClr = instanceData.TexturesClr;
        }

        public void Execute(int index)
        {
            var instanceIndex = Id2Index[FrameIds[index]]; // TODO replace to something meaningful
            
            var objectInstance = Objects[instanceIndex];
            var textureObjectInstance = TextureObjects[instanceIndex];
            
            var transform = new InstanceTransform
            {
                Pos = FrameInstanceMath.GetPos(instanceIndex, Frame, Time, ref PosInstances, ref Noise, ref CameraContext),
                Rot = FrameInstanceMath.GetRot(instanceIndex, Frame, Time, ref RotInstances, ref Noise),
                Sca = FrameInstanceMath.GetSca(instanceIndex, Frame, Time, ref ScaInstances, ref Noise),
                LayerZ = objectInstance.Layer * LayerCoefficient,
            };
            Transforms[index] = transform;

            VisibleMask[index] = objectInstance.Visible;
            TexturesClr[index] = FrameInstanceMath.GetClr(instanceIndex, Frame, Time, ref ClrInstances, ref Noise, ref ThemeMatrix);
            MaterialIds[index] = TextureIndex2MaterialId[textureObjectInstance.TextureIndex];
            
            // TODO camera context
            // TODO pivot with camera
        }
    }
}