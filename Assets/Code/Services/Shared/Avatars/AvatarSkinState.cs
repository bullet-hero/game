using System;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared.Primitives;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    // The body's silhouette and the particles' sprite used to be one field, because a shape WAS a
    // texture. They are different questions now and the split showed it: the body wants a mesh (no
    // padding to overdraw, and it can be any of the 80 shapes), while a VFX Graph particle genuinely
    // wants an image - that path never went through the shape renderer at all.

    [Serializable]
    public struct AvatarSkinState
    {
        // The one field here that is not stored as itself. ShapeId wraps a System.Guid, which Unity
        // does not serialize at all - a plain `public ShapeId` field silently persists as nothing and
        // comes back Null, i.e. an avatar with no body and no error to explain it. SerializableGuid
        // is the project's existing answer (see CompositeShapeScriptable, same shape: store the guid,
        // build the id on read), so the indirection is here rather than at every call site.

        [SerializeField] private SerializableGuid _backgroundShape;

        // `is null` rather than `== null`: SerializableGuid implicitly converts to System.Guid, so
        // `== null` can bind to the lifted Guid?-comparison instead of a reference check and answer
        // false for an actually-null field. Pattern matching cannot be diverted that way.
        //
        // Null only happens for a skin built in code (`default`/`new AvatarSkinState()`) - Unity
        // always instantiates a serialized [Serializable] class field - and resolving it to Null
        // rather than to Square is deliberate: a body that vanishes is a bug someone reports on the
        // first run, a body silently substituted with a square is one nobody ever notices.

        /// <summary> Silhouette of the avatar's body. </summary>
        public ShapeId BackgroundShapeId =>
            _backgroundShape is null ? ShapeId.Null : new ShapeId(_backgroundShape);

        /// <summary> Image the move/dash/damage particle effects draw with. Null by default - the
        /// game ships no texture of its own, so a skin only carries one if a level supplies it.
        /// </summary>
        public TextureResourceId backgroundTextureId;
        public float4 colorBackground;
        public float4 colorEyes;
        public float4 colorHands;
        public float4 colorMoveEffect;
        public float4 colorDashEffect;
        public float4 colorDamageEffect;
        public float4 colorShadow;

        public static AvatarSkinState Default = new()
        {
            _backgroundShape = new SerializableGuid(ShapeId.Square.value),
            backgroundTextureId = TextureResourceId.Null,
            colorBackground = new float4(0.5137255f, 0.7607844f, 0.9568628f, 1f),
            colorEyes = new float4(1f, 1f, 1f, 1f),
            colorHands = new float4(0.8039216f, 0.9254903f, 0.9529412f, 1f),
            colorMoveEffect = new float4(0f, 0.6f, 0.9568628f, 0.75f),
            colorDashEffect = new float4(0f, 0.3f, 0.9568628f, 0.75f),
            colorDamageEffect = new float4(1f, 0.3f, 0f, 0.8f),
            colorShadow = new float4(0f, 0f, 0f, 0.5f),
        };
    }
}
