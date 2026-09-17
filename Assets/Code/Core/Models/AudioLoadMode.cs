namespace BH.Core.Models
{
    // THE ZERO MEMBER IS DecompressOnLoad ON PURPOSE. A ResourceContext built without an audio mode
    // - a test, a logo-only load, any call site that predates this field - has to load audio the way
    // the project did before the mode existed, and that is also the only mode every surface reading
    // samples can work under. A default that meant the cheap thing would break the waveform silently.

    /// <summary> How an AudioClip a level brings with it is held in memory. </summary>
    public enum AudioLoadMode : byte
    {
        /// <summary> Decoded to PCM once, as it loads. Exact seeking and AudioClip.GetData both
        /// work, at the cost of a main-thread decode spike and the whole PCM resident. </summary>
        DecompressOnLoad = 0,

        /// <summary> The compressed bytes are kept and the audio thread decodes as it plays. An
        /// order of magnitude less memory and no spike - and no GetData at all, plus a seek that
        /// lands on the nearest packet rather than where it was asked for. </summary>
        CompressedInMemory = 1,
    }
}
