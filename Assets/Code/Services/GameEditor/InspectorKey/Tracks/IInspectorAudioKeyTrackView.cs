using System;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Enums;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Audio (LevelTrack) counterpart of IInspectorKeyTrackView - lets InspectorKeyView hold the
    /// Volume/StereoPan track views in their own Dictionary alongside the RectObject one, routed
    /// by KeyId.IsAudioKey instead of a separate tab/view.
    /// </summary>
    public interface IInspectorAudioKeyTrackView : IDisposable
    {
        void Bind(LevelTrack track, int frame);
        void Unbind();

        EaseType CurrentEase { get; }
        void SetEase(EaseType ease);
    }
}
