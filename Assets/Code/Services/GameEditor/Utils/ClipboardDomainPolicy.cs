using BH.SDK.Models.Clipboard;
using BH.SDK.Models.Enums;
using BH.Services.GameEditor.Services;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> What a copy/paste acts on, one value per editor timeline. </summary>
    public enum ClipboardDomain : byte
    {
        None = 0,
        /// <summary> Level Timeline - whole objects out of the level's own scope. </summary>
        Objects,
        /// <summary> Prefab Timeline - whole objects out of the active template's scope. </summary>
        PrefabObjects,
        /// <summary> Local Timeline - keyframes of the bound object OR of the bound audio track. </summary>
        LocalKeys,
        /// <summary> Audio Timeline - whole LevelTracks. </summary>
        AudioTracks,
        /// <summary> Events Timeline - keyframes of the level-global event tracks. </summary>
        EventKeys,
    }

    // Copy/paste is routed by the ACTIVE TIMELINE, not by a priority chain the way DeleteSelectionService
    // routes Delete. The two shortcuts differ in what they mean: Delete acts on "whatever is selected",
    // which has one obvious most-specific answer, while a paste has to land somewhere, and the only
    // honest answer to where is the timeline the author is looking at. That also gives every timeline
    // its own buffer for free - copying clips can never be pasted over keyframes, because the two
    // never resolve to the same domain.
    //
    // Extracted from ClipboardService purely so it is testable at all: that service takes a
    // KeybindingsService, which resolves InputSystem.actions in its field initializers and therefore
    // cannot be constructed in EditMode (same reason MultiSelectModeServiceTests only covers transitions).
    public static class ClipboardDomainPolicy
    {
        /// <summary> Which domain the given bottom-panel tab copies and pastes. </summary>
        public static ClipboardDomain Resolve(BottomPanelTab tab) => tab switch
        {
            BottomPanelTab.Level => ClipboardDomain.Objects,
            BottomPanelTab.Local => ClipboardDomain.LocalKeys,
            BottomPanelTab.Audio => ClipboardDomain.AudioTracks,
            BottomPanelTab.Events => ClipboardDomain.EventKeys,
            BottomPanelTab.Prefab => ClipboardDomain.PrefabObjects,
            _ => ClipboardDomain.None,
        };

        // LocalKeys owns two flags because one timeline shows two kinds of track: LocalTimelineView
        // binds either a selected object or a selected audio track, never both (see its own Bind
        // comment), so a buffer filled from it can hold either shape and the domain has to cover both.

        /// <summary> Which <see cref="ClipboardContent"/> flags this domain occupies. </summary>
        public static ClipboardContent ContentOf(ClipboardDomain domain) => domain switch
        {
            ClipboardDomain.Objects => ClipboardContent.Objects,
            ClipboardDomain.PrefabObjects => ClipboardContent.PrefabObjects,
            ClipboardDomain.LocalKeys => ClipboardContent.ObjectKeys | ClipboardContent.AudioKeys,
            ClipboardDomain.AudioTracks => ClipboardContent.AudioTracks,
            ClipboardDomain.EventKeys => ClipboardContent.EventKeys,
            _ => ClipboardContent.None,
        };

        /// <summary> Whether the buffer currently holds something this domain could paste. </summary>
        public static bool HasContent(ClipboardData data, ClipboardDomain domain)
        {
            if (data == null) return false;
            return (data.Content & ContentOf(domain)) != ClipboardContent.None;
        }

        // Counted from the buffer's own contents every time rather than stored alongside it: a
        // stored count is a second source of truth that a partial clear or an import can leave
        // disagreeing with what is actually there, and this is only ever read to draw one label.

        /// <summary> How many items this domain's buffer holds - objects, tracks, or keyframes. </summary>
        public static int CountOf(ClipboardData data, ClipboardDomain domain)
        {
            if (data == null) return 0;
            return domain switch
            {
                ClipboardDomain.Objects => data.Objects.Count,
                ClipboardDomain.PrefabObjects => data.PrefabObjects.Count,
                ClipboardDomain.AudioTracks => data.AudioTracks.Count,
                ClipboardDomain.LocalKeys => CountLocalKeys(data),
                ClipboardDomain.EventKeys => CountEventKeys(data),
                _ => 0,
            };
        }

        /// <summary> The label the clipboard modal shows for one buffer. </summary>
        public static string Describe(ClipboardData data, ClipboardDomain domain)
        {
            var count = CountOf(data, domain);
            if (count == 0) return "empty";

            var noun = domain switch
            {
                ClipboardDomain.Objects or ClipboardDomain.PrefabObjects => "object",
                ClipboardDomain.AudioTracks => "track",
                _ => "keyframe",
            };
            return count == 1 ? $"1 {noun}" : $"{count} {noun}s";
        }

        private static int CountLocalKeys(ClipboardData data)
        {
            var count = 0;
            foreach (var pair in data.KeyObjects)
            {
                foreach (var track in LocalTracks.Of(pair.Value)) count += track.Count;
            }
            foreach (var pair in data.KeyTracks)
            {
                foreach (var track in LocalTracks.Of(pair.Value)) count += track.Count;
            }
            return count;
        }

        private static int CountEventKeys(ClipboardData data)
        {
            var count = 0;
            foreach (var track in EventTracks.Of(data.GameKeys, data.CameraKeys,
                         data.PostProcessingKeys, data.PlayerKeys))
                count += track.Count;
            return count;
        }
    }
}
