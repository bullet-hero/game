using Unity.Collections;

namespace BH.GamePlayer.Utils
{
    public static class NameUtils
    {
        public static readonly FixedString64Bytes CameraName = "CameraEntity";
        
        public static FixedString64Bytes GetTextureName(int index) => $"TextureEntity_{index}";
        public static string GetTextureNameString(int index) => $"TextureEntity_{index}";
        
        public static FixedString64Bytes GetEffectName(int index) => $"EffectEntity_{index}";
        public static string GetEffectNameString(int index) => $"EffectEntity_{index}";

        public static FixedString64Bytes GetActiveTextureName(int index) => $"ActiveTextureEntity_{index}";
        public static FixedString64Bytes GetActiveEffectName(int index) => $"ActiveEffectEntity_{index}";
    }
}