using BH.SDK.Models;
using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Utils
{
    // Mirrors KeyOperationTypes' own per-track lookup shape, but maps a KeyTrack to the
    // Names.X JsonProperty path its corresponding OpKeyXxx/OpKeyXxxValue leaf declares as its
    // ModificationPath (see Assets/Code/GameEditor/Operations/Keyframes(Values)/*.cs) - used by
    // LocalTimelineView to check whether a given track currently carries an active per-instance
    // override (see ModificationRecorder.TryFind), without needing to rent a pooled operation
    // instance just to read a constant off it.
    public static class KeyTrackModificationPaths
    {
        public static string Get(KeyTrack track) => track switch
        {
            KeyTrack.Position => Names.Position,
            KeyTrack.Rotation => Names.Rotation,
            KeyTrack.Scale => Names.Scale,
            KeyTrack.Size => Names.Size,
            KeyTrack.AnchorMin => Names.AnchorMin,
            KeyTrack.AnchorMax => Names.AnchorMax,
            KeyTrack.Pivot => Names.Pivot,
            KeyTrack.FontSize => Names.FontSize,
            KeyTrack.Fillment => Names.Fillment,
            KeyTrack.Appearing => Names.Appearing,
            KeyTrack.Color => Names.Color,
            KeyTrack.UV => Names.UV,
            _ => null, // Volume/StereoPan (audio) - not RectObject-scoped, no Modification path
        };
    }
}
