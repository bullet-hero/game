using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Audio (LevelTrack) counterpart of IInspectorKeyTrackView, routed by KeyId.IsAudioKey. Binds a SET.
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
