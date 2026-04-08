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
        public int InstanceCount;
        public int Framerate;
        public int Seed;
        
        // Ids
        public QuickIntervalTree<int, int> Frame2Id; // TODO rewrite to native version
        public NativeHashMap<int, int> Id2ParentId;
        
        // Values
        public FlattenedList<PosInstance> Pos;
        public FlattenedList<RotInstance> Rot;
        public FlattenedList<ScaInstance> Sca;
        
        // public NativeList<ClrInstance> Clr;
        // public NativeList<ShakeInstance> Shake;
        // public NativeList<ZoomInstance> Zoom;
        
        // Other
        public CameraContext CameraContext;
        
        public void Dispose()
        {
            Id2ParentId.Dispose();
            
            Pos.Dispose();
            Rot.Dispose();
            Sca.Dispose();
            
            // Clr.Dispose();
            // Shake.Dispose();
            // Zoom.Dispose();
        }
    }
}