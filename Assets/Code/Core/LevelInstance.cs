using System;
using Core.Models.Data;

namespace Core
{
    public class LevelInstance : IDisposable
    {
        // Settings
        public int Framerate;
        public int Seed;
        
        // Data
        public IdsData IdsData;
        public ThemeData ThemeData;
        public CameraData CameraData;
        
        // Objects
        public ObjectsData ObjectsData;
        public TextureObjectsData TextureObjectsData;
        
        // TODO add inframe data, which can be updated anytime from scripts
        // purpose: camera borders, camera ui, editor selection, maybe triggers and visual logic
        
        public void Dispose()
        {
            IdsData.Dispose();
            
            ObjectsData.Dispose();
            TextureObjectsData.Dispose();
            
            ThemeData.Dispose();
            CameraData.Dispose();
        }
    }
}