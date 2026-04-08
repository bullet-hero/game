using BHSDK.Models.Objects;

namespace Core.Models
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