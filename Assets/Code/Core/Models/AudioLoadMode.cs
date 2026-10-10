namespace BH.Core.Models
{
    // The zero member is DecompressOnLoad on purpose: a ResourceContext built without a mode (a test, a
    // logo-only load) loads as before, and it is the only mode every surface READING samples works under.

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
