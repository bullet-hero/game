using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// One per-object keyframe track's editor. Binds a SET of targets, possibly of several objects.
    /// </summary>
    public interface IInspectorKeyTrackView : IDisposable
    {
        // Unbind MUST be unconditional - see IInspectorEventKeyTrackView for the whole reason.
        void Bind(IReadOnlyList<ObjectKeyTarget> targets);
        void Unbind();

        /// <summary> Ease shared by every bound keyframe, or null when they disagree. </summary>
        EaseType? CurrentEase { get; }

        // Adds to a caller-owned batch rather than executing, because the Ease picker applies
        // across tracks: a selection spanning Position and Rotation has to become ONE undo step,
        // and only InspectorKeyView knows how many tracks are involved.
        void AddSetEase(GroupBuilder builder, EaseType ease);
    }
}
