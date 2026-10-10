using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.SDK.Rules;
using Unity.Mathematics;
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
        public SettingsGroup Settings;
        
        public NativeReference<PlayerFrameData> FramePlayerData;
        
        public void Execute()
        {
            var visible = FrameMath.GetBool(Data.Frame, ref Player.Visibles, PlayerFrameData.DefaultVisible);
            var controls = FrameMath.GetBool(Data.Frame, ref Player.Controls, PlayerFrameData.DefaultControls);
            var collision = FrameMath.GetBool(Data.Frame, ref Player.Collisions, PlayerFrameData.DefaultCollision);

            // Clamped here, not by a model rule: FloatKey is shared by every float track and a disk file need
            // not be valid. A negative scale would mirror the avatar and invert its collision radius.
            var src = RandomSource.Global(Settings.Seed);
            var size = math.max(ValueRules.MinPlayerSize, FrameMath.GetFloat(Data.Frame, Data.Time,
                ref Player.Sizes, src, RandomTracks.Player_Size, PlayerFrameData.DefaultSize));

            // Floored for the same reason as the size and not for the same one as a negative scale:
            // a negative speed multiplier is a player that walks backwards out of its own input,
            // which no track of this format is allowed to express - the direction is the input's.
            var speed = math.max(ValueRules.MinPlayerSpeed, FrameMath.GetFloat(Data.Frame, Data.Time,
                ref Player.Speeds, src, RandomTracks.Player_Speed, PlayerFrameData.DefaultSpeed));
            
            FramePlayerData.Value = new PlayerFrameData(visible, controls, collision, size, speed);
        }
    }
}