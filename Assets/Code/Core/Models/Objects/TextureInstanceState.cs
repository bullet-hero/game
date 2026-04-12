using BHSDK.Models.Objects;
using Core.Models.Interfaces;

namespace Core.Models.Objects
{
    public struct TextureInstanceState : IInstanceState
    {
        public bool Collider;
        public int TextureIndex;
        
        public TextureInstanceState(TextureObject textureObject)
        {
            Collider = textureObject.Collider;
            TextureIndex = textureObject.TextureIndex;
        }
    }
}