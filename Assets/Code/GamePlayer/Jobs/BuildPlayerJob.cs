using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using Unity.Collections;
using Unity.Jobs;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildPlayerJob : IJob
    {
        public FrameData Data;
        public PlayerGroup Player;
        
        public NativeReference<PlayerFrameData> FramePlayerData;
        
        public void Execute()
        {
            var visible = FrameMath.GetBool(Data.Frame, ref Player.Visibles, PlayerFrameData.DefaultVisible);
            var controls = FrameMath.GetBool(Data.Frame, ref Player.Controls, PlayerFrameData.DefaultControls);
            var collision = FrameMath.GetBool(Data.Frame, ref Player.Collisions, PlayerFrameData.DefaultCollision);
            
            FramePlayerData.Value = new PlayerFrameData(visible, controls, collision);
        }
    }
}