using System;
using BH.Core.Models;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using Unity.Collections;

namespace BH.GamePlayer
{
    /// <summary>
    /// Storage for player instance state
    /// </summary>
    public struct LevelFrameState : IDisposable
    {
        [ReadOnly] public IdsFrameGroup FrameIds;
        public InstancesFrameGroup FrameInstances;
        public TextureInstancesFrameGroup FrameTextureInstances;
        public EffectInstancesFrameGroup FrameEffectInstances;
        public TextInstancesFrameGroup FrameTextInstances;
        public AudioFrameGroup FrameAudio;
        
        [ReadOnly] public NativeReference<PlayerFrameData> FramePlayerData;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;
        
        public LevelFrameState(LevelFrameStateSettings stateSettings)
        {
            var maxInstances = stateSettings.MaxFrameInstances;
            var maxTracks = stateSettings.MaxFrameTracks;
            
            FrameIds = new IdsFrameGroup(maxInstances, maxTracks);
            FrameInstances = new InstancesFrameGroup(maxInstances);
            FrameTextureInstances = new TextureInstancesFrameGroup(maxInstances);
            FrameEffectInstances = new EffectInstancesFrameGroup(maxInstances);
            FrameTextInstances = new TextInstancesFrameGroup(maxInstances);
            FrameAudio = new AudioFrameGroup(maxTracks);
            
            FramePlayerData = new NativeReference<PlayerFrameData>(PlayerFrameData.Default, Allocator.Persistent);
            FrameTheme = new NativeReference<ThemeMatrix>(ThemeMatrix.Default, Allocator.Persistent);
        }
        public void Dispose()
        {
            FrameIds.Dispose();
            FrameInstances.Dispose();
            FrameTextureInstances.Dispose();
            FrameEffectInstances.Dispose();
            FrameTextInstances.Dispose();
            FrameAudio.Dispose();
            
            FramePlayerData.Dispose();
            FrameTheme.Dispose();
        }
    }
}