using System;
using BH.Core.Models;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Models.PostProcessing;
using BH.Shared;
using Unity.Collections;
using Unity.Mathematics;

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
        [ReadOnly] public NativeReference<float4> FrameBackground;
        [ReadOnly] public NativeReference<PostProcessingFrameState> FramePostProcessing;
        
        public LevelFrameState(LevelPlayerSettings playerSettings)
        {
            var maxInstances = playerSettings.MaxFrameInstances;
            var maxTracks = playerSettings.MaxFrameTracks;
            
            FrameIds = new IdsFrameGroup(maxInstances, maxTracks);
            FrameInstances = new InstancesFrameGroup(maxInstances);
            FrameTextureInstances = new TextureInstancesFrameGroup(maxInstances);
            FrameEffectInstances = new EffectInstancesFrameGroup(maxInstances);
            FrameTextInstances = new TextInstancesFrameGroup(maxInstances);
            FrameAudio = new AudioFrameGroup(maxTracks);
            
            FramePlayerData = new NativeReference<PlayerFrameData>(PlayerFrameData.Default, Allocator.Persistent);
            FrameTheme = new NativeReference<ThemeMatrix>(ThemeMatrix.Default, Allocator.Persistent);
            FrameBackground = new NativeReference<float4>(color.black, Allocator.Persistent);
            FramePostProcessing = new NativeReference<PostProcessingFrameState>(PostProcessingFrameState.Default, Allocator.Persistent);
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
            FrameBackground.Dispose();
            FramePostProcessing.Dispose();
        }
    }
}