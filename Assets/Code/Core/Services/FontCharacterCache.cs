using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared.Logging;

namespace BH.Core.Services
{
    public class FontCharacterCache : IDisposable
    {
        private readonly Dictionary<FontResourceId, int> _id2Index;
        private readonly HashSet<char>[] _hashSets;
        public readonly char[] Buffer;
        
        private readonly int _maxFontLength;
        private readonly int _textLength;
        private readonly int _textAlloc;
        public int Length { get; private set; }

        public FontCharacterCache(ResourceSettings resourceSettings)
        {
            _maxFontLength = resourceSettings.MaxDefinedFont;
            _textLength = resourceSettings.MaxFontTextLength;
            _textAlloc = resourceSettings.MaxTextAlloc;
            
            _id2Index = new Dictionary<FontResourceId, int>(_maxFontLength);
            _hashSets = new HashSet<char>[_maxFontLength];
            Buffer = new char[_maxFontLength * _textAlloc];
            
            for (var i = 0; i < _maxFontLength; i++)
                _hashSets[i] = new HashSet<char>(_textAlloc);
        }

        public void Add(FontResourceId fontResourceId, string text)
        {
            if (Length > _maxFontLength)
            {
                BHLogger.LogWarning<FontCharacterCache>($"Fonts overflow, available only {_maxFontLength}");
                return; // Can't add fontResourceId to cache
            }
            
            if (!_id2Index.TryGetValue(fontResourceId, out var index))
            {
                index = Length++;
                _id2Index.Add(fontResourceId, index);
            }

            var hashSet = _hashSets[index];
            if (hashSet.Count == _textLength)
            {
                BHLogger.LogWarning<FontCharacterCache>($"Text {index} overflow, available only {_textLength}");
                return;
            }
            foreach (var character in text)
            {
                if (hashSet.Add(character))
                {
                    Buffer[hashSet.Count - 1] = character;
                    if (hashSet.Count == _textLength)
                    {
                        BHLogger.LogWarning<FontCharacterCache>($"Text {index} overflow, available only {_textLength}");
                        break;
                    }
                }
            }
        }
        public void Clear()
        {
            _id2Index.Clear();
            for (var i = 0; i < _maxFontLength; i++)
                _hashSets[i].Clear();
            Length = 0;
        }
        
        public IEnumerable<FontResourceId> FontResourceIds => _id2Index.Keys;

        public int GetIndex(FontResourceId fontResourceId) => _id2Index[fontResourceId];
        
        public int GetOffset(FontResourceId fontResourceId) => GetOffsetImpl(GetIndex(fontResourceId));
        public int GetLength(FontResourceId fontResourceId) => GetLengthImpl(GetIndex(fontResourceId));

        private int GetOffsetImpl(int index) => index * _textAlloc;
        private int GetLengthImpl(int index) => _hashSets[index].Count;

        public Enumerator GetEnumerator() => new(this);
        
        public struct Enumerator
        {
            private readonly FontCharacterCache _cache;
            private int _currentIndex;
            
            public Enumerator(FontCharacterCache cache)
            {
                _cache = cache;
                _currentIndex = -1;
            }
            
            public bool MoveNext()
            {
                return ++_currentIndex < _cache.Length;
            }
            public void Reset()
            {
                _currentIndex = -1;
            }

            public int CurrentIndex => _currentIndex;
            public int CurrentOffset => _cache.GetOffsetImpl(_currentIndex);
            public int CurrentLength => _cache.GetLengthImpl(_currentIndex);
        }

        public void Dispose()
        {
            Clear();
        }
    }
}