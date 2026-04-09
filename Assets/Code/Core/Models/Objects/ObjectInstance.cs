using BHSDK.Models.Base;
using BHSDK.Models.Enum;

namespace Core.Models.Objects
{
    public struct ObjectInstance : IObjectInstance
    {
        public bool Visible;
        public int Layer;
        public Anchor Pivot;
        
        public ObjectInstance(Object obj)
        {
            Visible = obj.Visible;
            Layer = obj.Layer;
            Pivot = obj.Pivot;
        }
    }
}