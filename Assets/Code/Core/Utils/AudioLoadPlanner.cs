using BH.Core.Models;
using BH.Core.Models.Controls;

namespace BH.Core.Utils
{
    // Twin of TextureLoadPlanner: session x device -> one plan; apart from ResourceUtils (decide vs build).
    // An editor session decodes whole on every platform: the waveform needs GetData, seeking needs exactness.
    // Numbers behind CompressedInMemory: Docs/Issues/BUILTIN_LEVELS_HISTORY.md

    /// <summary> Which <see cref="AudioLoadMode"/> a session loads a level's audio under. </summary>
    public static class AudioLoadPlanner
    {
        /// <summary> An editor session scrubs and draws waveforms, so it always decodes. A game only
        /// plays forwards, and pays the compressed price where the device is small. </summary>
        public static AudioLoadMode Resolve(bool editorSession, PlatformKind platform)
        {
            if (editorSession) return AudioLoadMode.DecompressOnLoad;

            return platform == PlatformKind.Mobile
                ? AudioLoadMode.CompressedInMemory
                : AudioLoadMode.DecompressOnLoad;
        }
    }
}
