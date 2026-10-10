using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Event-domain (level-global) counterpart of IInspectorKeyTrackView: bare frames, one list per level.
    /// </summary>
    public interface IInspectorEventKeyTrackView : IDisposable
    {
        // Unbind MUST be unconditional: Collect clears the bound list before resolving, so a Bind whose keys
        // are all gone reaches Unbind with an empty list, and a guard on it left the foldout open
        // (INSPECTOR.md).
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
