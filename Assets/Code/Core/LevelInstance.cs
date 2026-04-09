using System;
using BH.Shared.Collections;
using Core.Models;
using Core.Models.Components;
using Jamarino.IntervalTree;
using Unity.Collections;

namespace Core
{
    public class LevelInstance : IDisposable
    {
        // Settings
        public int Framerate;
        public int Seed;
        
        // Ids
        public QuickIntervalTree<int, int> Frame2Id; // TODO rewrite to native version
        public NativeHashMap<int, int> Id2Index;
        public NativeHashMap<int, int> Id2ParentId;
        
        // Events
        public NativeList<ThemeMatrix> Themes;
        public NativeList<ThemeInstance> ThemeKeys;
        
        // Objects
        public NativeList<ObjectInstance> Objects;
        public FlattenedList<PosInstance> Pos;
        public FlattenedList<RotInstance> Rot;
        public FlattenedList<ScaInstance> Sca;
        
        // Object Textures
        public NativeList<TextureObjectInstance> TextureObjects;
        public FlattenedList<ClrInstance> Clr;
        
        // public NativeList<ShakeInstance> Shake;
        // public NativeList<ZoomInstance> Zoom;
        
        // Other
        public CameraContext CameraContext;
        
        public void Dispose()
        {
            Id2Index.Dispose();
            Id2ParentId.Dispose();
            
            Themes.Dispose();
            ThemeKeys.Dispose();
            
            Pos.Dispose();
            Rot.Dispose();
            Sca.Dispose();
            
            TextureObjects.Dispose();
            Clr.Dispose();
            
            // Shake.Dispose();
            // Zoom.Dispose();
            
            CameraContext.Dispose();
        }
    }
}