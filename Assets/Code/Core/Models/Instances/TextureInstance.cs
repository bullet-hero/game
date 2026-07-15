using System.Runtime.InteropServices;
using BH.Core.Models.Ids;
using BH.SDK.Models.Objects;

namespace BH.Core.Models.Instances
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct TextureInstance
    {
        // size = 8 bytes, elements size = 8 bytes, padding = 0 bytes
        public const int ByteSize = 8;
        
        // TODO decompose to separate collections
        public int TextureResourceId; // 4 bytes
        public ColliderId ColliderId; // 4 byte

        public static readonly TextureInstance Square = new(0, ColliderId.Invalid);
        public static readonly TextureInstance Circle = new(1, ColliderId.Invalid);
        public static readonly TextureInstance SquareAll = new(0, new ColliderId(0));
        public static readonly TextureInstance CircleAll = new(1, new ColliderId(1));
        
        public TextureInstance(TextureObject texObj)
        {
            ColliderId = new ColliderId(texObj);
            
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            // TextureResourceIndex = texObj.textureResourceId >= 0 ? texObj.textureResourceId
                // : settings.TexturePresets.Count - texObj.textureResourceId - 1;
            TextureResourceId = texObj.TextureResourceId;
        }
        public TextureInstance(int textureResourceId, ColliderId colliderId)
        {
            TextureResourceId = textureResourceId;
            ColliderId = colliderId;
        }
        public TextureInstance(int textureResourceId)
        {
            TextureResourceId = textureResourceId;
            ColliderId = ColliderId.Invalid;
        }
    }
}