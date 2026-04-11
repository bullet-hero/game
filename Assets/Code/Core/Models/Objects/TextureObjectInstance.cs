using BHSDK.Models.Objects;
using Core.Models.Interfaces;

namespace Core.Models.Objects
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