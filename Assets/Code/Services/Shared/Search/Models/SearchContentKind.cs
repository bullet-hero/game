using System;
using BH.SDK.Models.Enums;

namespace BH.Services.Shared.Search.Models
{
    // Not SearchDomain (which COLLECTION) and not ObjectType (an audio track is no object): its own axis,
    // cutting ACROSS domains. Only two sources answer it; the rest leave None, which a narrowed mask drops
    // - outside the question, like SearchQuery.SpanFilter on an entry with no span.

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
