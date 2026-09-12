using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    // A FrameSpan means nothing on its own in the UI: an object's numbers are shown relative to
    // whatever bounds it, and that is its parent object if it has one and the active scope's whole
    // timeline if it doesn't. Resolving which is a question about GameData (is Prefab Mode open, and
    // if so whose template), so it lives in a service rather than being re-derived in every view.
    //
    // The scope timeline comes from the ACTIVE scope, which inside Prefab Mode is the template's
    // own length - its root's span (Prefab.Root) - the same rule GeneratorsView's window clamp
    // follows.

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

        // THE ROOT'S SPAN IS THE SCOPE'S, so it is the one object this question is answered
        // differently for - not because it has no span, but because its span IS the answer the
        // scope gives (a template has exactly one timeline and Prefab.Root.Span is it). Going
        // through ScopeSpan rather than reading obj.Span keeps the pinned start out of the picture
        // and skips an anchor resolve against a parent the root does not have. Every other object shows its authored span with an anchored FAR edge
        // substituted from its parent's (the start stays authored, since a keyframe's Frame is local
        // to it - see LocalTimelineView's own note).
        //
        // It lives here rather than in the timeline that draws it for the reason the type's header
        // gives: this is where "what is this span inside of" is answered, once, for every surface
        // that asks.

        /// <summary> The span an object is DRAWN at - the scope's own timeline for a template root,
        /// its authored span with anchors resolved for anything else. </summary>
        public FrameSpan GetShownSpan(RectObject obj)
        {
            if (obj == null || IsTemplateRoot(obj)) return ScopeSpan;

            var authored = obj.Span;
            var shown = FrameSpanFitMath.ResolveAnchors(authored, GetParentSpan(obj));
            var end = shown.EndFrame > authored.StartFrame + FrameRules.MinFrameDuration
                ? shown.EndFrame
                : authored.StartFrame + FrameRules.MinFrameDuration;

            return FrameSpan.FromBounds(authored.StartFrame, end, authored.Anchors);
        }

        /// <summary> Whether this is a template's own root - the object addressed by
        /// <see cref="ObjectId.PrefabRoot"/>, whose span is the template's whole timeline. </summary>
        public static bool IsTemplateRoot(RectObject obj) => obj != null && obj.ObjectId == ObjectId.PrefabRoot;

        /// <summary> An audio track has no parent object, so it is always measured against the
        /// level's own timeline. </summary>
        public FrameSpan GetTrackParentSpan() =>
            FrameSpanFitMath.GetScopeSpan(_gameData.Level?.Settings?.FrameDuration ?? 0);

        // A template's timeline is its root's span (Prefab.Root) rather than a field on the scope,
        // so this asks the concrete type: "an object scope that also carries a length" stopped being
        // something a type can declare when the two were merged.
        private int ActiveFrameDuration() =>
            _gameData.ActiveObjectScope is Prefab template
                ? template.Root?.Span.FrameDuration ?? 0
                : _gameData.Level?.Settings?.FrameDuration ?? 0;
    }
}
