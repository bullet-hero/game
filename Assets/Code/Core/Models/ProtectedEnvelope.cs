using BH.SDK.Serialization.Serializers;

namespace BH.Core.Models
{
    /// <summary> Why reading a possibly-protected document ended the way it did. </summary>
    public enum ProtectedLoadResult
    {
        /// <summary> Read. </summary>
        Ok = 0,

        /// <summary> Neither the document nor its encrypted twin is there. </summary>
        NotFound = 1,

        /// <summary> It is protected and no passphrase was given. The one refusal a host answers by
        /// ASKING rather than by reporting - nobody is told they got a password wrong before they
        /// have typed one. </summary>
        PassphraseRequired = 2,

        /// <summary> The passphrase does not open it. </summary>
        WrongPassphrase = 3,

        /// <summary> It opened and failed its integrity check, or would not deserialize. </summary>
        Damaged = 4,

        /// <summary> A real message this build cannot read. </summary>
        Unsupported = 5,
    }

    // THE PROTECTED FLAG TRAVELS WITH THE VALUE because the SAVE path needs it and nothing else can
    // answer it later: a level opened from level.json.gpg has to be written back to level.json.gpg,
    // and the only moment that is known for free is the moment it was read. Re-probing the folder at
    // save time would answer correctly right up until the author removes the protection, which is
    // precisely when it must not.

    /// <summary> A document read from disk, and what happened while reading it. </summary>
    public readonly struct ProtectedEnvelope<TValue>
    {
        public readonly TValue Value;
        public readonly SerializationType Format;
        public readonly bool WasProtected;
        public readonly ProtectedLoadResult Result;

        public ProtectedEnvelope(TValue value, SerializationType format, bool wasProtected,
            ProtectedLoadResult result)
        {
            Value = value;
            Format = format;
            WasProtected = wasProtected;
            Result = result;
        }

        public bool IsOk => Result == ProtectedLoadResult.Ok;

        /// <summary> Whether a passphrase would change the answer - the two states a prompt is for. </summary>
        public bool NeedsPassphrase =>
            Result == ProtectedLoadResult.PassphraseRequired || Result == ProtectedLoadResult.WrongPassphrase;

        public static ProtectedEnvelope<TValue> Failed(ProtectedLoadResult result,
            SerializationType format = SerializationType.Json, bool wasProtected = false) =>
            new(default, format, wasProtected, result);

        public override string ToString() => IsOk
            ? $"Ok ({Format}{(WasProtected ? ", protected" : string.Empty)})"
            : Result.ToString();
    }
}
