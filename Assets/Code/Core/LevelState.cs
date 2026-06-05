using System;
using BH.Core.Models.Groups;

namespace BH.Core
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
        }
    }
}