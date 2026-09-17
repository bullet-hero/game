using BH.Core.Models;
using BH.Core.Models.Controls;

namespace BH.Core.Utils
{
    // The shape TextureLoadPlanner already has: what the session is, times what the device is,
    // resolves to one plan. It lives apart from ResourceUtils because deciding and executing are
    // different questions - ResourceUtils only knows how to build the request.
    //
    // CompressedInMemory is measured worth having and is not being given up: 4 ms against 385 ms to
    // build one 4.2 MB MP3 on a device (Docs/Issues/BUILTIN_LEVELS_HISTORY.md), and ~9 MB resident
    // against ~90 MB for a four-minute track. What it costs is everything that READS the samples -
    // AudioClip.GetData answers nothing, so the editor's waveform cannot be built, and a seek lands
    // on the nearest packet instead of where it was asked for. Those two ARE the editor's job, so an
    // editor session takes the other trade on every platform and the game keeps the memory where
    // memory is scarce.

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
