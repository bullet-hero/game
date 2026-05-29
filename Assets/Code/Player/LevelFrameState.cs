using System;
using BH.Core.Models;
using BH.Player.Models.Groups;
using BH.Shared.Transforms;
using Unity.Collections;

namespace BH.Player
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
        
        [ReadOnly] public NativeReference<RectTransform2D> FrameCamera;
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
            
            FrameCamera = new NativeReference<RectTransform2D>(RectTransform2D.Default, Allocator.Persistent);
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
            
            FrameCamera.Dispose();
            FrameTheme.Dispose();
        }
    }
}