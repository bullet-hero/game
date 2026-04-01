using System;
using BH.Shared;
using Core.Models.Components;
using Core.Models.Values;
using Jamarino.IntervalTree;

namespace Core.Models
{
    public class LevelInstance : IDisposable
    {
        // Settings
        public int Framerate;
        public int Seed;
        
        // Trees
        public QuickIntervalTree<int, int> Frame2InstanceId;
        
        // Values
        public FlattenedArray<PosInstance> Pos;
        public FlattenedArray<RotInstance> Rot;
        public FlattenedArray<ScaInstance> Sca;
        
        // public NativeList<ClrInstance> Clr;
        // public NativeList<ShakeInstance> Shake;
        // public NativeList<ZoomInstance> Zoom;
        
        // Other
        public CameraContext CameraContext;
        
        public void Dispose()
        {
            Pos.Dispose();
            Rot.Dispose();
            Sca.Dispose();
            
            // Clr.Dispose();
            // Shake.Dispose();
            // Zoom.Dispose();
        }
    }
}