using Core.Models.Interfaces;
using Core.Models.Values;
using Unity.Collections;
using Object = BHSDK.Models.Base.Object;

namespace Core.Models.Objects
{
    public struct ObjectInstance : IObjectInstance
    {
        public readonly bool Visible;
        public readonly int Layer;
        public AlignmentInstance Pivot;
        
        #if DEBUG
        public FixedString64Bytes DebugName;
        #endif
        
        public ObjectInstance(Object obj)
        {
            Visible = obj.Visible;
            Layer = obj.Layer;
            Pivot = new AlignmentInstance(obj.Pivot);
            
            #if DEBUG
            DebugName = new FixedString64Bytes(obj.Name);
            #endif
        }
    }
}