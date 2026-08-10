using System;
using System.Collections.Generic;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives;

namespace BH.Core.Services
{
    // Where a text object's resolved display string lives, deliberately OUTSIDE LevelState. It used
    // to be a NativeHashMap<ObjectId, FixedString512Bytes> on TextInstancesGroup, which cost a
    // 512-byte copy per text per frame to carry data that changes only when the author types, capped
    // a text at whatever fitted in UTF-8, and made the SDK's character limit and the storage's
    // disagree. A group is read by jobs and must stay unmanaged; a string is managed; so the string
    // moved out rather than the group giving up either property.
    //
    // Registry, not group, on purpose - the same distinction Core's CLAUDE.md already draws: a
    // registry maps an id to a live managed object (Texture, AudioClip, and now string), a group
    // holds unmanaged per-frame data. Jobs never see this type; the player's TextsProvider copies
    // out of it on the main thread, and only for slots that actually changed.

    /// <summary>
    /// Per-object display text, keyed by ObjectId, with a version stamp so a consumer caching one
    /// can tell a re-typed string from an unchanged one.
    /// </summary>
    public class TextRegistry : IDisposable
    {
        private readonly Dictionary<ObjectId, Entry> _texts = new();
        private readonly LocalizationService _localization;
        private int _versionCounter;

        public TextRegistry(LocalizationService localization)
        {
            _localization = localization;
        }

        /// <summary> How many objects currently carry text. </summary>
        public int Count => _texts.Count;

        // Monotonic across the whole registry rather than per object: a consumer compares (owner,
        // version) against what it last copied, and a global counter makes any write anywhere a
        // fresh number, so re-typing the same string still invalidates the copy. Versions are never
        // reused, which is what keeps a wrapped counter from making an edit look like a no-op.

        // The appearing mask lives here beside the text rather than in its own store, and that is
        // what makes one version stamp enough: both are managed strings the player has to copy into
        // its own buffers, both change only on an author's edit, and a second store would mean a
        // second counter that could disagree with this one about whether a slot is current.

        // An entry keeps the AUTHORED IString beside the resolved string, which is what makes a
        // language switch free: re-resolve in place, bump the version, and the player's per-frame
        // slots recopy themselves on the next Apply because that is already how they detect an edit.
        //
        // Source is null for text that was never localizable - the editor's avatar and overlays hand
        // over a runtime-generated string. Those are skipped by RefreshLanguage rather than wrapped
        // in a StringValue, because they are rewritten every frame and wrapping would allocate one
        // per text per frame for a value no language could change.

        /// <summary> Writes an object's authored text and appearing mask, resolving the text against
        /// the active language and stamping a fresh version. </summary>
        public void Set(ObjectId objectId, IString source, string mask)
            => _texts[objectId] = new Entry(source, _localization.Resolve(source), mask ?? string.Empty, ++_versionCounter);

        /// <summary> Writes an already-resolved, non-localizable text. </summary>
        public void Set(ObjectId objectId, string text, string mask)
            => _texts[objectId] = new Entry(null, text ?? string.Empty, mask ?? string.Empty, ++_versionCounter);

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
            _texts[objectId] = new Entry(entry.Source, entry.Text, mask ?? string.Empty, ++_versionCounter);
        }

        // Every entry's version is bumped, localizable or not. A slot whose text did not actually
        // change costs one memcpy of at most MaxGameString characters; making the bump conditional
        // would mean two kinds of entry for a consumer to reason about, for a saving nobody can
        // measure on a switch that happens when a player opens a menu.

        /// <summary> Re-resolves every localizable entry against the language that is active now. </summary>
        public void RefreshLanguage()
        {
            if (_texts.Count == 0) return;

            var objectIds = new ObjectId[_texts.Count];
            _texts.Keys.CopyTo(objectIds, 0);

            foreach (var objectId in objectIds)
            {
                var entry = _texts[objectId];
                var text = entry.Source == null ? entry.Text : _localization.Resolve(entry.Source);
                _texts[objectId] = new Entry(entry.Source, text, entry.Mask, ++_versionCounter);
            }
        }

        /// <summary> Reads an object's text and version. False when the object has no entry - which
        /// is ordinary, not an error: a text object is registered when it enters LevelState. </summary>
        public bool TryGet(ObjectId objectId, out Entry entry) => _texts.TryGetValue(objectId, out entry);

        /// <summary> An object's text, or empty when it has no entry. </summary>
        public string Get(ObjectId objectId) => _texts.TryGetValue(objectId, out var entry) ? entry.Text : string.Empty;

        public bool Contains(ObjectId objectId) => _texts.ContainsKey(objectId);

        public void Remove(ObjectId objectId) => _texts.Remove(objectId);

        // The counter deliberately survives a Clear. Ids are reused across level loads (every scope
        // mints from 1), so resetting it would let a slot cached from the previous level match the
        // new level's object on both owner and version, and keep rendering the old string.

        /// <summary> Drops every entry, e.g. on level unload. Versions keep counting up. </summary>
        public void Clear() => _texts.Clear();

        public void Dispose() => Clear();

        /// <summary> One object's text and appearing mask, plus the version they were written at. </summary>
        public readonly struct Entry
        {
            /// <summary> The authored value the text was resolved from, or null when it was handed
            /// over already resolved and no language can change it. </summary>
            public readonly IString Source;

            public readonly string Text;
            public readonly string Mask;
            public readonly int Version;

            public Entry(IString source, string text, string mask, int version)
            {
                Source = source;
                Text = text;
                Mask = mask;
                Version = version;
            }
        }
    }
}
