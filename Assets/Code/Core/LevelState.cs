using System;
using BH.Shared;
using Core.Models.Groups;

namespace Core
{
    public struct LevelState : IDisposable
    {
        public SettingsGroup Settings;
        
        // Data
        public IdsGroup Ids;
        public ThemesGroup Themes;
        public CameraGroup Camera;
        
        // Game
        public InstancesGroup Instances;
        public TextureInstancesGroup TextureInstances;
        public EffectInstancesGroup EffectInstances;
        public TextInstancesGroup TextInstances;
        
        // Other
        public AudioGroup Audio;
        public ColliderGroup Colliders;
        public InframeInstancesGroup InframeInstances;
        
        
        // TODO add inframe data, which can be updated anytime from scripts
        // purpose: camera borders, camera UI, editor selection, maybe triggers and visual logic
        
        public void Dispose()
        {
            Ids.Dispose();
            Themes.Dispose();
            Camera.Dispose();
            
            Instances.Dispose();
            TextureInstances.Dispose();
            EffectInstances.Dispose();
            TextInstances.Dispose();
            
            Audio.Dispose();
            Colliders.Dispose();
            InframeInstances.Dispose();
        }
    }
}