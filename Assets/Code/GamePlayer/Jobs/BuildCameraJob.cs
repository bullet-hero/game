using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildCameraJob : IJob
    {
        public FrameData Data;
        public CameraGroup Camera;
        public SettingsGroup Settings;
        public float CameraHeight;
        public float RealAspect;
        
        public InstancesFrameGroup FrameInstances;
        
        public void Execute()
        {
            var position = FrameMath.GetFloat2(Data.Frame, Data.Time, ref Camera.Positions, ref Settings.Noise, defaults.position);
            var rotation = FrameMath.GetFloat(Data.Frame, Data.Time, ref Camera.Rotations, ref Settings.Noise, defaults.rotation);
            var zoom = FrameMath.GetFloat(Data.Frame, Data.Time, ref Camera.Zooms, ref Settings.Noise, defaults.zoom);
            var pivot = FrameMath.GetFloat2(Data.Frame, Data.Time, ref Camera.Pivots, ref Settings.Noise, defaults.pivot);
            var shake = FrameMath.GetShake(Data.Frame, Data.Time, ref Camera.Shakes, ref Settings.Noise, defaults.shake);
            
            var targetAspect = Camera.ScreenLimit.GetGameAspect();
            
            float2 screenSize;
            if (targetAspect > RealAspect)
            {
                var cameraWidth = CameraHeight * RealAspect;
                // x * aspect / aspect * realAspect => x * realAspect, y => y * realAspect / aspect
                screenSize = math.float2(cameraWidth, cameraWidth / targetAspect) * zoom;
            }
            else screenSize = math.float2(CameraHeight * targetAspect, CameraHeight) * zoom;
            
            FrameInstances.CameraTransform = new RectTransform2D(position + shake, defaults.layer, rotation,
                screenSize, defaults.scale, defaults.anchor_min, defaults.anchor_max, pivot);
            FrameInstances.CameraVisible = true;
        }
    }
}