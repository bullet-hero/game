using System.Runtime.InteropServices;
using BH.SDK.Models.Objects;
using Core.Models.Ids;
using Core.Models.Interfaces;
using Core.Utils;

namespace Core.Models.Instances
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct TextureInstance
    {
        // size = 8 bytes, elements size = 8 bytes, padding = 0 bytes
        public const int ByteSize = 8;
        
        public int TextureResourceId; // 4 bytes
        public ColliderId ColliderId; // 4 byte
        
        public TextureInstance(TextureObject texObj)
        {
            ColliderId = new ColliderId(texObj);
            
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            // TextureResourceIndex = texObj.TextureResourceId >= 0 ? texObj.TextureResourceId
                // : settings.TexturePresets.Count - texObj.TextureResourceId - 1;
            TextureResourceId = texObj.TextureResourceId;
        }
    }
}