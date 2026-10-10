using System;
using BH.Core;
using BH.Core.Models.Groups;
using BH.Core.Services.Registries;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using BH.Shared.Profiling;
using LightSide;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Providers
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
#endif
    public class TextsProvider : IDisposable
    {
        private readonly FontRegistry _fontRegistry;

        // Refreshed at the top of every Apply, not injected once: TextsGroup is a struct inside LevelState,
        // which is rebuilt on every level load, so a captured reference would outlive its dictionary.
        private TextsGroup _levelTexts;
        private readonly UniTextWorld _prefab;
        private UniTextWorld[] _texts;
        private NativeArray<FontResourceId> _resourceIds;

        // Source holds what the author typed, Output what is drawn (rebuilt per frame by TextComposeJob): one
        // buffer would let the lossy operations consume the source. Paged is load bearing: SetText(char[],
        // ...) RETAINS the array, so pages are only appended (Providers/CLAUDE.md).
        private readonly PagedBufferManaged<char> _source;
        private readonly PagedBufferManaged<char> _output;

        // The appearing mask gets its own buffer rather than a field on TextInstance, because it is
        // a string and TextInstance has to stay unmanaged for BuildInstancesJob. Same slot indexing,
        // same refresh trigger, far shorter slots - it is authored config, not content.
        private readonly PagedBufferManaged<char> _masks;

        private NativeArray<ObjectId> _slotOwners;
        private NativeArray<uint> _slotVersions;
        private NativeArray<int> _sourceLengths;
        private NativeArray<int> _maskLengths;
        private NativeArray<int> _outputLengths;

        private readonly Transform _root;
        private int _currentCount;

        // One slot is exactly what the format lets a text hold, so a legal string can never overrun
        // one and the two buffers index identically. It also has to be a power-of-two count of slots
        // per page for the view's shift/mask addressing.
        private const int SlotLength = ValueRules.MaxGameString;
        private const int SlotsPerPage = 64;

        // Masks are two orders of magnitude shorter, so they get their own slot size and a
        // correspondingly larger page - one page covers the whole pool at any sane capacity.
        private const int MaskSlotLength = TextRules.MaxAppearingMask;
        private const int MaskSlotsPerPage = 1024;

        /// <summary> Colliders Only: hides every level text; inframe ones (the avatar's eyes) stay.
        /// Not done through LocalActiveMasks, which composes down to children and would remove their
        /// collision too. </summary>
        public bool HideLevelTexts { get; set; }

        public TextsProvider(GameResources gameResources, FontRegistry fontRegistry,
            FrameCapacities capacities)
        {
            _fontRegistry = fontRegistry;
            var maxCount = capacities.Texts;
            _prefab = gameResources.TextPrefab;

            _texts = new UniTextWorld[maxCount];
            _resourceIds = new NativeArray<FontResourceId>(maxCount, Allocator.Persistent);

            _source = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, maxCount);
            _output = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, maxCount);
            _masks = new PagedBufferManaged<char>(MaskSlotLength, MaskSlotsPerPage, maxCount);

            _slotOwners = new NativeArray<ObjectId>(maxCount, Allocator.Persistent);
            _slotVersions = new NativeArray<uint>(maxCount, Allocator.Persistent);
            _sourceLengths = new NativeArray<int>(maxCount, Allocator.Persistent);
            _maskLengths = new NativeArray<int>(maxCount, Allocator.Persistent);
            _outputLengths = new NativeArray<int>(maxCount, Allocator.Persistent);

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
            NativeArrayUtils.Resize(ref _slotOwners, maxCount);
            NativeArrayUtils.Resize(ref _slotVersions, maxCount);
            NativeArrayUtils.Resize(ref _sourceLengths, maxCount);
            NativeArrayUtils.Resize(ref _maskLengths, maxCount);
            NativeArrayUtils.Resize(ref _outputLengths, maxCount);

            // Grow-only, and never shrunk back on the way down: the pages a shrink would free are
            // exactly the ones a still-live UniTextWorld might be reading, and a text pool's ceiling
            // is small enough that holding onto the high-water mark costs nothing worth the risk.
            _source.EnsureSlots(maxCount);
            _output.EnsureSlots(maxCount);
            _masks.EnsureSlots(maxCount);

            if (maxCount > previousCount) CreateTexts(previousCount, maxCount);
        }

        // TEXT ORDERS AGAINST LEVEL CONTENT BY DISTANCE (WorldBatcher), so no SortingGroup. Do NOT reach for
        // a per-text SortingOrder: it outranks distance in Unity's transparent sort key while the ECS quads
        // have none, so all texts sort above or below ALL content.

        /// <summary> Instantiates pool slots. </summary>
        private void CreateTexts(int fromIndex, int toIndex)
        {
            for (var textIndex = fromIndex; textIndex < toIndex; textIndex++)
            {
                // Instantiated parentless and reparented; the order once mattered to the batcher and now is
                // merely equivalent to instantiating under _root.
                var text = Object.Instantiate(_prefab, Vector3.zero, Quaternion.identity);
                text.transform.SetParent(_root, false);

                _texts[textIndex] = text;

                ResetFont(textIndex);
                ResetSlot(textIndex);
                Disable(textIndex);
            }
        }

        public void Dispose()
        {
            _resourceIds.Dispose();
            _slotOwners.Dispose();
            _slotVersions.Dispose();
            _sourceLengths.Dispose();
            _maskLengths.Dispose();
            _outputLengths.Dispose();

            _source.Dispose();
            _output.Dispose();
            _masks.Dispose();

            if (_root) Object.Destroy(_root.gameObject);
        }

        public void Apply(ref LevelFrameState state, TextsGroup texts)
        {
            // The pool exists only as _root's children, so a destroyed root is the whole pool being
            // gone - see AudioProvider.Apply for the teardown order that produces it.
            if (!_root) return;

            _levelTexts = texts;
            SetTextsActive(state.FrameIds.TextInstanceCount);
            RefreshSources(ref state);
            Compose(ref state);
            Update(ref state);
        }

        // Force every active text disabled/reset immediately (LevelPlayer.ClearFrame). Resetting fonts and
        // slot owners makes a level SWAP safe: FontResourceId and ObjectId repeat across levels, so a kept id
        // would compare equal and never be reassigned.
        public void Clear()
        {
            if (!_root) return; // the pool is _root's children - see AudioProvider.Apply

            SetTextsActive(0);
            for (var textIndex = 0; textIndex < _texts.Length; textIndex++)
            {
                ResetFont(textIndex);
                ResetSlot(textIndex);
            }
        }

        // Update's "prev == next resourceId" check cannot see the same FontResourceId now pointing at a
        // different UniTextFont (ReimportFont registers a fresh one). Called after a reimport to reassign
        // those texts.
        public void RefreshFont(FontResourceId fontResourceId)
        {
            for (var textIndex = 0; textIndex < _resourceIds.Length; textIndex++)
            {
                if (_resourceIds[textIndex] != fontResourceId) continue;
                _fontRegistry.TryGetFont(fontResourceId, out var font);
                _texts[textIndex].Font = font;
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

        // The only place a managed string is touched per frame, and it is skipped for every slot
        // whose owner and text version both match what was copied last time - which, once a frame
        // settles, is all of them.
        private void RefreshSources(ref LevelFrameState state)
        {
            for (var textIndex = 0; textIndex < _currentCount; textIndex++)
            {
                var objectId = state.FrameTextInstances.TextObjectIds[textIndex];
                if (!_levelTexts.TryGet(objectId, out var entry))
                {
                    _slotOwners[textIndex] = objectId;
                    _slotVersions[textIndex] = TextsGroup.NullVersion;
                    _sourceLengths[textIndex] = 0;
                    _maskLengths[textIndex] = 0;
                    continue;
                }

                if (_slotOwners[textIndex] == objectId && _slotVersions[textIndex] == entry.Version) continue;

                _sourceLengths[textIndex] = CopyInto(_source, textIndex, entry.Text, SlotLength);
                _maskLengths[textIndex] = CopyInto(_masks, textIndex, entry.Mask, MaskSlotLength);

                _slotOwners[textIndex] = objectId;
                _slotVersions[textIndex] = entry.Version;
            }
        }

        // The clamp goes through SurrogateUtils, not Math.Min: a slot boundary between the halves of an
        // astral character would copy one half, which UniText answers with U+FFFD. A string within its slot
        // is unaffected.

        /// <summary> Copies a managed string into one slot, clamped to what the slot holds, and
        /// reports how much landed there. </summary>
        private static int CopyInto(PagedBufferManaged<char> buffer, int slotIndex, string value, int slotLength)
        {
            if (string.IsNullOrEmpty(value)) return 0;

            var length = SurrogateUtils.ClampLength(value, slotLength);
            if (length <= 0) return 0;

            value.CopyTo(0, buffer.GetPage(slotIndex), buffer.GetOffsetInPage(slotIndex), length);
            return length;
        }

        // Scheduled and completed inside Apply, which runs in Update. That placement is a
        // requirement, not a convenience: UniText retains the output pages and meshes them later in
        // the frame, so the next frame's job must not start before that has happened.
        private void Compose(ref LevelFrameState state)
        {
            if (_currentCount <= 0) return;

            var job = new TextComposeJob
            {
                Source = _source.View,
                SourceLengths = _sourceLengths,
                Masks = _masks.View,
                MaskLengths = _maskLengths,
                FrameTextData = state.FrameTextInstances.FrameTextData,
                Output = _output.View,
                OutputLengths = _outputLengths,
            };
            using (Profile.TextJobs())
                job.Schedule(_currentCount, constants.jobInnerBatchCount).Complete();
        }

        private void Update(ref LevelFrameState state)
        {
            for (var textIndex = 0; textIndex < _currentCount; textIndex++)
            {
                var frameData = state.FrameTextInstances.FrameTextData[textIndex];
                var text = _texts[textIndex];

                var instanceIndex = state.FrameIds.TextIndex2Index[textIndex];

                // Textures have honoured this since they were written; text never did, so a text
                // object switched invisible - or one whose parent was - kept rendering.
                if (!state.FrameInstances.GlobalActiveMasks[instanceIndex]
                    || (HideLevelTexts && !state.FrameTextInstances.TextObjectIds[textIndex].IsInframe()))
                {
                    text.SetText(_output.GetPage(textIndex), _output.GetOffsetInPage(textIndex), 0);
                    continue;
                }

                var instanceTransform = state.FrameInstances.GlobalTransforms[instanceIndex];
                instanceTransform.ApplyTo(text.rectTransform);

                text.SetText(_output.GetPage(textIndex), _output.GetOffsetInPage(textIndex), _outputLengths[textIndex]);

                // All four unconditionally, FontSize taking the CEILING: UniText ignores FontSize while
                // AutoSize is on and ignores the band while it is off, and a plain key resolves to a band
                // with equal edges.
                text.AutoSize = frameData.AutoSize;
                text.MinFontSize = frameData.FontSizeMin;
                text.MaxFontSize = frameData.FontSizeMax;
                text.FontSize = frameData.FontSizeMax;
                text.color = frameData.Color.ToColor();

                text.WordWrap = frameData.WordWrap;
                text.VerticalAlignment = (VerticalAlignment)frameData.VerticalAlignment;
                text.HorizontalAlignment = (HorizontalAlignment)frameData.HorizontalAlignment;

                var prevResourceId = _resourceIds[textIndex];
                var nextResourceId = frameData.FontResourceId;
                if (prevResourceId != nextResourceId)
                    SetFont(textIndex, nextResourceId);
            }
        }

        // Text

        // A font whose file failed to load never reaches FontRegistry (RegistryManager keeps the
        // level open without it), while every text object still references its id. A miss leaves the
        // slot without a font - that text draws nothing and the rest of the level plays on.
        private void SetFont(int textIndex, FontResourceId fontResourceId)
        {
            _resourceIds[textIndex] = fontResourceId;
            var text = _texts[textIndex];
            if (!_fontRegistry.TryGetFont(fontResourceId, out var font))
                BHLogger.LogWarning<TextsProvider>($"No font registered for {fontResourceId}, " +
                                                   $"text {textIndex} draws nothing");
            text.Font = font;
        }

        private void ResetFont(int textIndex)
        {
            _resourceIds[textIndex] = FontResourceId.Null;
            var text = _texts[textIndex];
            text.Font = null;
        }

        private void ResetSlot(int textIndex)
        {
            _slotOwners[textIndex] = ObjectId.Null;
            _slotVersions[textIndex] = TextsGroup.NullVersion;
            _sourceLengths[textIndex] = 0;
            _maskLengths[textIndex] = 0;
            _outputLengths[textIndex] = 0;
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
            text.SetText(_output.GetPage(textIndex), _output.GetOffsetInPage(textIndex), 0);
        }
    }
}