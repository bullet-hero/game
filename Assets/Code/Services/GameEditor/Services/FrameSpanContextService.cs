using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    // A FrameSpan means nothing on its own in the UI: an object's numbers are shown relative to
    // whatever bounds it, and that is its parent object if it has one and the active scope's whole
    // timeline if it doesn't. Resolving which is a question about GameData (is Prefab Mode open, and
    // if so whose template), so it lives in a service rather than being re-derived in every view.
    //
    // The scope timeline comes from the ACTIVE scope, which is the template's own FrameDuration
    // inside Prefab Mode - the same rule GeneratorsView's window clamp follows.

    /// <summary> Resolves the parent span an object's or audio track's own span is displayed and
    /// fitted against. </summary>
    public class FrameSpanContextService
    {
        private readonly GameData _gameData;

        public FrameSpanContextService(GameData gameData)
        {
            _gameData = gameData;
        }

        /// <summary> Timeline of whatever scope is currently being edited. </summary>
        public FrameSpan ScopeSpan => FrameSpanFitMath.GetScopeSpan(ActiveFrameDuration());

        /// <summary> What this object's span is measured against - its parent's, or the scope's. </summary>
        public FrameSpan GetParentSpan(RectObject obj)
        {
            if (obj == null) return ScopeSpan;
            return FrameSpanFitMath.GetParentSpan(_gameData.ActiveObjectScope, obj.ParentObjectId,
                ActiveFrameDuration());
        }

        /// <summary> An audio track has no parent object, so it is always measured against the
        /// level's own timeline. </summary>
        public FrameSpan GetTrackParentSpan() =>
            FrameSpanFitMath.GetScopeSpan(_gameData.Level?.Settings?.FrameDuration ?? 0);

        private int ActiveFrameDuration() =>
            _gameData.ActiveObjectScope is IFrameDuration ownTimeline
                ? ownTimeline.FrameDuration
                : _gameData.Level?.Settings?.FrameDuration ?? 0;
    }
}
