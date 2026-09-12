using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Events;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Views.Brief
{
    // WHAT GOES IN A BRIEF LINE, decided once for six tabs instead of six times in six views. Three
    // rules it follows, and they are what stop the line drifting back into the debug readout it was:
    //
    // 1. AN ID SLOT FIRST wherever an id is worth reading at a glance. It is the one thing the
    //    fields below never show, it is what a bug report and a generator argument are written in,
    //    and a fixed position makes the line scannable across tabs. Two things it is NOT: the PARENT
    //    id that used to sit beside it (the Parent button one row down is that answer, and a better
    //    one), and a GUID (see ForPrefabMode).
    // 2. WHAT THE SELECTION IS, in the author's own words - a name, a type, a track, a count.
    // 3. WHAT IS WRONG WITH IT, as a status, or nothing. Every failure named here is silent
    //    everywhere else on screen: an object outside its parent's span renders nowhere and reports
    //    nothing, an inactive ancestor hides a subtree whose own Active toggle is ticked, a missing
    //    preset or clip looks exactly like one that loaded. None of them is invalid data - they are
    //    legal states the author probably did not mean, which is why they are advisory.
    //
    // Pure by construction: models in, BriefLine out. No ILocalizedText (the view resolves), no
    // Unity, no registries - anything that needs a registry (a clip's file name, whether it loaded)
    // arrives already resolved, as an argument.
    public static class BriefInfoFormatter
    {
        public const string KeyId = "editor_brief_id";
        public const string KeyAudioId = "editor_brief_audio-id";
        public const string KeyStartFrame = "editor_brief_start-frame";
        public const string KeyNamed = "editor_brief_named";
        public const string KeyObjects = "editor_brief_objects";
        public const string KeyTypes = "editor_brief_types";
        public const string KeyKeyframes = "editor_brief_keyframes";
        public const string KeyTracks = "editor_brief_tracks";
        public const string KeyPresets = "editor_brief_presets";
        public const string KeyEventKey = "editor_brief_event-key";
        public const string KeyBpm = "editor_brief_bpm";
        public const string KeyBeatsPerBar = "editor_brief_beats-per-bar";

        public const string KeyNotPlaying = "editor_brief_not-playing";
        public const string KeyHiddenByParent = "editor_brief_hidden-by-parent";
        public const string KeyPresetMissing = "editor_brief_preset-missing";
        public const string KeyClipMissing = "editor_brief_clip-missing";
        public const string KeyBeatOverlap = "editor_brief_beat-overlap";

        // ==================== Object ====================

        /// <summary> The Object tab's line: what is selected, and whether it reaches the screen. </summary>
        public static BriefLine ForObjects(IReadOnlyList<RectObject> objects, IObjectScope scope)
        {
            if (objects == null || objects.Count == 0) return BriefLine.Empty;

            var parts = new List<BriefPart>(3);
            if (objects.Count > 1)
            {
                parts.Add(BriefPart.Localized(KeyObjects, objects.Count));
                parts.Add(BriefPart.Localized(KeyTypes, CountTypes(objects)));
                return new BriefLine(parts);
            }

            var obj = objects[0];
            parts.Add(BriefPart.Localized(KeyId, obj.ObjectId.value));
            parts.Add(BriefPart.Literal(TypeName(obj.GetModelType())));
            if (!string.IsNullOrEmpty(obj.Name)) parts.Add(BriefPart.Localized(KeyNamed, obj.Name));

            return new BriefLine(parts, ObjectStatus(obj, scope));
        }

        // The two are ordered rather than merged: an object that plays on no frame at all is the
        // bigger surprise, and a hidden parent is more often deliberate. One line, so one wins.
        private static BriefStatus ObjectStatus(RectObject obj, IObjectScope scope)
        {
            if (scope?.Objects == null) return BriefStatus.None;

            // A TEMPLATE ROOT PASSES BOTH TESTS VACUOUSLY, and running them on it reported the
            // first one as a failure: Prefab.Root is not an entry in Objects, so TryResolve falls
            // into its "no such object" branch and answers false - which read as "does not play"
            // on every root the author selected. The root has no span of its own (the template's
            // FrameDuration is its length) and no parent to be clipped by or hidden behind.
            if (obj.ObjectId == ObjectId.PrefabRoot) return BriefStatus.None;

            if (!FrameSpanFitMath.TryResolve(scope, obj.ObjectId, out _))
                return BriefStatus.Warning(KeyNotPlaying);

            return ActiveMath.IsAncestryActive(obj, scope)
                ? BriefStatus.None
                : BriefStatus.Warning(KeyHiddenByParent);
        }

        private static int CountTypes(IReadOnlyList<RectObject> objects)
        {
            var mask = 0;
            for (var i = 0; i < objects.Count; i++) mask |= 1 << (int)objects[i].GetModelType();

            var count = 0;
            while (mask != 0)
            {
                count += mask & 1;
                mask >>= 1;
            }
            return count;
        }

        // A LITERAL, not a key, and the same five words the type dropdown in EditorScreen.uxml lists
        // as its `choices` - the brief line must not name a type differently from the control that
        // sets it two rows below. Translating them would break that pairing, since those choices are
        // authored in markup and bound to nothing.
        private static string TypeName(ObjectType type)
        {
            switch (type)
            {
                case ObjectType.RectObject: return "Rect";
                case ObjectType.ShapeObject: return "Shape";
                case ObjectType.EffectObject: return "Effect";
                case ObjectType.TextObject: return "Text";
                case ObjectType.PrefabObject: return "Prefab";
                default: return type.ToString();
            }
        }

        // ==================== Keyframe ====================

        /// <summary> The Keyframe tab's line: which key, on which track, or how many of them. </summary>
        public static BriefLine ForKeys(IReadOnlyList<KeyId> keys, int trackCount)
        {
            if (keys == null || keys.Count == 0) return BriefLine.Empty;

            var parts = new List<BriefPart>(2);
            if (keys.Count > 1)
            {
                parts.Add(BriefPart.Localized(KeyKeyframes, keys.Count));
                parts.Add(BriefPart.Localized(KeyTracks, trackCount));
                return new BriefLine(parts);
            }

            var key = keys[0];
            if (key.IsEventKey) parts.Add(BriefPart.Localized(KeyEventKey));
            else if (key.IsAudioKey) parts.Add(BriefPart.Localized(KeyAudioId, key.AsAudioId.value));
            else parts.Add(BriefPart.Localized(KeyId, key.AsObjectId.value));

            parts.Add(BriefPart.Literal(((KeyTrack)key.Track).ToString()));
            return new BriefLine(parts);
        }

        // ==================== Effect ====================

        /// <summary>
        /// The Effect tab's line. <paramref name="presetName"/> is the EffectData's own name, already
        /// resolved by the view - the level carrying no such preset is the one thing this tab can be
        /// wrong about, and the only status it raises.
        /// </summary>
        public static BriefLine ForEffects(IReadOnlyList<EffectObject> objects, int presetCount,
            string presetName, bool presetFound)
        {
            if (objects == null || objects.Count == 0) return BriefLine.Empty;

            var parts = new List<BriefPart>(2);
            if (objects.Count > 1)
            {
                parts.Add(BriefPart.Localized(KeyObjects, objects.Count));
                parts.Add(BriefPart.Localized(KeyPresets, presetCount));
            }
            else
            {
                parts.Add(BriefPart.Localized(KeyId, objects[0].ObjectId.value));
                if (!string.IsNullOrEmpty(presetName)) parts.Add(BriefPart.Localized(KeyNamed, presetName));
            }

            return new BriefLine(parts, presetFound ? BriefStatus.None : BriefStatus.Error(KeyPresetMissing));
        }

        // ==================== Audio ====================

        /// <summary>
        /// The Audio tab's line. <paramref name="clipName"/> is the resource's own title and
        /// <paramref name="clipLoaded"/> whether the registry actually holds it - both resolved by
        /// the view, since neither is in the model.
        /// </summary>
        public static BriefLine ForAudio(IReadOnlyList<LevelTrack> tracks, string clipName, bool clipLoaded)
        {
            if (tracks == null || tracks.Count == 0) return BriefLine.Empty;

            var parts = new List<BriefPart>(2);
            if (tracks.Count > 1)
            {
                parts.Add(BriefPart.Localized(KeyTracks, tracks.Count));
                return new BriefLine(parts);
            }

            parts.Add(BriefPart.Localized(KeyId, tracks[0].AudioId.value));
            if (!string.IsNullOrEmpty(clipName)) parts.Add(BriefPart.Localized(KeyNamed, clipName));

            return new BriefLine(parts, clipLoaded ? BriefStatus.None : BriefStatus.Error(KeyClipMissing));
        }

        // ==================== Prefab Mode ====================

        // THE ONE TAB WITH NO ID SLOT, and the exception is the id itself rather than the rule: a
        // PrefabId is a 36-character GUID, and the tab already shows it in a read-only, selectable
        // TextField one row below. A header line is for what can be read at a glance; a GUID is for
        // copying, and a field is the better place to copy one from.

        /// <summary> The Prefab tab's line: which template is open, and how much is in it. </summary>
        public static BriefLine ForPrefabMode(string name, int objectCount)
        {
            var parts = new List<BriefPart>(2);
            if (!string.IsNullOrEmpty(name)) parts.Add(BriefPart.Localized(KeyNamed, name));
            parts.Add(BriefPart.Localized(KeyObjects, objectCount));

            return new BriefLine(parts);
        }

        // ==================== Beat ====================

        // A segment is addressed by its own start frame everywhere in this project - operations,
        // selection, inspector - so that number IS its id slot, and `start=` rather than `id=` is
        // what says so.

        /// <summary> The Beat tab's line: which segment, at what tempo. </summary>
        public static BriefLine ForBeat(BeatSegment segment, bool overlapsNeighbour)
        {
            if (segment == null) return BriefLine.Empty;

            var parts = new List<BriefPart>(4) { BriefPart.Localized(KeyStartFrame, segment.Span.StartFrame) };
            if (!string.IsNullOrEmpty(segment.Name)) parts.Add(BriefPart.Localized(KeyNamed, segment.Name));
            parts.Add(BriefPart.Localized(KeyBpm, segment.BPM));
            parts.Add(BriefPart.Localized(KeyBeatsPerBar, segment.BeatsPerBar));

            return new BriefLine(parts,
                overlapsNeighbour ? BriefStatus.Warning(KeyBeatOverlap) : BriefStatus.None);
        }
    }
}
