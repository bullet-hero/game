using System;
using Core.Models.Interfaces;
using Core.Models.Keyframes;
using Core.Models.Values;
using Unity.Collections;
using Object = BHSDK.Models.Base.Object;

namespace Core.Models.Objects
{
    public struct ObjectInstance : IObjectInstance, IDisposable
    {
        public readonly bool Visible;
        public readonly int Layer;
        public AlignmentInstance Pivot;
        
        public NativeList<PosInstance> Pos;
        public NativeList<RotInstance> Rot;
        public NativeList<ScaInstance> Sca;
        
        public ObjectInstance(Object obj, int framerate)
        {
            Visible = obj.Visible;
            Layer = obj.Layer;
            Pivot = new AlignmentInstance(obj.Pivot);
            
            Pos = new NativeList<PosInstance>(obj.Pos.Count, Allocator.Persistent);
            Rot = new NativeList<RotInstance>(obj.Rot.Count, Allocator.Persistent);
            Sca = new NativeList<ScaInstance>(obj.Sca.Count, Allocator.Persistent);
            
            foreach (var pos in obj.Pos) Pos.Add(new PosInstance(pos, framerate));
            foreach (var rot in obj.Rot) Rot.Add(new RotInstance(rot, framerate));
            foreach (var sca in obj.Sca) Sca.Add(new ScaInstance(sca, framerate));
        }

        public void Dispose()
        {
            Pos.Dispose();
            Rot.Dispose();
            Sca.Dispose();
        }
    }
}