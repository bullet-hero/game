namespace BH.Services.GameEditor.Models
{
    // One row of the inspector's Resolved foldout: what the object IS on the current frame, as
    // opposed to what was authored onto it. Plain data, like everything else in this folder - the
    // catalog decides which of these exist per ObjectType, the view reads the value out of the
    // simulation and the formatter turns it into text.
    //
    // The value itself always travels as a float4x4 rather than as a union of types. Every payload
    // here fits in one (a float2 is c0.xy, a per-corner colour is all four columns), and one shape
    // is what lets the view keep ONE scratch array and the formatter take ONE parameter instead of
    // nine overloads that would each need their own dirty check. ResolvedValueKind says how to read
    // the columns back; the packing per kind is written on ResolvedValuePack.

    /// <summary> How a row's packed value is read back and spelled. </summary>
    public enum ResolvedValueKind : byte
    {
        Float2,
        Angle,
        UV,
        Color4,
        Color4X4,
        FontSize,
        Fraction,
        Layer,
        Bool,
    }

    /// <summary>
    /// Which of the frame's answers a row shows. Only <see cref="Local"/> carries a keyframe
    /// indicator - the other two are composed or inherited values with no track behind them.
    /// </summary>
    public enum ResolvedSpace : byte
    {
        /// <summary> The object's own resolved track value, before parenting. Has a KeyTrack. </summary>
        Local,

        /// <summary> The parent-composed answer. Nothing keyframes it directly. </summary>
        Global,

        /// <summary> Neither - an inherited flag or a summed layer. </summary>
        Meta,
    }

    // A Local row is addressed by its KeyTrack; a composed one has no track at all, and three of
    // them are a float2 apiece, so the kind cannot tell them apart either. This is what the reader
    // switches on - never the label key, which is text and would make a rename a behaviour change.

    /// <summary> Which composed answer a non-<see cref="ResolvedSpace.Local"/> row shows. </summary>
    public enum ResolvedComposed : byte
    {
        /// <summary> The row is a Local one and reads its own track instead. </summary>
        None,

        GlobalLayer,
        GlobalActive,
        GlobalPosition,
        GlobalRotation,
        GlobalScale,
        GlobalSize,
    }

    /// <summary>
    /// What a row's value is doing on this frame. Four states rather than "has a key / has none",
    /// because an empty track and a frame past the last key both read as "no key here" while
    /// meaning opposite things - one is unanimated, the other is holding an authored value.
    /// </summary>
    public enum ResolvedRowState : byte
    {
        /// <summary> The track is empty: the value IS the engine default. </summary>
        Default,

        /// <summary> The track has keys, but the frame lies outside them - the value is held. </summary>
        Hold,

        /// <summary> The frame lies between two keys: the value is being interpolated. </summary>
        Tween,

        /// <summary> A keyframe sits on this exact frame. </summary>
        Key,

        /// <summary> The bound objects are in different states. Never a state of one object. </summary>
        Mixed,
    }

    /// <summary> One row's identity: what it is called and how it is read. </summary>
    public readonly struct ResolvedField
    {
        /// <summary> Meaningful only when <see cref="Keyable"/>; otherwise default. </summary>
        public readonly KeyTrack Track;

        /// <summary> Whether this row has a keyframe track behind it (and therefore an indicator). </summary>
        public readonly bool Keyable;

        public readonly ResolvedSpace Space;

        /// <summary> Which composed answer to read; <see cref="ResolvedComposed.None"/> for a Local row. </summary>
        public readonly ResolvedComposed Composed;

        public readonly string LabelKey;
        public readonly ResolvedValueKind Kind;

        // A row carried its own default and spelled it beside the value while the field was on it.
        // The caption is gone - it doubled the width of a row that has to fit a docked panel, and
        // the state square already says "this field is unanimated" in one glyph. What the default IS
        // stays where the engine keeps it (defaults / TransformDefaults / TextRules), unduplicated.

        public ResolvedField(KeyTrack track, bool keyable, ResolvedSpace space, ResolvedComposed composed,
            string labelKey, ResolvedValueKind kind)
        {
            Track = track;
            Keyable = keyable;
            Space = space;
            Composed = composed;
            LabelKey = labelKey;
            Kind = kind;
        }
    }
}