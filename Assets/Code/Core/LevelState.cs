using System;
using Core.Models.Groups;

namespace Core
{
    public class LevelState : IDisposable
    {
        // Settings
        public int Framerate;
        public int Seed;
        
        // Data
        public IdsGroup IdsGroup;
        public ThemesGroup ThemesGroup;
        public CameraGroup CameraGroup;
        
        // Instances
        public ObjectsGroup ObjectsGroup;
        public TextureObjectsGroup TextureObjectsGroup;
        
        // TODO add inframe data, which can be updated anytime from scripts
        // purpose: camera borders, camera UI, editor selection, maybe triggers and visual logic
        
        public void Dispose()
        {
            IdsGroup.Dispose();
            
            ObjectsGroup.Dispose();
            TextureObjectsGroup.Dispose();
            
            ThemesGroup.Dispose();
            CameraGroup.Dispose();
        }
    }
}