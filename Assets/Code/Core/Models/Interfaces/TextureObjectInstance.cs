using BHSDK.Models.Objects;
using Core.Models.Objects;

namespace Core.Models.Interfaces
{
    public struct TextureObjectInstance : IObjectInstance
    {
        public bool Collider;
        public int TextureIndex;
        
        public TextureObjectInstance(TextureObject textureObject)
        {
            Collider = textureObject.Collider;
            TextureIndex = textureObject.TextureIndex;
        }
    }
}