using System;
using System.Collections.Generic;
using BH.Core.Services;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives;

namespace BH.Core.Models.Groups
{
    // Where a text object's resolved display string lives. It is a group of its own rather than a
    // field of TextInstancesGroup, and the reason is the job boundary, not the data: every
    // *Instances group is handed to a job WHOLE (BuildInstancesJob takes RectInstancesGroup,
    // ShapeInstancesGroup, EffectInstancesGroup and TextInstancesGroup as fields), so those groups
    // have to stay unmanaged, and a string is not. LevelState itself never enters a job - it is a
    // field on GameData that everything takes as `ref LevelState` - so it carries managed groups
    // like this one at no cost.
    //
    // The string used to be a NativeHashMap<ObjectId, FixedString512Bytes> on TextInstancesGroup,
    // which cost a 512-byte copy per text per frame to carry data that changes only when the author
    // types, capped a text at whatever fitted in UTF-8, and made the SDK's character limit and the
    // storage's disagree.
    //
    // Jobs never see this type; GamePlayer's TextsProvider copies out of it on the main thread, and
    // only for slots that actually changed.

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

        // A version is the entry's CONTENT, hashed - not a count of how many times it was written,
        // the same call EffectInstancesGroup makes for its states. A monotonic counter would have to
        // live in the group as a plain int, and this group is a struct copied by value (providers
        // cache one, jobs' callers pass one around), so every copy would count on its own and the
        // consumer's cache would go stale against whichever copy it did not see. With a content hash
        // the whole group is behind references and a copy is free of consequence.
        //
        // Re-writing an identical string therefore is not an edit, and that is correct rather than
        // merely cheap: the consumer's copy of it is already the right string. Reused ObjectIds
        // across level loads are safe for the same reason - a slot cached from the previous level
        // matches only when the text matches too.
        //
        // A 32-bit collision costs one edit its refresh until the object leaves and re-enters the
        // frame; nothing is corrupted by it.

        // The appearing mask lives here beside the text rather than in its own store, and that is
        // what makes one version stamp enough: both are managed strings the player has to copy into
        // its own buffers, both change only on an author's edit, and a second store would mean a
        // second version that could disagree with this one about whether a slot is current.

        // An entry keeps the AUTHORED IString beside the resolved string, which is what makes a
        // language switch free: re-resolve in place and the player's per-frame slots recopy
        // themselves on the next Apply because that is already how they detect an edit.
        //
        // Source is null for text that was never localizable - the editor's avatar and overlays hand
        // over a runtime-generated string. Those are skipped by RefreshLanguage rather than wrapped
        // in a StringValue, because they are rewritten every frame and wrapping would allocate one
        // per text per frame for a value no language could change.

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

        // A MANAGED GROUP HAS A DEFAULT STATE AND MUST SURVIVE IT. LevelState is a struct held by
        // value on GameData, so a session that never loads a level still holds one with every field
        // at its default - and its Dispose runs unconditionally when the scope is torn down. The
        // unmanaged groups tolerate that on their own (a default NativeHashMap disposes to nothing);
        // a null Dictionary does not, so the two methods anything calls WITHOUT a level check say so
        // themselves. Every other member here is reached only through a loaded level.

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

        // Zero is reserved for "this slot has never been written" - TextsProvider stamps it into a
        // slot whose object carries no entry at all, and a real entry hashing to zero would make
        // that slot look current and leave it holding the previous string forever. Folding it to one
        // costs one text in four billion a version it would otherwise have had of its own.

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
