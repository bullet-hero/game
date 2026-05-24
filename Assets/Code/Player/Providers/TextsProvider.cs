using System;
using BH.Player.Jobs;
using BH.SDK.Models.Resources;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.Shared.Extensions;
using Core;
using Core.Services;
using Core.Services.Registries;
using LightSide;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Jobs;
using Object = UnityEngine.Object;

namespace BH.Player.Providers
{
    public class TextsProvider : IDisposable
    {
        private readonly FontRegistry _fontRegistry;
        private readonly UniTextWorld[] _texts;
        private readonly char[] _textBuffer;
        private NativeArray<int> _resourceIds;
        private NativeArray<TransformHandle> _transforms;
        private TransformAccessArray _activeTransforms;
        
        private readonly Transform _root;
        private int _currentCount;
        private const int MaxSizePerText = 254; // 509 utf-8 => 254 utf-16
        
        public TextsProvider(GameResources gameResources,
            LevelFrameStateSettings frameStateSettings, FontRegistry fontRegistry)
        {
            _fontRegistry = fontRegistry;
            var maxCount = frameStateSettings.MaxFrameInstances;
            var prefab = gameResources.TextPrefab;
            
            _texts = new UniTextWorld[maxCount];
            _resourceIds = new NativeArray<int>(maxCount, Allocator.Persistent);
            _transforms = new NativeArray<TransformHandle>(maxCount, Allocator.Persistent);
            _activeTransforms = new TransformAccessArray(maxCount);
            _textBuffer = new char[maxCount * MaxSizePerText];
            
            _root = new GameObject("Texts").transform;
            for (var textIndex = 0; textIndex < maxCount; textIndex++)
            {
                var text = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, _root);
                
                _texts[textIndex] = text;
                _transforms[textIndex] = text.transformHandle;

                ResetFont(textIndex);
                Disable(textIndex);
            }
        }
        public void Dispose()
        {
            _resourceIds.Dispose();
            _transforms.Dispose();
            _activeTransforms.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }
        
        public void Apply(ref LevelFrameState state)
        {
            SetTextsActive(state.FrameIds.TextInstanceCount);
            RenderTransformsJob(ref state);
            UpdateFonts(ref state);
            UpdateTexts(ref state);
        }
        
        // Steps
        
        private void SetTextsActive(int count)
        {
            if (_currentCount < count) // to enable
            {
                for (var textIndex = _currentCount; textIndex < count; textIndex++)
                {
                    Enable(textIndex);
                    _activeTransforms.Add(_transforms[textIndex]);
                }
            }
            else if (_currentCount > count) // to disable
            {
                for (var textIndex = _currentCount - 1; textIndex >= count; textIndex--)
                {
                    _activeTransforms.RemoveAtSwapBack(textIndex);
                    Disable(textIndex);
                }
            }
            _currentCount = count;
        }
        private void RenderTransformsJob(ref LevelFrameState state)
        {
            var job = new RenderTextTransformsJob
            {
                IdsFrame = state.FrameIds,
                InstancesFrame = state.FrameInstances,
            };
            job.Schedule(_activeTransforms).Complete();
        }
        private void UpdateFonts(ref LevelFrameState state)
        {
            for (var textIndex = 0; textIndex < _currentCount; textIndex++)
            {
                var prevResourceId = _resourceIds[textIndex];
                var nextResourceId = state.FrameTextInstances.FrameData[textIndex].FontResourceId;
                if (prevResourceId == nextResourceId) continue;
                
                SetFont(textIndex, nextResourceId);
            }
        }
        private void UpdateTexts(ref LevelFrameState state)
        {
            for (var textIndex = 0; textIndex < _currentCount; textIndex++)
            {
                var frameData = state.FrameTextInstances.FrameData[textIndex];
                var textData = state.FrameTextInstances.TextData[textIndex];
                
                var offset = textIndex * MaxSizePerText;
                var length = textData.FillBuffer(_textBuffer, offset);
                var text = _texts[textIndex];
                
                text.SetText(_textBuffer, offset, length);
                text.rectTransform.sizeDelta = frameData.Size;
                text.FontSize = frameData.FontSize;
                text.color = frameData.Color.ToColor();
                
                text.BaseDirection = (TextDirection)frameData.Direction;
                text.WordWrap = frameData.WordWrap;
                text.VerticalAlignment = (VerticalAlignment)frameData.VerticalAlignment;
                text.HorizontalAlignment = (HorizontalAlignment)frameData.HorizontalAlignment;
                text.OverEdge = (TextOverEdge)frameData.OverEdge;
                text.UnderEdge = (TextUnderEdge)frameData.UnderEdge;
                text.LeadingDistribution = (LeadingDistribution)frameData.LeadingDistribution;
            }
        }
        
        // Text
        
        private void SetFont(int textIndex, int fontResourceId)
        {
            _resourceIds[textIndex] = fontResourceId;
            var text = _texts[textIndex];
            var font = _fontRegistry.GetFont(fontResourceId);
            text.Font = font;
        }
        private void ResetFont(int textIndex)
        {
            _resourceIds[textIndex] = IdRules.InvalidResourceId;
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