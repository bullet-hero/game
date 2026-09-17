using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Views.Values;
using NUnit.Framework;
using UniRx;
using UnityEngine.UIElements;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Tests
{
    // Constructed with a null VisualTreeAsset on purpose: every field falls back to a hand-built one
    // (the same trick Vector2Fields uses). UI Toolkit only dispatches a ChangeEvent for a control
    // attached to a live panel, so the edits go through the view's own Write* methods - the same
    // path the field callbacks take - and the fields are only ever READ here, for what the author
    // would see.

    public class FrameSpanViewTests
    {
        private static FrameSpanView Bound(FrameSpan value, FrameSpan parent, out FrameSpan? emitted)
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? captured = null;
            view.ValueChanged.Subscribe(span => captured = span);
            view.Bind(value, parent);

            emitted = captured;
            return view;
        }

        private static IntegerField Field(FrameSpanView view, string name) => view.Q<IntegerField>(name);
        private static Toggle Anchor(FrameSpanView view, string name) => view.Q<Toggle>(name);
        private static Label Info(FrameSpanView view, string name) => view.Q<Label>(name);

        // The fields are local to the parent and the labels beside them are absolute - the pair is
        // the whole point, so a local Start reads as the frame of the level it really is.
        // A LOCAL FRAME IS A FRAME: the parent's own first frame is local FrameRules.MinFrame, so a
        // parent sitting on the timeline's first frame makes local and global the same number.
        // Frames are given as OFFSETS from the timeline's first frame - F puts one on the
        // timeline - so these read as the numbers the view is meant to print.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Bind_ShowsGlobalFramesBesideTheLocalOnes()
        {
            var view = Bound(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200), out _);

            Assert.AreEqual(21, Field(view, "span-start").value);
            Assert.AreEqual("120", Info(view, "span-start-global").text);
            Assert.AreEqual("150", Info(view, "span-end-global").text);
            Assert.AreEqual("p=100", Info(view, "span-parent-info").text);
        }

        // Ticking an anchor executes an operation, and the inspector rebinds the same object off
        // AnyApplied before the author gets to untick - so the capture has to survive that rebind,
        // or double-clicking the toggle restores nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RebindingTheSameOwner_KeepsWhatAnAnchorCaptured()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200), ownerKey: 7);

            view.WriteAnchor(FrameAnchor.End, true);
            view.Bind(emitted.Value, FrameSpan.FromBounds(100, 200), ownerKey: 7);
            view.WriteAnchor(FrameAnchor.End, false);

            Assert.AreEqual(150, emitted.Value.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BindingAnotherOwner_DropsWhatWasCaptured()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200), ownerKey: 7);

            view.WriteAnchor(FrameAnchor.End, true);
            view.Bind(FrameSpan.FromBounds(120, 200, FrameAnchor.End), FrameSpan.FromBounds(100, 200),
                ownerKey: 8);
            view.WriteAnchor(FrameAnchor.End, false);

            Assert.AreEqual(200, emitted.Value.EndFrame, "another object's edge is not this one's");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Bind_ShowsNumbersLocalToTheParent()
        {
            var view = Bound(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200), out _);

            Assert.AreEqual(21, Field(view, "span-start").value);
            Assert.AreEqual(51, Field(view, "span-end").value);
            Assert.AreEqual(30, Field(view, "span-duration").value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EditingAnUnanchoredEdge_EmitsAnAbsoluteSpan()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200));

            view.WriteEnd(71);

            Assert.IsTrue(emitted.HasValue);
            Assert.AreEqual(170, emitted.Value.EndFrame, "the field is local, the model stays absolute");
            Assert.AreEqual(120, emitted.Value.StartFrame);
        }

        // Moving a start onto the parent's own start anchors it - on the move, not on the state, so
        // an explicit untick of an edge already sitting there is not undone (the test below).
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MovingTheStartOntoTheParents_ForcesItsAnchorOn()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200));

            view.WriteStart(FrameRules.MinFrame);

            Assert.IsTrue(emitted.HasValue);
            Assert.AreEqual(100, emitted.Value.StartFrame);
            Assert.IsTrue(emitted.Value.IsAnchoredStart);
            Assert.IsTrue(Anchor(view, "span-start-anchor").value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TickingTheEndAnchor_SnapsToTheParentsEnd()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200));

            view.WriteAnchor(FrameAnchor.End, true);

            Assert.IsTrue(emitted.HasValue);
            Assert.AreEqual(200, emitted.Value.EndFrame);
            Assert.IsTrue(emitted.Value.IsAnchoredEnd);
        }

        // An anchor is a choice, not a lock: typing into an anchored field applies straight away and
        // unpins that edge, so the author never has to untick before editing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EditingAnAnchoredEdge_AppliesAtOnceAndClearsThatAnchor()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.Bind(FrameSpan.FromBounds(120, 200, FrameAnchor.End), FrameSpan.FromBounds(100, 200));
            view.ValueChanged.Subscribe(span => emitted = span);

            view.WriteEnd(61);

            Assert.IsTrue(emitted.HasValue);
            Assert.AreEqual(160, emitted.Value.EndFrame);
            Assert.IsFalse(emitted.Value.IsAnchoredEnd);
            Assert.IsFalse(Anchor(view, "span-end-anchor").value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EditingAnAnchoredStart_ClearsOnlyItsOwnAnchor()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.Bind(FrameSpan.FromBounds(100, 200, FrameAnchor.Both), FrameSpan.FromBounds(100, 200));
            view.ValueChanged.Subscribe(span => emitted = span);

            view.WriteStart(31);

            Assert.AreEqual(130, emitted.Value.StartFrame);
            Assert.IsFalse(emitted.Value.IsAnchoredStart);
            Assert.IsTrue(emitted.Value.IsAnchoredEnd, "the other edge keeps whatever it had");
        }

        // With both edges pinned there is no free one to move, and the edit still has to land - the
        // end gives way, same rule as the two edge fields.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EditingDuration_WithBothAnchors_MovesTheEndAndUnpinsIt()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.Bind(FrameSpan.FromBounds(100, 200, FrameAnchor.Both), FrameSpan.FromBounds(100, 200));
            view.ValueChanged.Subscribe(span => emitted = span);

            view.WriteDuration(30);

            Assert.AreEqual(100, emitted.Value.StartFrame);
            Assert.AreEqual(30, emitted.Value.FrameDuration);
            Assert.IsFalse(emitted.Value.IsAnchoredEnd);
            Assert.IsTrue(emitted.Value.IsAnchoredStart);
        }

        // The whole point of the toggle: ticking it captures where the edge was, unticking puts it
        // back.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TickingAnAnchor_ThenUnticking_RestoresTheEdgeItHadBefore()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200));

            view.WriteAnchor(FrameAnchor.End, true);
            Assert.AreEqual(200, emitted.Value.EndFrame, "ticking snaps onto the parent's end");

            view.WriteAnchor(FrameAnchor.End, false);
            Assert.AreEqual(150, emitted.Value.EndFrame, "unticking restores the edge it had before");
            Assert.AreEqual(120, emitted.Value.StartFrame);
            Assert.IsFalse(emitted.Value.IsAnchoredEnd);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TickingTheStartAnchor_ThenUnticking_RestoresTheEdgeItHadBefore()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200));

            view.WriteAnchor(FrameAnchor.Start, true);
            Assert.AreEqual(100, emitted.Value.StartFrame);
            Assert.IsTrue(emitted.Value.IsAnchoredStart);

            view.WriteAnchor(FrameAnchor.Start, false);
            Assert.AreEqual(120, emitted.Value.StartFrame, "unticking restores the edge it had before");
            Assert.IsFalse(emitted.Value.IsAnchoredStart);
        }

        // Re-ticking an anchor that is already on must not capture the parent's own edge - that is
        // where an anchored edge always sits, so it would overwrite the only copy of what to restore.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ReTickingAnAnchorAlreadyOn_KeepsWhatThereIsToRestore()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200));

            view.WriteAnchor(FrameAnchor.End, true);
            view.WriteAnchor(FrameAnchor.End, true);
            view.WriteAnchor(FrameAnchor.End, false);

            Assert.AreEqual(150, emitted.Value.EndFrame);
        }

        // Without this the Start toggle cannot be unticked at all: the emit that clears the anchor
        // leaves the edge on the parent's start, and a state-based force re-ticks it right back.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void UntickingTheStartAnchor_OnAnEdgeAlreadyOnTheParents_ClearsIt()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(100, 150, FrameAnchor.Start), FrameSpan.FromBounds(100, 200));

            view.WriteAnchor(FrameAnchor.Start, false);

            Assert.IsTrue(emitted.HasValue);
            Assert.AreEqual(100, emitted.Value.StartFrame, "the edge stays where it is");
            Assert.IsFalse(emitted.Value.IsAnchoredStart);
            Assert.IsFalse(Anchor(view, "span-start-anchor").value);
        }

        // Editing an unrelated field must not resurrect an anchor the author just cleared.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EditingAnotherField_DoesNotReAnchorAClearedStart()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(100, 150, FrameAnchor.Start), FrameSpan.FromBounds(100, 200));

            view.WriteAnchor(FrameAnchor.Start, false);
            view.WriteDuration(80);

            Assert.AreEqual(80, emitted.Value.FrameDuration);
            Assert.IsFalse(emitted.Value.IsAnchoredStart);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EditingDuration_ExtendsTheFreeEdge()
        {
            var view = new FrameSpanView(null, 0f);
            FrameSpan? emitted = null;
            view.ValueChanged.Subscribe(span => emitted = span);
            view.Bind(FrameSpan.FromBounds(120, 150), FrameSpan.FromBounds(100, 200));

            view.WriteDuration(10);

            Assert.IsTrue(emitted.HasValue);
            Assert.AreEqual(120, emitted.Value.StartFrame);
            Assert.AreEqual(10, emitted.Value.FrameDuration);
        }

        // The parent shrank under a child pinned to its end. Ticking the anchor snapped the stored
        // edge onto the parent's at the time, and nothing re-snaps it afterwards - so the model still
        // says 600 while the object plays to 120. The row reads the parent for that edge instead.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Bind_WithAnAnchoredEdge_ShowsWhereTheParentPutsItNow()
        {
            var stale = FrameSpan.FromBounds(F(0), F(600), FrameAnchor.End);
            var view = Bound(stale, FrameSpan.FromBounds(F(0), F(120)), out _);

            Assert.AreEqual(F(120), Field(view, "span-end").value, "the anchored end still read its stale number");
            Assert.AreEqual(120, Field(view, "span-duration").value);
            Assert.AreEqual($"{F(120)}", Info(view, "span-end-global").text);
        }

        // The other half of the same rule: an UNANCHORED overhang is authored data behaving as
        // designed, so its number is shown exactly as typed rather than clipped to the parent.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Bind_WithAnUnanchoredOverhang_ShowsTheAuthoredNumber()
        {
            var view = Bound(FrameSpan.FromBounds(F(0), F(600)), FrameSpan.FromBounds(F(0), F(120)), out _);

            Assert.AreEqual(F(600), Field(view, "span-end").value);
            Assert.AreEqual(600, Field(view, "span-duration").value);
        }
    }
}