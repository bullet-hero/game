using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.Player.Utils;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildCameraJob : IJob
    {
        public LevelPlayer.FrameData Data;
        public CameraGroup Camera;
        public SettingsGroup Settings; 
        public float CameraHeight; 
        
        [NativeDisableContainerSafetyRestriction]
        public NativeReference<RectTransform2D> OutputCameraContext;
        
        public void Execute()
        {
            var position = FrameMath.GetFloat2(Data.Frame, Data.Time, ref Camera.Positions, ref Settings.Noise, defaults.position);
            var rotation = FrameMath.GetFloat(Data.Frame, Data.Time, ref Camera.Rotations, ref Settings.Noise, defaults.rotation);
            var zoom = FrameMath.GetFloat(Data.Frame, Data.Time, ref Camera.Zooms, ref Settings.Noise, defaults.zoom);
            var pivot = FrameMath.GetFloat2(Data.Frame, Data.Time, ref Camera.Pivots, ref Settings.Noise, defaults.pivot);
            var shake = FrameMath.GetShake(Data.Frame, Data.Time, ref Camera.Shakes, ref Settings.Noise, defaults.shake);
            
            var aspect = Camera.ScreenLimit.GetGameAspect();
            var screenSize = math.float2(CameraHeight * aspect, CameraHeight) * zoom;
            
            OutputCameraContext.Value = new RectTransform2D(position, defaults.layer, rotation,
                screenSize, defaults.scale, defaults.anchor_min, defaults.anchor_max, pivot);
        }
    }
}