using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.Shared;
using BH.SDK.Transforms;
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

        // SAMPLED WHERE THIS JOB IS SCHEDULED, never inside Execute: Screen is main-thread-only and,
        // under BH_USE_BURST, a managed static call is not compilable at all - so reading it here used
        // to cost a release build Burst on the whole job. Scheduling is provably the main thread, and
        // it is the same frame GameCameraService reads for its own half of the letterbox, which is
        // what keeps a ScreenLimitType.None frame from boxing itself in. See CameraMath.GetGameAspect.
        public float RealAspect;

        public InstancesFrameGroup FrameInstances;

        public void Execute()
        {
            var src = RandomSource.Global(Settings.Seed);

            var position = FrameMath.GetFloat2(Data.Frame, Data.Time, ref Camera.Positions, src, RandomTracks.Camera_Position, defaults.position);
            var rotation = FrameMath.GetFloat(Data.Frame, Data.Time, ref Camera.Rotations, src, RandomTracks.Camera_Rotation, defaults.rotation);
            var zoom = FrameMath.GetFloat(Data.Frame, Data.Time, ref Camera.Zooms, src, RandomTracks.Camera_Zoom, defaults.cameraZoom);
            var pivot = FrameMath.GetFloat2(Data.Frame, Data.Time, ref Camera.Pivots, src, RandomTracks.Camera_Pivot, defaults.pivot);
            var shake = FrameMath.GetShake(Data.Frame, Data.Time, ref Camera.Shakes, src, defaults.shake);
            
            var targetAspect = FrameMath.GetScreenLimit(Data.Frame, Data.Time, ref Camera.ScreenLimits, RealAspect);
            var screenSize = new float2(targetAspect * zoom, zoom);

            FrameInstances.CameraTransform = new RectTransform2D(position + shake, defaults.layer, rotation,
                screenSize, defaults.scale, defaults.anchor_min, defaults.anchor_max, pivot);
            FrameInstances.CameraActive = true;
        }
    }
}