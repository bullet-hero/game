using BH.Player.Models.Groups;
using Core.Models.Groups;
using Unity.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct BuildAudioJob : IJob
    {
        public LevelFrameData Data;
        public IdsGroup Ids;
        public AudioGroup Audio;
        public AudioFrameGroup FrameAudio;
        
        public void Execute()
        {
            
        }
    }
}