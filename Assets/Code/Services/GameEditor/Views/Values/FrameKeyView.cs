using System;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views.Values
{
    // The keyframe counterpart of FrameSpanView, and deliberately a much thinner one: a keyframe's
    // frame is edited under rules that differ per key kind (an event key clamps to the level, an
    // audio key to its track, an object key to its object's span), and those rules live in
    // InspectorKeyView where the selection is. So this view owns the LAYOUT and the readout, not the
    // write path - it hands out its IntegerField and the inspector drives it exactly as it drove
    // the field it used to Q out of EditorScreen.uxml.
    //
    // Why it exists at all: the global frame was previously buried in "brief-info"'s one-line
    // summary as a bare number, which is unreadable next to a local frame and impossible to line up
    // with the span block above it. Same template shape, same 50/50 split, same time formatting.

    /// <summary> One keyframe's Frame field plus its global-frame readout, in the shared layout. </summary>
    public class FrameKeyView : VisualElement
    {
        private readonly Label _global;

        /// <summary> The Frame field itself - LOCAL to whatever the key hangs off, matching the
        /// span block's own fields. Its owner keeps the write path. </summary>
        public IntegerField Frame { get; }

        /// <summary> Where a caller parks a control that belongs on this row - InspectorKeyView
        /// reparents the ease button in here, the way InspectorRectView uses the span's slot. </summary>
        public VisualElement ExtraSlot { get; }

        /// <summary> Where the framerate for the time readout comes from; see FrameSpanView's own. </summary>
        public Func<int> FramerateSource { get; set; }

        public FrameKeyView(VisualTreeAsset template)
        {
            template?.CloneTree(this);

            // Same fallback trick as FrameSpanView: constructible without a VisualTreeAsset, so the
            // view is testable outside a live panel and `Q` finds its parts either way.
            Frame = Resolve<IntegerField>("key-frame", () => new IntegerField("Frame"));
            _global = Resolve<Label>("key-frame-global", () => new Label());
            ExtraSlot = Resolve<VisualElement>("key-extra-slot", () => new VisualElement());

            Frame.isDelayed = true;
        }

        /// <summary> Writes the global frame beside the field, as "MM:SS.FF (frame)". </summary>
        public void SetGlobalFrame(int globalFrame)
        {
            _global.text = FrameTimeText.Format(globalFrame, FramerateSource?.Invoke() ?? 0);
        }

        /// <summary> A global frame is one key's absolute position - a disagreeing selection has no
        /// honest shared reading of it, so the readout blanks instead of showing a representative's. </summary>
        public void ClearGlobalFrame(string text)
        {
            _global.text = text;
        }

        private TElement Resolve<TElement>(string name, Func<TElement> fallback)
            where TElement : VisualElement
        {
            var existing = this.Q<TElement>(name);
            if (existing != null) return existing;

            var built = fallback();
            built.name = name;
            Add(built);
            return built;
        }
    }
}
