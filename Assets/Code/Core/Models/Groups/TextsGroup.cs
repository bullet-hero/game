using System;
using System.Collections.Generic;
using BH.Core.Services;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives;

namespace BH.Core.Models.Groups
{
    // A group of its own because every *Instances group goes into a job whole and must stay unmanaged, and a
    // string is not. Jobs never see it; TextsProvider copies out on the main thread, for changed slots only.

    /// <summary>
    /// Per-object display text, keyed by ObjectId, with a version stamp so a consumer caching one
    /// can tell a re-typed string from an unchanged one.
    /// </summary>
    public struct TextsGroup : IDisposable
    {
        /// <summary> What a slot that has never been written reads as - no entry can produce it. </summary>
        public const uint NullVersion = 0u;

        private readonly Dictionary<ObjectId, Entry> _texts;
        private readonly LocalizationService _localization;

        public TextsGroup(int capacity, LocalizationService localization)
        {
            _texts = new Dictionary<ObjectId, Entry>(capacity);
            _localization = localization;
        }

        /// <summary> How many objects currently carry text. </summary>
        public int Count => _texts.Count;

        // A version is the entry's CONTENT hashed, never a counter (as in EffectInstancesGroup): this struct
        // is copied by value, so every copy would count on its own. Re-writing an identical string is not an
        // edit.

        // The appearing mask lives beside the text so ONE version stamp is enough: both are managed strings
        // changing only on an edit, and a second store could disagree about whether a slot is current.

        // An entry keeps the AUTHORED IString beside the resolved string, so a language switch re-resolves in
        // place. Source is null for runtime text (avatar, overlays): skipped by RefreshLanguage, since it is
        // rewritten every frame and wrapping it would allocate per text per frame.

        /// <summary> Writes an object's authored text and appearing mask, resolving the text against
        /// the active language. </summary>
        public void Set(ObjectId objectId, IString source, string mask)
            => _texts[objectId] = new Entry(source, _localization.Resolve(source), mask ?? string.Empty);

        /// <summary> Writes an already-resolved, non-localizable text. </summary>
        public void Set(ObjectId objectId, string text, string mask)
            => _texts[objectId] = new Entry(null, text ?? string.Empty, mask ?? string.Empty);

        /// <summary> Rewrites the authored text, keeping the mask. </summary>
        public void SetText(ObjectId objectId, IString source)
            => Set(objectId, source, _texts.TryGetValue(objectId, out var entry) ? entry.Mask : string.Empty);

        /// <summary> Rewrites an already-resolved text, keeping the mask. </summary>
        public void SetText(ObjectId objectId, string text)
            => Set(objectId, text, _texts.TryGetValue(objectId, out var entry) ? entry.Mask : string.Empty);

        /// <summary> Rewrites the appearing mask, keeping the text. </summary>
        public void SetMask(ObjectId objectId, string mask)
        {
            if (!_texts.TryGetValue(objectId, out var entry))
            {
                Set(objectId, string.Empty, mask);
                return;
            }
            _texts[objectId] = new Entry(entry.Source, entry.Text, mask ?? string.Empty);
        }

        // A managed group has a default state and must survive it: a session that never loads a level still
        // holds a default LevelState whose Dispose runs unconditionally, and a null Dictionary would throw.

        /// <summary> Re-resolves every localizable entry against the language that is active now.
        /// Does nothing when no level is loaded. </summary>
        public void RefreshLanguage()
        {
            if (_texts == null || _texts.Count == 0) return;

            var objectIds = new ObjectId[_texts.Count];
            _texts.Keys.CopyTo(objectIds, 0);

            foreach (var objectId in objectIds)
            {
                var entry = _texts[objectId];
                if (entry.Source == null) continue;

                _texts[objectId] = new Entry(entry.Source, _localization.Resolve(entry.Source), entry.Mask);
            }
        }

        /// <summary> Reads an object's text and version. False when the object has no entry - which
        /// is ordinary, not an error: a text object is registered when it enters LevelState. </summary>
        public bool TryGet(ObjectId objectId, out Entry entry) => _texts.TryGetValue(objectId, out entry);

        /// <summary> An object's text, or empty when it has no entry. </summary>
        public string Get(ObjectId objectId) => _texts.TryGetValue(objectId, out var entry) ? entry.Text : string.Empty;

        public bool Contains(ObjectId objectId) => _texts.ContainsKey(objectId);

        public void Remove(ObjectId objectId) => _texts.Remove(objectId);

        /// <summary> Drops every entry, e.g. on level unload. </summary>
        public void Clear() => _texts?.Clear();

        public void Dispose() => Clear();

        // Zero is reserved for "never written" (TextsProvider stamps it into a slot with no entry): a real
        // hash of zero would look current and hold the previous string forever, so it is folded to one.

        /// <summary> The version an entry with this content carries; never NullVersion. </summary>
        public static uint GetContentHash(string text, string mask)
        {
            var hash = unchecked((uint)HashCode.Combine(text, mask));
            return hash == NullVersion ? 1u : hash;
        }

        /// <summary> One object's text and appearing mask, plus the version they hash to. </summary>
        public readonly struct Entry
        {
            /// <summary> The authored value the text was resolved from, or null when it was handed
            /// over already resolved and no language can change it. </summary>
            public readonly IString Source;

            public readonly string Text;
            public readonly string Mask;
            public readonly uint Version;

            public Entry(IString source, string text, string mask)
            {
                Source = source;
                Text = text;
                Mask = mask;
                Version = GetContentHash(text, mask);
            }
        }
    }
}
