using System;
using BH.Core;
using BH.Core.Services;
using BH.Core.Services.Registries;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using LightSide;
using Unity.Collections;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Providers
{
    public class TextCharacterCache : IDisposable
    {
        private readonly FontRegistry _fontRegistry;
        private readonly FontCharacterCache _fontCharacterCache;
        private readonly UniTextWorld[] _texts;
        private NativeArray<FontResourceId> _resourceIds;
        
        private readonly Transform _root;
        private int _currentCount;
        private bool _disposed;
        
        public TextCharacterCache(ResourceSettings resourceSettings, GameResources gameResources,
            FontRegistry fontRegistry, FontCharacterCache fontCharacterCache)
        {
            _fontRegistry = fontRegistry;
            _fontCharacterCache = fontCharacterCache;
            var maxCount = resourceSettings.MaxDefinedFont;
            var prefab = gameResources.TextCachePrefab;
            
            _texts = new UniTextWorld[maxCount];
            _resourceIds = new NativeArray<FontResourceId>(maxCount, Allocator.Persistent);

            _root = new GameObject("TextCaches").transform;
            for (var textIndex = 0; textIndex < maxCount; textIndex++)
            {
                var text = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, _root);
                
                _texts[textIndex] = text;

                ResetFont(textIndex);
                Disable(textIndex);
            }
        }
        public void Dispose()
        {
            _disposed = true;
            _resourceIds.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }

        public void UpdateCache()
        {
            SetTextsActive(_fontCharacterCache.Length);
            UpdateFonts();
            UpdateTexts();
        }
        public void ClearCache()
        {
            if (_disposed) return;
            SetTextsActive(0);
            ClearIds();
            ClearTexts();
        }
        
        // Steps
        
        private void SetTextsActive(int count)
        {
            if (_currentCount < count) // to enable
            {
                for (var textIndex = _currentCount; textIndex < count; textIndex++)
                {
                    Enable(textIndex);
                }
            }
            else if (_currentCount > count) // to disable
            {
                for (var textIndex = _currentCount - 1; textIndex >= count; textIndex--)
                {
                    Disable(textIndex);
                }
            }
            _currentCount = count;
        }
        private void UpdateFonts()
        {
            var counter = 0;
            foreach (var nextResourceId in _fontCharacterCache.FontResourceIds)
            {
                var textIndex = counter++;
                var prevResourceId = _resourceIds[textIndex];
                if (prevResourceId != nextResourceId)
                    SetFont(textIndex, nextResourceId);
            }
        }
        private void UpdateTexts()
        {
            var enumerator = _fontCharacterCache.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var text = _texts[enumerator.CurrentIndex];
                text.SetText(_fontCharacterCache.Buffer, enumerator.CurrentOffset, enumerator.CurrentLength);
            }
        }
        private void ClearIds()
        {
            if (!_resourceIds.IsCreated) return;
            for (var textIndex = 0; textIndex < _resourceIds.Length; textIndex++)
                _resourceIds[textIndex] = FontResourceId.Null;
        }
        private void ClearTexts()
        {
            var enumerator = _fontCharacterCache.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var text = _texts[enumerator.CurrentIndex];
                text.Font = null;
                text.SetText(string.Empty);
            }
        }

        // Text
        
        private void SetFont(int textIndex, FontResourceId fontResourceId)
        {
            _resourceIds[textIndex] = fontResourceId;
            var text = _texts[textIndex];
            var font = _fontRegistry.GetFont(fontResourceId);
            text.Font = font;
        }
        private void ResetFont(int textIndex)
        {
            _resourceIds[textIndex] = FontResourceId.Null;
            var text = _texts[textIndex];
            text.Font = null;
        }
        
        private void Enable(int textIndex)
        {
            var text = _texts[textIndex];
            text.enabled = true;
        }
        private void Disable(int textIndex)
        {
            var text = _texts[textIndex];
            text.enabled = false;
        }
    }
}