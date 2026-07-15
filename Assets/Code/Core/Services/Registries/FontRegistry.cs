using System.Collections.Generic;
using BH.SDK.Models.Primitives.Resources;
using LightSide;

namespace BH.Core.Services.Registries
{
    public class FontRegistry
    {
        private readonly Dictionary<UniTextFont, FontResourceId> _font2Id;
        private readonly Dictionary<FontResourceId, UniTextFont> _id2Font;
        
        public FontResourceId GetFontResourceId(UniTextFont font) => _font2Id[font];
        public UniTextFont GetFont(FontResourceId fontResourceId) => _id2Font[fontResourceId];
        
        public IEnumerable<UniTextFont> Fonts => _font2Id.Keys;
        public IEnumerable<FontResourceId> FontResourceId => _font2Id.Values;
        public int Count => _font2Id.Count;
        
        public FontRegistry(int initialCapacity = 16)
        {
            _font2Id = new Dictionary<UniTextFont, FontResourceId>(initialCapacity);
            _id2Font = new Dictionary<FontResourceId, UniTextFont>(initialCapacity);
        }
        
        public void Register(FontResourceId fontResourceId, UniTextFont font)
        {
            if (_font2Id.TryAdd(font, fontResourceId))
                _id2Font[fontResourceId] = font;
            // Debug.Log($"hashCode: {texture.GetHashCode()}, batchMaterialId: {batchMaterialId.value}");
        }
        public void Unregister(FontResourceId fontResourceId)
        {
            if (_id2Font.Remove(fontResourceId, out var font))
                _font2Id.Remove(font);
        }
        public void Unregister(UniTextFont font)
        {
            if (_font2Id.Remove(font, out var index))
                _id2Font.Remove(index);
        }
        public void Clear()
        {
            _font2Id.Clear();
            _id2Font.Clear();
        }
    }
}