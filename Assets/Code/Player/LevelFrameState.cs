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
        public readonly int MaxInstances;
     
        [ReadOnly] public IdsFrameGroup FrameIds;
        public InstancesFrameGroup FrameInstances;
        public TextureInstancesFrameGroup FrameTextureInstances;
        public EffectInstancesFrameGroup FrameEffectInstances;
        
        [ReadOnly] public NativeReference<CameraContext> Camera;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;
        
        public LevelFrameState(LevelFrameStateSettings settings)
        {
            MaxInstances = settings.MaxFrameInstances;
            
            FrameIds = new IdsFrameGroup(MaxInstances);
            FrameInstances = new InstancesFrameGroup(MaxInstances);
            FrameTextureInstances = new TextureInstancesFrameGroup(MaxInstances, settings.StateSettings.TexturePresets.Count);
            FrameEffectInstances = new EffectInstancesFrameGroup(MaxInstances);
            
            Camera = new NativeReference<CameraContext>(CameraContext.Default, Allocator.Persistent);
            FrameTheme = new NativeReference<ThemeMatrix>(ThemeMatrix.Default, Allocator.Persistent);
        }
        public void Dispose()
        {
            FrameIds.Dispose();
            FrameInstances.Dispose();
            FrameTextureInstances.Dispose();
            FrameEffectInstances.Dispose();
            
            Camera.Dispose();
            FrameTheme.Dispose();
        }
    }
}