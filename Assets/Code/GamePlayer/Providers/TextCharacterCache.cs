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
    // The glyph-atlas warm-up pool: one hidden UniTextWorld per font, holding that font's whole
    // character set, so UniText rasterizes the glyphs once at load instead of stalling the first
    // frame each character appears on. Not part of the per-frame pipeline - LevelPlayer drives it at
    // level open and close.
    //
    // The sets are read straight off the level (LevelHints.FontCharacters) rather than computed
    // here by walking every text object, which is what this used to do through Core's
    // FontCharacterCache. That walk was load-time work repeated on every open for an answer the
    // editor already knows, and it had nowhere to put the result. Now the editor writes it into the
    // level and the player takes it at its word.
    //
    // Consequently every step here is optional by design. A level with no sets - hand-written,
    // foreign, or simply older than the field - warms nothing and renders exactly the same, just
    // paying for glyphs as they first appear. Never treat an absent or empty set as an error, and
    // never "fix" it by rebuilding at load: that is the cost this exists to avoid.

    /// <summary> Warms each font's glyph atlas from the level's own advisory character sets. </summary>
    public class TextCharacterCache : IDisposable
    {
        private readonly FontRegistry _fontRegistry;
        private readonly LocalizationService _localization;
        private readonly UniTextWorld _prefab;
        private UniTextWorld[] _texts;
        private NativeArray<FontResourceId> _resourceIds;

        private readonly Transform _root;
        private int _currentCount;
        private bool _disposed;
        
        public TextCharacterCache(ResourceSettings resourceSettings, GameResources gameResources,
            FontRegistry fontRegistry, LocalizationService localization)
        {
            _fontRegistry = fontRegistry;
            _localization = localization;
            _prefab = gameResources.TextCachePrefab;

            _root = new GameObject("TextCaches").transform;

            _texts = Array.Empty<UniTextWorld>();
            _resourceIds = new NativeArray<FontResourceId>(0, Allocator.Persistent);
            EnsureCapacity(resourceSettings.InitialDefinedFonts);
        }

        // Grow-only and unbounded, matching how the resource registries are sized: ResourceSettings
        // gives a starting count, not a ceiling. A ceiling here would be a second, weaker limit on
        // top of the one that already decides this - LevelHints.FontCharacters' own cap - and it
        // could only ever manifest as a font silently rendering unwarmed.
        //
        // No shrink, unlike TextsProvider's pool: nothing drives one (the cache is rebuilt per level,
        // not per frame), and a level that needed six fonts is overwhelmingly likely to be followed
        // by another needing about as many. Shrinking would trade a few kilobytes for destroying and
        // re-instantiating GameObjects on every level change.
        private void EnsureCapacity(int count)
        {
            if (count <= _texts.Length) return;

            var previousCount = _texts.Length;
            Array.Resize(ref _texts, count);
            NativeArrayUtils.Resize(ref _resourceIds, count);

            for (var textIndex = previousCount; textIndex < count; textIndex++)
            {
                _texts[textIndex] = Object.Instantiate(_prefab, Vector3.zero, Quaternion.identity, _root);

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

                // Grown here rather than up front: the count is only known once the unusable entries
                // (empty sets, fonts resolving to nothing in this language) have been skipped, so
                // sizing off FontCharacters.Count would over-allocate on exactly the levels that
                // warm the least.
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
