using System;
using System.Collections.Generic;
using BH.Shared.Logging;
using UnityEngine;

namespace Core.Services
{
    public class FontCharacterCache : IDisposable
    {
        private readonly Dictionary<int, int> _id2Index;
        private readonly HashSet<char>[] _hashSets;
        public readonly char[] Buffer;
        
        private readonly int _maxFontLength;
        private readonly int _textLength;
        private readonly int _textAlloc;
        public int Length { get; private set; }

        public FontCharacterCache(LevelStateSettings stateSettings)
        {
            _maxFontLength = stateSettings.MaxFontResources;
            _textLength = stateSettings.MaxFontTextLength;
            _textAlloc = stateSettings.MaxTextAlloc;
            
            _id2Index = new Dictionary<int, int>(_maxFontLength);
            _hashSets = new HashSet<char>[_maxFontLength];
            Buffer = new char[_maxFontLength * _textAlloc];
            
            for (var i = 0; i < _maxFontLength; i++)
                _hashSets[i] = new HashSet<char>(_textAlloc);
        }

        public void Add(int fontResourceId, string text)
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
        
        public IEnumerable<int> FontResourceIds => _id2Index.Keys;

        public int GetIndex(int fontResourceId) => _id2Index[fontResourceId];
        
        public int GetOffset(int fontResourceId) => GetOffsetImpl(GetIndex(fontResourceId));
        public int GetLength(int fontResourceId) => GetLengthImpl(GetIndex(fontResourceId));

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