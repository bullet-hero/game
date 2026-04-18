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
        
        // Instances
        public ObjectsGroup Objects;
        public TextureObjectsGroup TextureObjects;
        public EffectObjectsGroup EffectObjects;
        
        public AudioGroup Audio;
        
        // TODO add inframe data, which can be updated anytime from scripts
        // purpose: camera borders, camera UI, editor selection, maybe triggers and visual logic
        
        public void Dispose()
        {
            Ids.Dispose();
            Themes.Dispose();
            Camera.Dispose();
            
            Objects.Dispose();
            TextureObjects.Dispose();
            EffectObjects.Dispose();
            
            Audio.Dispose();
        }
    }
}