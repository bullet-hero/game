using System;
using Core.Models.Data;
using Core.Models.Objects;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace Core
{
    public class LevelInstance : IDisposable
    {
        // Settings
        public int Framerate;
        public int Seed;
        
        // Ids
        public NativeQuickIntervalTree<int, int> Frame2Id;
        public NativeHashMap<int, int> Id2ParentId;
        
        // Data
        public ThemeData ThemeData;
        public CameraData CameraData;
        
        // Objects
        public NativeHashMap<int, ObjectInstance> Objects;
        public NativeHashMap<int, TextureObjectInstance> TextureObjects;
        
        // TODO place some king of NativeFlattenedList for Pos here
        
        // TODO add inframe data, which can be updated anytime from scripts
        // purpose: camera borders, camera ui, editor selection, maybe triggers and visual logic
        
        public void Dispose()
        {
            Frame2Id.Dispose();
            Id2ParentId.Dispose();
            
            ThemeData.Dispose();
            CameraData.Dispose();

            // Objects
            
            using var objectsEnumerator = Objects.GetEnumerator();
            using var textureObjectsEnumerator = TextureObjects.GetEnumerator();
            
            while (objectsEnumerator.MoveNext()) objectsEnumerator.Current.Value.Dispose();
            while (textureObjectsEnumerator.MoveNext()) textureObjectsEnumerator.Current.Value.Dispose();
            
            Objects.Dispose();
            TextureObjects.Dispose();
        }
    }
}