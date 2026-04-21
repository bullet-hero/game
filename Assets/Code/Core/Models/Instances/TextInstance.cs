using BHSDK.Models.Objects;
using Core.Extensions;
using Core.Models.Values;
using Unity.Collections;

namespace Core.Models.Instances
{
    public struct TextInstance
    {
        public FixedString512Bytes Text;
        
        public int FontResourceIndex; // 4 bytes
        
        public TextInstance(TextObject textObj, LevelStateSettings settings)
        {
            Text = textObj.Text.ToFixedString512();
            
            // textureId => (user-defined) -3, -2, -1 | 0, 1, 2, 3 (game-defined)
            // textureIndex = textureId >= 0 ? textureId : <count of game-defined textures> - textureId - 1
            FontResourceIndex = textObj.FontResourceId >= 0 ? textObj.FontResourceId
                : settings.FontPresets.Count - textObj.FontResourceId - 1;
        }
    }
}