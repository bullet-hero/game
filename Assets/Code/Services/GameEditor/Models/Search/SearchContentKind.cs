using System;
using BH.SDK.Models.Enums;

namespace BH.Services.GameEditor.Models.Search
{
    // The axis a domain deliberately is not. SearchDomain says which COLLECTION an entry came from,
    // which is what a locked picker fixes - every Rect/Shape/Text/Effect/Prefab object lives in
    // SearchDomain.Object because the picker that asks for one asks for an object, not for a subtype.
    // Content search asks the other question: the author knows they are looking for a text, or for an
    // audio track, and that cuts ACROSS the domain split rather than along it.
    //
    // One axis rather than "an ObjectType filter plus an AudioTrack domain toggle", because those are
    // one row of buttons on screen and a row whose buttons run through two different mechanisms
    // eventually behaves like two rows. An audio track is not an object and never gets an ObjectType,
    // so the enum is its own thing rather than ObjectType with a member bolted on.
    //
    // Only two sources answer it. Everything else - commands, and every resource domain - leaves it
    // None, which is why a narrowed mask drops such an entry instead of keeping it: a thing with no
    // answer to the question is outside the question, exactly like SearchQuery.SpanFilter treats an
    // entry with no span.

    /// <summary> What kind of level content one entry is. Exactly one per entry, None for the rest. </summary>
    public enum SearchContentKind : byte
    {
        None = 0,

        Rect,
        Shape,
        Text,
        Effect,
        Prefab,

        AudioTrack,
    }

    /// <summary> Which content kinds a query accepts. </summary>
    [Flags]
    public enum SearchContentKindMask
    {
        None = 0,

        Rect = 1 << 0,
        Shape = 1 << 1,
        Text = 1 << 2,
        Effect = 1 << 3,
        Prefab = 1 << 4,

        AudioTrack = 1 << 5,

        /// <summary> Every RectObject subtype - what SearchDomain.Object holds. </summary>
        Objects = Rect | Shape | Text | Effect | Prefab,

        All = Objects | AudioTrack,
    }

    public static class SearchContentKindExtensions
    {
        /// <summary> The single-bit mask for one kind, or None for SearchContentKind.None. </summary>
        public static SearchContentKindMask ToMask(this SearchContentKind kind) => kind switch
        {
            SearchContentKind.Rect => SearchContentKindMask.Rect,
            SearchContentKind.Shape => SearchContentKindMask.Shape,
            SearchContentKind.Text => SearchContentKindMask.Text,
            SearchContentKind.Effect => SearchContentKindMask.Effect,
            SearchContentKind.Prefab => SearchContentKindMask.Prefab,
            SearchContentKind.AudioTrack => SearchContentKindMask.AudioTrack,
            _ => SearchContentKindMask.None,
        };

        /// <summary> Whether a query accepting this mask accepts that kind. </summary>
        public static bool Accepts(this SearchContentKindMask mask, SearchContentKind kind)
            => (mask & kind.ToMask()) != SearchContentKindMask.None;

        /// <summary> The kind one RectObject subtype is. Total - every ObjectType has one. </summary>
        public static SearchContentKind FromObjectType(ObjectType type) => type switch
        {
            ObjectType.RectObject => SearchContentKind.Rect,
            ObjectType.ShapeObject => SearchContentKind.Shape,
            ObjectType.TextObject => SearchContentKind.Text,
            ObjectType.EffectObject => SearchContentKind.Effect,
            ObjectType.PrefabObject => SearchContentKind.Prefab,
            _ => SearchContentKind.None,
        };

        /// <summary> What this kind is called on a filter chip. </summary>
        public static string GetLabel(this SearchContentKind kind) => kind switch
        {
            SearchContentKind.Rect => "Rect",
            SearchContentKind.Shape => "Shape",
            SearchContentKind.Text => "Text",
            SearchContentKind.Effect => "Effect",
            SearchContentKind.Prefab => "Prefab",
            SearchContentKind.AudioTrack => "Audio Track",
            _ => string.Empty,
        };
    }
}
