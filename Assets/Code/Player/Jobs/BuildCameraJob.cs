using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.Player.Utils;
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
        public NativeReference<CameraContext> OutputCameraContext;
        
        public void Execute()
        {
            var pos = FrameMath.GetPos(Data.Frame, Data.Time, ref Camera.Pos, ref Settings.Noise);
            var rot = FrameMath.GetRot(Data.Frame, Data.Time, ref Camera.Rot, ref Settings.Noise);
            var shake = FrameMath.GetShake(Data.Frame, Data.Time, ref Camera.Shake, ref Settings.Noise);
            
            var aspect = Camera.ScreenLimit.GetGameAspect();
            var zoom = FrameMath.GetZoom(Data.Frame, Data.Time, ref Camera.Zoom, ref Settings.Noise);
            var screenSize = math.float2(CameraHeight * aspect, CameraHeight) * zoom;
            
            OutputCameraContext.Value = new CameraContext(pos + shake, screenSize, rot);
        }
    }
}