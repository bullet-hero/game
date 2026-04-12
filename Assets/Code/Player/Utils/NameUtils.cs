using Unity.Collections;

namespace BH.Player.Utils
{
    public static class NameUtils
    {
        public static readonly FixedString64Bytes CameraName = "CameraEntity";
        
        public static FixedString64Bytes GetTextureName(int index) => $"TextureEntity_{index}";
        public static string GetTextureNameString(int index) => $"TextureEntity_{index}";
        
        public static FixedString64Bytes GetEffectName(int index) => $"EffectEntity_{index}";
        public static string GetEffectNameString(int index) => $"EffectEntity_{index}";

        public static FixedString64Bytes GetActiveTextureName(int index, FixedString64Bytes name)
            => name.IsEmpty ? $"ActiveTextureEntity_{index}" : name;
        public static FixedString64Bytes GetActiveEffectName(int index, FixedString64Bytes name)
            => name.IsEmpty ? $"ActiveEffectEntity_{index}" : name;
    }
}