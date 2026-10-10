using System;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;

namespace BH.Services.Shared.Search.Models
{
    // What a result POINTS AT, unboxed: every id is an IPrimitiveInt or an IPrimitiveGuid, so two fields
    // cover them. Not `object` (one boxing per entry per rebuild) and not StructLayout-overlapped.
    // Which field is used is the provider's business; a domain never sees another domain's entries.

    /// <summary> The id a search result refers to, as an untyped int/Guid pair. </summary>
    public readonly struct SearchPayload : IEquatable<SearchPayload>
    {
        public readonly int Int;
        public readonly Guid Guid;

        private SearchPayload(int intValue, Guid guidValue)
        {
            Int = intValue;
            Guid = guidValue;
        }

        public static SearchPayload FromInt(int value) => new(value, System.Guid.Empty);
        public static SearchPayload FromGuid(Guid value) => new(0, value);

        public static SearchPayload Of(ObjectId id) => FromInt(id.value);
        public static SearchPayload Of(TextureResourceId id) => FromInt(id.value);
        public static SearchPayload Of(FontResourceId id) => FromInt(id.value);
        public static SearchPayload Of(AudioResourceId id) => FromInt(id.value);
        public static SearchPayload Of(ShapeId id) => FromGuid(id.value);
        public static SearchPayload Of(ThemeId id) => FromGuid(id.value);
        public static SearchPayload Of(EffectId id) => FromGuid(id.value);
        public static SearchPayload Of(PrefabId id) => FromGuid(id.value);

        public ObjectId AsObjectId() => new(Int);
        public TextureResourceId AsTextureResourceId() => new(Int);
        public FontResourceId AsFontResourceId() => new(Int);
        public AudioResourceId AsAudioResourceId() => new(Int);
        public ShapeId AsShapeId() => new(Guid);
        public ThemeId AsThemeId() => new(Guid);
        public EffectId AsEffectId() => new(Guid);
        public PrefabId AsPrefabId() => new(Guid);

        public bool Equals(SearchPayload other) => Int == other.Int && Guid.Equals(other.Guid);
        public override bool Equals(object obj) => obj is SearchPayload other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Int, Guid);

        public static bool operator ==(SearchPayload a, SearchPayload b) => a.Equals(b);
        public static bool operator !=(SearchPayload a, SearchPayload b) => !a.Equals(b);
    }
}
