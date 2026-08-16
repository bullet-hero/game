using System;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;

namespace BH.Services.GameEditor.Models.Search
{
    // What a result POINTS AT, carried without boxing. Every id in the project is either an
    // IPrimitiveInt or an IPrimitiveGuid (ObjectId/TextureResourceId/FontResourceId/AudioResourceId
    // and EaseType on the int side, ShapeId/ThemeId/EffectId/PrefabId on the Guid side), so two
    // fields cover all of them.
    //
    // `object Payload` would have been shorter to write and is the reason this type exists: a level
    // may hold LevelRules.MaxObjects (262 144) entries, and boxing an ObjectId per entry is 262k
    // allocations on every index rebuild, repeated on every structural edit. The two fields are NOT
    // overlapped via StructLayout either - saving four bytes is not worth a construct that stops
    // being obviously correct the first time someone adds a third field.
    //
    // Nothing here validates which field a domain uses. The provider that wrote the payload is the
    // one that reads it back, and a domain never sees another domain's entries.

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
