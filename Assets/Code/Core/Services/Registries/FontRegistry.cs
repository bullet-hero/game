using System.Collections.Generic;
using LightSide;

namespace BH.Core.Services.Registries
{
    public class FontRegistry
    {
        private readonly Dictionary<UniTextFont, int> _font2Id;
        private readonly Dictionary<int, UniTextFont> _id2Font;
        
        public int GetFontResourceId(UniTextFont font) => _font2Id[font];
        public UniTextFont GetFont(int fontResourceId) => _id2Font[fontResourceId];
        
        public IEnumerable<UniTextFont> Fonts => _font2Id.Keys;
        public IEnumerable<int> FontResourceId => _font2Id.Values;
        public int Count => _font2Id.Count;
        
        public FontRegistry(int initialCapacity = 16)
        {
            _font2Id = new Dictionary<UniTextFont, int>(initialCapacity);
            _id2Font = new Dictionary<int, UniTextFont>(initialCapacity);
        }
        
        public void Register(int fontResourceId, UniTextFont font)
        {
            if (!_font2Id.TryAdd(font, fontResourceId)) return;
            _id2Font[fontResourceId] = font;
            // Debug.Log($"hashCode: {texture.GetHashCode()}, batchMaterialId: {batchMaterialId.value}");
        }
        public void Unregister(int fontResourceId)
        {
            if (!_id2Font.Remove(fontResourceId, out var texture)) return;
            _font2Id.Remove(texture);
        }
        public void Unregister(UniTextFont font)
        {
            if (!_font2Id.Remove(font, out var index)) return;
            _id2Font.Remove(index);
        }
        public void Clear()
        {
            _font2Id.Clear();
            _id2Font.Clear();
        }
    }
}