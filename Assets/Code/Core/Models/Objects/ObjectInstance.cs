using Core.Models.Interfaces;
using Core.Models.Values;
using Object = BHSDK.Models.Base.Object;

namespace Core.Models.Objects
{
    public struct ObjectInstance : IObjectInstance
    {
        public readonly bool Visible;
        public readonly int Layer;
        public AlignmentInstance Pivot;
        
        public ObjectInstance(Object obj)
        {
            Visible = obj.Visible;
            Layer = obj.Layer;
            Pivot = new AlignmentInstance(obj.Pivot);
        }
    }
}