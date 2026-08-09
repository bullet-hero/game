using System;
using BH.Core;
using BH.Core.Services.Registries;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using LightSide;
using Unity.Collections;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Providers
{
    public class TextsProvider : IDisposable
    {
        private readonly FontRegistry _fontRegistry;
        private readonly UniTextWorld _prefab;
        private UniTextWorld[] _texts;
        private char[] _textBuffer;
        private NativeArray<FontResourceId> _resourceIds;

        private readonly Transform _root;
        private int _currentCount;
        private const int MaxSizePerText = 254; // 509 utf-8 => 254 utf-16

        public TextsProvider(GameResources gameResources, FontRegistry fontRegistry, FrameCapacities capacities)
        {
            _fontRegistry = fontRegistry;
            var maxCount = capacities.Texts;
            _prefab = gameResources.TextPrefab;

            _texts = new UniTextWorld[maxCount];
            _resourceIds = new NativeArray<FontResourceId>(maxCount, Allocator.Persistent);
            _textBuffer = new char[maxCount * MaxSizePerText];

            _root = new GameObject("Texts").transform;
            CreateTexts(0, maxCount);
        }

        /// <summary> Matches the text pool to the frame state's current text capacity. </summary>
        public void EnsureCapacity(FrameCapacities capacities)
        {
            var maxCount = capacities.Texts;
            if (maxCount == _texts.Length) return;

            if (maxCount < _currentCount) SetTextsActive(maxCount);

            var previousCount = _texts.Length;
            for (var textIndex = maxCount; textIndex < previousCount; textIndex++)
            {
                var text = _texts[textIndex];
                if (text) Object.Destroy(text.gameObject);
            }

            Array.Resize(ref _texts, maxCount);
            NativeArrayUtils.Resize(ref _resourceIds, maxCount);
            _textBuffer = new char[maxCount * MaxSizePerText];

            if (maxCount > previousCount) CreateTexts(previousCount, maxCount);
        }

        private void CreateTexts(int fromIndex, int toIndex)
        {
            for (var textIndex = fromIndex; textIndex < toIndex; textIndex++)
            {
                var text = Object.Instantiate(_prefab, Vector3.zero, Quaternion.identity, _root);
                _texts[textIndex] = text;

                ResetFont(textIndex);
                Disable(textIndex);
            }
        }
        public void Dispose()
        {
            _resourceIds.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }
        
        public void Apply(ref LevelFrameState state)
        {
            SetTextsActive(state.FrameIds.TextInstanceCount);
            Update(ref state);
        }

        // Force every currently-active text instance disabled/reset immediately - see
        // LevelPlayer.ClearFrame. The next Apply() re-enables whatever the current frame needs.
        public void Clear() => SetTextsActive(0);

        // The per-text "prev == next resourceId" check in Update only detects a text switching to
        // a DIFFERENT font - it can't detect the same FontResourceId now pointing at a different
        // UniTextFont instance (e.g. after LevelResourcesService.ReimportFont destroys the old font
        // asset and registers a fresh one under the same id). Called right after a successful
        // reimport to reassign any text instance currently showing that font onto the new asset.
        public void RefreshFont(FontResourceId fontResourceId)
        {
            for (var textIndex = 0; textIndex < _resourceIds.Length; textIndex++)
            {
                if (_resourceIds[textIndex] != fontResourceId) continue;
                _texts[textIndex].Font = _fontRegistry.GetFont(fontResourceId);
            }
        }
        
        // Steps
        
        private void SetTextsActive(int count)
        {
            if (_currentCount < count) // to enable
            {
                for (var textIndex = _currentCount; textIndex < count; textIndex++)
                    Enable(textIndex);
            }
            else if (_currentCount > count) // to disable
            {
                for (var textIndex = _currentCount - 1; textIndex >= count; textIndex--)
                    Disable(textIndex);
            }
            _currentCount = count;
        }
        private void Update(ref LevelFrameState state)
        {
            for (var textIndex = 0; textIndex < _currentCount; textIndex++)
            {
                var frameData = state.FrameTextInstances.FrameTextData[textIndex];
                var textData = state.FrameTextInstances.TextData[textIndex];
                
                var offset = textIndex * MaxSizePerText;
                var length = textData.FillBuffer(_textBuffer, offset);
                var text = _texts[textIndex];
                
                var instanceIndex = state.FrameIds.TextIndex2Index[textIndex];
                var instanceTransform = state.FrameInstances.GlobalTransforms[instanceIndex];
                instanceTransform.ApplyTo(text.rectTransform);
                
                text.SortingOrder = SortingOrderMath.FromLayerPosition(instanceTransform.layer);

                text.SetText(_textBuffer, offset, length);
                text.FontSize = frameData.FontSize;
                text.color = frameData.Color.ToColor();
                
                text.WordWrap = frameData.WordWrap;
                text.VerticalAlignment = (VerticalAlignment)frameData.VerticalAlignment;
                text.HorizontalAlignment = (HorizontalAlignment)frameData.HorizontalAlignment;
                
                var prevResourceId = _resourceIds[textIndex];
                var nextResourceId = state.FrameTextInstances.FrameTextData[textIndex].FontResourceId;
                if (prevResourceId != nextResourceId)
                    SetFont(textIndex, nextResourceId);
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
            // var text = _texts[textIndex];
            // text.enabled = true;
        }
        private void Disable(int textIndex)
        {
            var text = _texts[textIndex];
            // text.enabled = false;
            var offset = textIndex * MaxSizePerText;
            text.SetText(_textBuffer, offset, 0);
        }
    }
}