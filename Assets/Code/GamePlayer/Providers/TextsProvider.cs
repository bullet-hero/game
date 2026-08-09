using System;
using BH.Core;
using BH.Core.Services.Registries;
using BH.GamePlayer.Models;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using LightSide;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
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

        // UniText world text does not render itself. Every UniTextWorld is fed into a shared
        // WorldBatcher (media.lightside.core) that groups components by a BatchKey of
        // (sortingLayerID, sortingOrder, sortingGroupID, unityLayer, sceneHandle, castShadows) and
        // bakes each group into shard meshes drawn by one MeshRenderer each. World position is not
        // in that key, so texts sharing a key collapse into a single draw and therefore a single
        // sort position - they stop ordering against each other entirely, and against level content
        // they all sort as one blob at their averaged depth. UniText's own docs state this
        // (GettingStarted, "cross-component layer interleaving is not supported").
        //
        // A distinct SortingOrder per text would split them, but sorting order outranks distance in
        // Unity's transparent sort key while the ECS quads carry no sorting order at all (Entities
        // Graphics does not expose one, so they are all effectively 0). Any text on a non-zero order
        // would therefore sort against every quad at once instead of interleaving by depth - the
        // frame's whole text set ends up above or below all level content by the sign of its layer.
        //
        // A SortingGroup per text is what resolves both: it makes sortingGroupID unique, so each
        // text becomes its own group/shard/renderer, AND WorldBatcher parents that shard under this
        // very SortingGroup (WorldBatcher.Upload.cs, GetOrCreateGroup). With every group left on
        // order 0 in the default sorting layer, the per-text renderers land in the same bucket as
        // the quads and Unity resolves all of it by distance - which is exactly the layer-derived z
        // the rest of the pipeline already sorts by. The cost is one draw call per text; the pool is
        // bounded by FrameCapacities.Texts, so that is affordable.

        /// <summary> Instantiates pool slots, each owning the SortingGroup that keeps it
        /// independently sortable. </summary>
        private void CreateTexts(int fromIndex, int toIndex)
        {
            for (var textIndex = fromIndex; textIndex < toIndex; textIndex++)
            {
                // Parentless on purpose: WorldBatcher resolves the owning SortingGroup once and only
                // re-resolves when the transform's parent changes (WorldBatcher.cs, "tr.parent !=
                // slot.lastParent"). Adding the component after the text already sat under _root
                // would never be picked up, so the group has to exist before the reparent below.
                var text = Object.Instantiate(_prefab, Vector3.zero, Quaternion.identity);
                text.transform.SetParent(_root, false);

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
                
                // TODO UniText author know about issue with batcher and ECS compatibility, when he fix it - delete SortingGroup from UniText
                // TODO how he describe it: "I need to unify my batcher with Unity batcher for ECS and SpriteRenderer,
                // TODO I'm not sure if I can do it, but I'll try."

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