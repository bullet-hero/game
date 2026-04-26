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
        public ObjectsGroup Objects;
        public TextureInstancesGroup TextureInstances;
        public EffectInstancesGroup EffectInstances;
        public TextInstancesGroup TextInstances;
        
        // Other
        public AudioGroup Audio;
        public ColliderGroup Colliders;
        
        // TODO add inframe data, which can be updated anytime from scripts
        // purpose: camera borders, camera UI, editor selection, maybe triggers and visual logic
        
        public void Dispose()
        {
            Ids.Dispose();
            Themes.Dispose();
            Camera.Dispose();
            
            Objects.Dispose();
            TextureInstances.Dispose();
            EffectInstances.Dispose();
            TextInstances.Dispose();
            
            Audio.Dispose();
            Colliders.Dispose();
        }
    }
}