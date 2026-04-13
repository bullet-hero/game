using BHSDK.Models.Objects;
using Core.Models.Interfaces;

namespace Core.Models.Objects
{
    public struct TextureInstanceState : IInstanceState
    {
        public bool Collider;
        public int TextureIndex;
        
        public TextureInstanceState(TextureObject texObj, LevelStateSettings settings)
        {
            Collider = texObj.Collider;
            
            // textureId => (game-defined) -3, -2, -1, 0 | 1, 2, 3 (user-defined)
            // textureIndex = textureId < 0 ? -textureId : textureId + <count of game-defined textures>
            TextureIndex = texObj.TextureId > 0 ? texObj.TextureId + settings.TexturePresets.Count : -texObj.TextureId;
        }
    }
}