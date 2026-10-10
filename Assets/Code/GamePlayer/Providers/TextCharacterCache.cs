using System;
using BH.Core;
using BH.Core.Extensions;
using BH.Core.Services;
using BH.Core.Services.Registries;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Hints;
using BH.Shared.Collections;
using LightSide;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Providers
{
    // The glyph-atlas warm-up pool: one hidden text per font holding its whole character set. A slot is a
    // CANVASLESS UniText built here, not CacheText.prefab (a zero-scale UniTextWorld rasterizes nothing). An
    // absent or empty set is NOT an error: Docs/Other/GLYPH_WARM_JUSTIFICATION.md.

    /// <summary> Warms each font's glyph atlas from the level's own advisory character sets. </summary>
    public class TextCharacterCache : IDisposable
    {
        private readonly FontRegistry _fontRegistry;
        private readonly LocalizationService _localization;
        private readonly UniTextRenderMode _renderMode;
        private readonly UniTextFontStack _fontStack;
        private UniText[] _texts;
        private NativeArray<FontResourceId> _resourceIds;

        private readonly Transform _root;
        private int _currentCount;
        private bool _disposed;

        public TextCharacterCache(ResourceSettings resourceSettings, GameResources gameResources,
            FontRegistry fontRegistry, LocalizationService localization)
        {
            _fontRegistry = fontRegistry;
            _localization = localization;
            _renderMode = gameResources.TextPrefab.RenderMode;

            // The prefab's stack is the CJK fallback every level font draws through (the provider only
            // ever sets .Font). A slot without it would warm an ideograph into the OS font's atlas,
            // which is not the atlas the level then draws from.
            _fontStack = gameResources.TextPrefab.FontStack;

            // Deliberately NOT under a Canvas - see the header. Nothing else parents to this root.
            _root = new GameObject("TextCaches").transform;

            _texts = Array.Empty<UniText>();
            _resourceIds = new NativeArray<FontResourceId>(0, Allocator.Persistent);
            EnsureCapacity(resourceSettings.InitialDefinedFonts);
        }

        // Grow-only and unbounded, like the resource registries: a ceiling would be a second, weaker limit on
        // top of LevelHints.FontCharacters' own cap. No shrink: nothing drives one, and it would
        // re-instantiate GameObjects.
        private void EnsureCapacity(int count)
        {
            if (count <= _texts.Length) return;

            var previousCount = _texts.Length;
            Array.Resize(ref _texts, count);
            NativeArrayUtils.Resize(ref _resourceIds, count);

            for (var textIndex = previousCount; textIndex < count; textIndex++)
            {
                _texts[textIndex] = CreateSlot(textIndex);

                ResetFont(textIndex);
                Disable(textIndex);
            }
        }

        // Everything here is about rasterizing, nothing about drawing: the component has no canvas to
        // draw into, so colour and size would change nothing either way. RaycastTarget is off because
        // a Graphic defaults it on and an invisible one still answers a pointer under some modules.
        private UniText CreateSlot(int textIndex)
        {
            var go = new GameObject($"TextCache{textIndex}", typeof(RectTransform));
            go.transform.SetParent(_root, false);

            var text = go.AddComponent<UniText>();
            text.RenderMode = _renderMode;
            text.FontStack = _fontStack;
            text.raycastTarget = false;
            return text;
        }

        public void Dispose()
        {
            _disposed = true;
            _resourceIds.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }

        /// <summary> Points the pool at one level's character sets, growing it to fit. Entries that
        /// resolve to nothing are skipped rather than warmed empty. </summary>
        public void UpdateCache(LevelHints hints)
        {
            if (_disposed) return;

            // _disposed answers "this object was torn down", which is not the same question: Play-mode
            // exit destroys the pool under _root without anyone calling Dispose at all. See
            // AudioProvider.Apply.
            if (!_root) return;

            SetTextsActive(Warm(hints));
        }

        /// <summary> Fills pool slots from the bottom up, one per usable set, and reports how many
        /// ended up in use. </summary>
        private int Warm(LevelHints hints)
        {
            if (hints?.FontCharacters == null) return 0;

            var count = 0;
            foreach (var (fontResourceId, cached) in hints.FontCharacters)
            {
                // Resolved the same way the text itself is, so a localized level warms the alphabet
                // of the language it will actually be read in.
                var characters = _localization.Resolve(cached?.Characters);
                if (string.IsNullOrEmpty(characters)) continue;

                // A font whose file failed to load never reaches FontRegistry, and a slot with no
                // font rasterizes nothing - so it is skipped for the same reason an empty set is.
                if (!_fontRegistry.TryGetFont(fontResourceId, out _)) continue;

                // Grown here, not up front: the count is known only after unusable entries (empty sets, fonts
                // resolving to nothing) are skipped.
                var textIndex = count++;
                EnsureCapacity(count);

                SetFont(textIndex, fontResourceId);
                _texts[textIndex].SetText(characters);
            }

            return count;
        }

        public void ClearCache()
        {
            if (_disposed) return;
            if (!_root) return; // the pool is _root's children - see AudioProvider.Apply

            SetTextsActive(0);
            for (var textIndex = 0; textIndex < _texts.Length; textIndex++)
            {
                ResetFont(textIndex);
                _texts[textIndex].SetText(string.Empty);
            }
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

        // Text

        private void SetFont(int textIndex, FontResourceId fontResourceId)
        {
            _resourceIds[textIndex] = fontResourceId;
            var text = _texts[textIndex];
            _fontRegistry.TryGetFont(fontResourceId, out var font);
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