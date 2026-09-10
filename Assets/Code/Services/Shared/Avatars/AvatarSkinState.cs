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
        // is the project's existing answer (see ShapePresetEntry, same shape: store the guid,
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

        // THESE ARE THE VALUES OUT OF AvatarSettings.asset, NOT THE ONES THIS INITIALIZER USED TO
        // HOLD, and the distinction is the same one AvatarRules' header records: the asset overrides
        // this whole struct, so what a player sees is the asset and an initializer that disagrees is
        // a second answer nobody compares. Three of them HAD drifted - the damage effect read
        // (1, 0.3, 0) here against (1, 0, 0) in the asset, and both trails read alpha 0.75 against
        // the asset's 0.6. The asset won, exactly as it did for the movement constants.
        //
        // THE DAMAGE COLOUR IS DERIVED RATHER THAN PICKED, and each of its three components is
        // sourced from something already in this struct or in sRGB itself:
        //
        //   hue        29.2 deg - the hue of the sRGB RED PRIMARY. So the burst is red in the sense
        //              a player means, without being the raw primary, which is what it was.
        //   lightness  0.662 in OKLab - EXACTLY colorMoveEffect's. The three things the avatar
        //              emits (move trail, dash trail, hit burst) then read as one material lit
        //              differently rather than three unrelated paints; that relation already held
        //              for the orange this replaced and is preserved rather than invented.
        //   chroma     0.225 - the most sRGB has at that lightness and hue. Nothing is left on the
        //              table and nothing is out of gamut.
        //
        // THE DASH TRAIL WAS LIFTED THE SAME WAY, and the axis is the same one: its hue (263 deg) is
        // what makes it a DIFFERENT blue from the body's 243 and the move trail's 246, so the hue is
        // exactly what may not move. It was too dark to read against a dark level, so only the
        // lightness went - 0.508 to 0.580 in OKLab, chroma taken to the gamut maximum there.
        //
        // WHAT BOUNDS THAT LIFT IS THE MOVE TRAIL, NOT THE BODY. The two trails are emitted a
        // fraction of a second apart and are the pair a player can actually confuse; in OKLab the
        // dash sat 0.186 from the move trail and 0.328 from the body, and lifting it closes the
        // first far faster than the second. At 0.580 the gap is 0.117 - still several times a
        // just-noticeable difference - while 0.650 would have taken it to 0.056 and made the two
        // trails one colour with a wobble.

        // Against pure red it is the same hue, lifted by 0.034 of lightness and softened by 0.033 of
        // chroma. It sits 126 degrees of hue from every colour on the avatar's own body, which are
        // all blues between 213 and 263 - so the one thing it must never be confused with is the one
        // thing it is furthest from. Style.uss' --color-error was considered and rejected: that one
        // is deliberately MUTED (chroma 0.151) so a severity caption does not shout in a list of
        // findings, which is the opposite brief to a hit the player has to notice at once.

        public static AvatarSkinState Default = new()
        {
            _backgroundShape = new SerializableGuid(ShapeId.Square.Fill.value),
            backgroundTextureId = TextureResourceId.Null,
            colorBackground = new float4(0.5137255f, 0.7607844f, 0.9568628f, 1f),
            colorEyes = new float4(1f, 1f, 1f, 1f),
            colorHands = new float4(0.8039216f, 0.9254903f, 0.9529412f, 1f),
            colorMoveEffect = new float4(0f, 0.6f, 0.9568628f, 0.6f),
            colorDashEffect = new float4(0.162f, 0.422f, 1f, 0.6f),
            colorDamageEffect = new float4(1f, 0.269f, 0.209f, 0.8f),
            colorShadow = new float4(0f, 0f, 0f, 0.5f),
        };
    }
}
