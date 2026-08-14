using System;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Non-generic surface every per-track child view shares, so InspectorKeyView (root) can hold
    /// all 10 (one per KeyTrack) in a single Dictionary and Bind/Unbind whichever one currently
    /// matches the selected KeyId.Track without caring about each view's own generic closure.
    /// </summary>
    public interface IInspectorKeyTrackView : IDisposable
    {
        void Bind(RectObject obj, int frame);
        void Unbind();

        /// <summary> Ease of the currently bound keyframe (only meaningful while bound). </summary>
        EaseType CurrentEase { get; }
        /// <summary> Re-executes the bound keyframe's value-edit operation with the same value but a new Ease (see InspectorKeyView's Ease picker button). </summary>
        void SetEase(EaseType ease);
    }
}
