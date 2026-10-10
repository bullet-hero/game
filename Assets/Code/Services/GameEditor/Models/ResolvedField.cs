namespace BH.Services.GameEditor.Models
{
    // One row of the inspector's Resolved foldout: what the object IS on this frame, not what was authored.
    // The value always travels as a float4x4 (ResolvedValuePack has the packing per ResolvedValueKind),
    // so the view keeps one scratch array and the formatter takes one parameter.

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
    /// What a row's value is doing on this frame. Four states, since an empty track and a frame past the
    /// last key both read "no key here" while meaning opposite things (unanimated vs holding a value).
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

        // The row shows no default caption: it doubled the row width, and the state square already says
        // "unanimated". The default itself stays where the engine keeps it (defaults / TransformDefaults).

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