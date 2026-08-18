using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// One per-object keyframe track's editor (Position/Rotation/Scale/... - see InspectorKeyView's
    /// own routing dictionary). Binds a SET of targets, since a selection can hold several keys on
    /// this track, belonging to several different objects.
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
