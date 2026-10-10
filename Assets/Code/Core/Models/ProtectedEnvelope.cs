using BH.SDK.Serialization.Serializers;
using BH.SDK.Versions;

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

        /// <summary> It read, and claims a generation newer than this build knows - the player has to update. </summary>
        Newer = 6,
    }

    // The protected flag travels with the value: a level opened from level.json.gpg is written back to it,
    // and re-probing at save time would answer wrongly exactly when the author removes the protection.

    /// <summary> A document read from disk, and what happened while reading it. </summary>
    public readonly struct ProtectedEnvelope<TValue>
    {
        public readonly TValue Value;
        public readonly SerializationType Format;
        public readonly bool WasProtected;
        public readonly ProtectedLoadResult Result;

        /// <summary> What refused the read when <see cref="Result"/> is <see cref="ProtectedLoadResult.Newer"/>,
        /// so a caller that has to throw it on can; null otherwise. </summary>
        public readonly NewerGenerationException Refusal;

        public ProtectedEnvelope(TValue value, SerializationType format, bool wasProtected,
            ProtectedLoadResult result, NewerGenerationException refusal = null)
        {
            Value = value;
            Format = format;
            WasProtected = wasProtected;
            Result = result;
            Refusal = refusal;
        }

        public bool IsOk => Result == ProtectedLoadResult.Ok;

        /// <summary> Whether a passphrase would change the answer - the two states a prompt is for. </summary>
        public bool NeedsPassphrase =>
            Result == ProtectedLoadResult.PassphraseRequired || Result == ProtectedLoadResult.WrongPassphrase;

        public static ProtectedEnvelope<TValue> Failed(ProtectedLoadResult result,
            SerializationType format = SerializationType.Json, bool wasProtected = false) =>
            new(default, format, wasProtected, result);

        /// <summary> A document newer than this build. </summary>
        public static ProtectedEnvelope<TValue> Newer(NewerGenerationException refusal,
            SerializationType format, bool wasProtected = false) =>
            new(default, format, wasProtected, ProtectedLoadResult.Newer, refusal);

        public override string ToString() => IsOk
            ? $"Ok ({Format}{(WasProtected ? ", protected" : string.Empty)})"
            : Result.ToString();
    }
}
