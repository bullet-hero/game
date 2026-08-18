using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Event-domain (level-global, no owning ObjectId/AudioId) counterpart of
    /// IInspectorKeyTrackView/IInspectorAudioKeyTrackView - lets InspectorKeyView hold all 25 event
    /// tracks (CameraEvents/GameEvents/PostProcessingEvents/PlayerEvents, see
    /// LevelKeyOperationTypes/LevelKeyValueOperationTypes for the full list) in a single Dictionary.
    /// Bare frames (no owner) since these tracks are one List&lt;TKeyframe&gt; per level.
    /// </summary>
    public interface IInspectorEventKeyTrackView : IDisposable
    {
        // Unbind MUST be unconditional - hiding the foldout is not allowed to depend on the bound
        // list still being non-empty. KeyTrackMultiEdit.Collect clears that list before it resolves
        // anything, so a Bind whose keyframes are all gone (a delete, an Undo) reaches its own
        // Unbind with the list ALREADY empty; a leaf that guarded on it there left its foldout open
        // for the rest of the session, showing on every later selection until something rebound and
        // unbound it for real. Every implementation's Unbind is idempotent and cheap by design.
        void Bind(IReadOnlyList<int> frames);
        void Unbind();

        /// <summary> False for the 5 tracks whose keyframe type has no Ease (Marker, Checkpoint,
        /// PlayerVisible, PlayerControl, PlayerCollision - none of them implement IKeyframe, only
        /// IFrame) - InspectorKeyView hides/disables the Ease button whenever this is false. </summary>
        bool HasEase { get; }
        /// <summary> Ease shared by every bound keyframe, or null when they disagree (and always
        /// null while HasEase is false). </summary>
        EaseType? CurrentEase { get; }
        /// <summary> Safe to call even when HasEase is false (no-op); callers should still prefer
        /// to guard on HasEase first. </summary>
        void AddSetEase(GroupBuilder builder, EaseType ease);
    }
}
