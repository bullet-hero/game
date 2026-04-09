using System;
using BH.Shared.Collections;
using Core.Models;
using Core.Models.Interfaces;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Core.Models.Values;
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
        public NativeHashMap<int, int> Id2Index;
        public NativeHashMap<int, int> Id2ParentId;
        
        // Events
        public NativeList<ThemeMatrix> Themes;
        public NativeList<ThemeInstance> ThemeKeys;
        
        // Camera Events
        public ScreenLimitInstance ScreenLimit;
        public NativeList<PosInstance> CameraPos;
        public NativeList<RotInstance> CameraRot;
        public NativeList<ShakeInstance> CameraShake;
        public NativeList<ZoomInstance> CameraZoom;
        
        // Objects
        public NativeList<ObjectInstance> Objects;
        public FlattenedList<PosInstance> Pos;
        public FlattenedList<RotInstance> Rot;
        public FlattenedList<ScaInstance> Sca;
        
        // TODO add inframe data, which can be updated anytime from scripts
        // purpose: camera borders, camera ui, editor selection, maybe triggers and visual logic
        
        // Object Textures
        public NativeList<TextureObjectInstance> TextureObjects;
        public FlattenedList<ClrInstance> Clr;
        
        public void Dispose()
        {
            Frame2Id.Dispose();
            Id2Index.Dispose();
            Id2ParentId.Dispose();
            
            Themes.Dispose();
            ThemeKeys.Dispose();
            
            CameraPos.Dispose();
            CameraRot.Dispose();
            CameraShake.Dispose();
            CameraZoom.Dispose();
            
            Pos.Dispose();
            Rot.Dispose();
            Sca.Dispose();
            
            TextureObjects.Dispose();
            Clr.Dispose();
        }
    }
}