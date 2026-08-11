using Unity.Collections;

namespace BH.GamePlayer.Utils
{
    public static class NameUtils
    {
        public static readonly FixedString64Bytes CameraName = "CameraEntity";
        
        public static FixedString64Bytes GetShapeName(int index) => $"ShapeEntity_{index}";
        public static string GetShapeNameString(int index) => $"ShapeEntity_{index}";
        
        public static FixedString64Bytes GetEffectName(int index) => $"EffectEntity_{index}";
        public static string GetEffectNameString(int index) => $"EffectEntity_{index}";

        public static FixedString64Bytes GetActiveShapeName(int index) => $"ActiveShapeEntity_{index}";
        public static FixedString64Bytes GetActiveEffectName(int index) => $"ActiveEffectEntity_{index}";
    }
}