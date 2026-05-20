using System;
using Core;
using Core.Services;
using Core.Services.Registries;
using LightSide;
using Unity.Collections;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BH.Player.Providers
{
    public class TextCharacterCache : IDisposable
    {
        private readonly FontRegistry _fontRegistry;
        private readonly FontCharacterCache _fontCharacterCache;
        private readonly UniTextWorld[] _texts;
        private readonly UniTextFontStack[] _fontStacks;
        private NativeArray<int> _resourceIds;
        
        private readonly Transform _root;
        private int _currentCount;
        
        public TextCharacterCache(LevelPlayerSettings playerSettings, ResourceSettings resourceSettings,
            FontRegistry fontRegistry, FontCharacterCache fontCharacterCache)
        {
            _fontRegistry = fontRegistry;
            _fontCharacterCache = fontCharacterCache;
            var maxCount = resourceSettings.MaxDefinedFont;
            var prefab = playerSettings.TextCachePrefab;
            
            _texts = new UniTextWorld[maxCount];
            _fontStacks = new UniTextFontStack[maxCount];
            _resourceIds = new NativeArray<int>(maxCount, Allocator.Persistent);

            _root = new GameObject("TextCaches").transform;
            for (var textIndex = 0; textIndex < maxCount; textIndex++)
            {
                var text = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, _root);
                
                _texts[textIndex] = text;
                var fontStack = CreateFontStack();
                _fontStacks[textIndex] = fontStack;

                text.enabled = true;
                text.FontStack = fontStack;
                ResetFont(fontStack, textIndex);
                Disable(textIndex);
            }
        }
        public void Dispose()
        {
            _resourceIds.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }

        public void UpdateCache()
        {
            SetTextsActive(_fontCharacterCache.Length);
            UpdateFonts();
            UpdateText();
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
                if (prevResourceId == nextResourceId) continue;
                
                var fontStack = _fontStacks[textIndex];
                SetFont(fontStack, textIndex, nextResourceId);
            }
        }
        private void UpdateText()
        {
            var enumerator = _fontCharacterCache.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var text = _texts[enumerator.CurrentIndex];
                text.SetText(_fontCharacterCache.Buffer, enumerator.CurrentOffset, enumerator.CurrentLength);
            }
        }

        // Text
        
        private void SetFont(UniTextFontStack fontStack, int textIndex, int fontResourceId)
        {
            _resourceIds[textIndex] = fontResourceId;
            var font = _fontRegistry.GetFont(fontResourceId);

            fontStack.families[0] = new FontFamily { primary = font };
        }
        private void ResetFont(UniTextFontStack fontStack, int textIndex)
        {
            _resourceIds[textIndex] = int.MinValue;
            fontStack.families[0] = new FontFamily();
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

        private static UniTextFontStack CreateFontStack()
        {
            var fontStack = ScriptableObject.CreateInstance<UniTextFontStack>();
            fontStack.families = new FontFamily[] { new() };
            return fontStack;
        }
    }
}