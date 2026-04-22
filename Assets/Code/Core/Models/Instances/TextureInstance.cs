using System.Runtime.InteropServices;
using BHSDK.Models.Objects;
using Core.Models.Interfaces;

namespace Core.Models.Instances
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct TextureInstance : IInstanceState
    {
        // size = 16 bytes, elements size = 5 bytes, padding = 11 bytes
        public const int ByteSize = 16;
        
        public int TextureResourceId; // 4 bytes
        public bool Collider; // 1 byte
        
        public TextureInstance(TextureObject texObj)
        {
            Collider = texObj.Collider;
            
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            // TextureResourceIndex = texObj.TextureResourceId >= 0 ? texObj.TextureResourceId
                // : settings.TexturePresets.Count - texObj.TextureResourceId - 1;
            TextureResourceId = texObj.TextureResourceId;
        }
    }
}