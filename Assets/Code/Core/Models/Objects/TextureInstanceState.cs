using System.Runtime.InteropServices;
using BHSDK.Models.Objects;
using Core.Models.Interfaces;

namespace Core.Models.Objects
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct TextureInstanceState : IInstanceState
    {
        // size = 16 bytes, elements size = 5 bytes, padding = 11 bytes
        public const int ByteSize = 16;
        
        public int TextureIndex; // 4 bytes
        public bool Collider; // 1 byte
        
        public TextureInstanceState(TextureObject texObj, LevelStateSettings settings)
        {
            Collider = texObj.Collider;
            
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            TextureIndex = texObj.TextureId >= 0 ? texObj.TextureId
                : settings.TexturePresets.Count - texObj.TextureId - 1;
        }
    }
}