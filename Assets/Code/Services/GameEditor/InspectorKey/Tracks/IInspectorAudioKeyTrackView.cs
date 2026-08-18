using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Audio (LevelTrack) counterpart of IInspectorKeyTrackView - lets InspectorKeyView hold the
    /// Volume/StereoPan track views in their own Dictionary alongside the RectObject one, routed
    /// by KeyId.IsAudioKey instead of a separate tab/view. Binds a SET, since a selection can hold
    /// several keys on this track across several tracks.
    /// </summary>
    public interface IInspectorAudioKeyTrackView : IDisposable
    {
        // Unbind MUST be unconditional - see IInspectorEventKeyTrackView for the whole reason.
        void Bind(IReadOnlyList<AudioKeyTarget> targets);
        void Unbind();

        /// <summary> Ease shared by every bound keyframe, or null when they disagree. </summary>
        EaseType? CurrentEase { get; }
        void AddSetEase(GroupBuilder builder, EaseType ease);
    }
}
