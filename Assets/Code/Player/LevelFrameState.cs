using System;
using BH.Player.Models.Groups;
using Core.Models;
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
        
        [ReadOnly] public NativeReference<CameraContext> FrameCamera;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;
        
        public LevelFrameState(LevelFrameStateSettings settings)
        {
            var maxInstances = settings.MaxFrameInstances;
            var maxTracks = settings.MaxFrameTracks;
            
            FrameIds = new IdsFrameGroup(maxInstances, maxTracks);
            FrameInstances = new InstancesFrameGroup(maxInstances);
            FrameTextureInstances = new TextureInstancesFrameGroup(maxInstances, settings.StateSettings.TexturePresets.Count);
            FrameEffectInstances = new EffectInstancesFrameGroup(maxInstances);
            FrameTextInstances = new TextInstancesFrameGroup(maxInstances);
            FrameAudio = new AudioFrameGroup(maxTracks);
            
            FrameCamera = new NativeReference<CameraContext>(CameraContext.Default, Allocator.Persistent);
            FrameTheme = new NativeReference<ThemeMatrix>(ThemeMatrix.Default, Allocator.Persistent);
        }
        public void Dispose()
        {
            FrameIds.Dispose();
            FrameInstances.Dispose();
            FrameTextureInstances.Dispose();
            FrameEffectInstances.Dispose();
            FrameAudio.Dispose();
            
            FrameCamera.Dispose();
            FrameTheme.Dispose();
        }
    }
}