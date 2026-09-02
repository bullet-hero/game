using System;
using System.Threading;
using System.Threading.Tasks;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Tests
{
    // THE TREE IS HAND-BUILT AND THERE IS NO PANEL, which is what makes this reachable in EditMode at
    // all: UI Toolkit dispatches a ClickEvent only for a control attached to a live panel, so the
    // three buttons can never be pressed from here. What CAN be driven is everything the kind
    // decides - which answers are offered and what they are called - plus the token, which is the one
    // path into `Answer` that does not go through a pointer.
    //
    // Cancelling the token is therefore also how a started question is closed: leaving one open would
    // park its awaiter for the rest of the run.

    public class UnsavedChangesViewTests
    {
        private const string TitleKey = "editor_unsaved-changes_title";
        private const string TitlePlayKey = "editor_unsaved-changes_title-play";
        private const string SaveKey = "editor_unsaved-changes_save";
        private const string SavePlayKey = "editor_unsaved-changes_save-play";

        private static UnsavedChangesView Built(out VisualElement root, out FakeLocalizedText text)
        {
            root = new VisualElement();
            var window = new VisualElement();
            root.Add(window);

            window.Add(new Label { name = "unsaved-changes-title" });
            window.Add(new Button { name = "unsaved-changes-save" });
            window.Add(new Button { name = "unsaved-changes-discard" });
            window.Add(new Button { name = "unsaved-changes-cancel" });

            text = new FakeLocalizedText();
            text.Set(TitleKey, "replace title");
            text.Set(TitlePlayKey, "play title");
            text.Set(SaveKey, "Save");
            text.Set(SavePlayKey, "Save and play");

            var view = new UnsavedChangesView(new LocalizedBinder(text), root);
            view.Initialize();
            return view;
        }

        private static Button Button(VisualElement root, string name) => root.Q<Button>(name);

        private static bool IsShown(VisualElement element)
            => element.style.display.value == DisplayStyle.Flex;

        // Ask, look, then cancel - the question has to be closed or its awaiter never completes.
        // AWAITED, never blocked on: an EditMode test that blocks the main thread deadlocks the
        // Editor, which `Tests/AsyncDisciplineTests` reads these very sources to prevent.
        private static async Task<UnsavedChangesAnswer> AskAndCancel(UnsavedChangesView view,
            UnsavedChangesKind kind, Action whileOpen = null)
        {
            using var cancellation = new CancellationTokenSource();
            var task = view.AskAsync(kind, cancellation.Token);

            whileOpen?.Invoke();

            cancellation.Cancel();
            return await task;
        }

        // The whole of what the Play kind changes. Discard is HIDDEN rather than disabled: it is not
        // an answer the author is meant to reach for and cannot, it is an answer that does not exist
        // for this question.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task AskingAboutPlay_OffersNoDiscard()
        {
            var view = Built(out var root, out _);
            var shown = true;

            await AskAndCancel(view, UnsavedChangesKind.Play,
                () => shown = IsShown(Button(root, "unsaved-changes-discard")));

            Assert.IsFalse(shown, "Play must not offer Discard - the return from Game re-reads the " +
                                  "level from disk, so discarding there loses the work later rather than now.");
            view.Dispose();
        }

        // The other half of the same rule, and the reason it is asserted after a Play ask: the two
        // kinds share one element, so a hidden Discard has to come back.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task AskingAboutReplace_AfterPlay_OffersDiscardAgain()
        {
            var view = Built(out var root, out _);
            await AskAndCancel(view, UnsavedChangesKind.Play);

            var shown = false;
            await AskAndCancel(view, UnsavedChangesKind.Replace,
                () => shown = IsShown(Button(root, "unsaved-changes-discard")));

            Assert.IsTrue(shown);
            view.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task TheTitleAndTheSaveButton_FollowTheKind()
        {
            var view = Built(out var root, out _);
            var title = root.Q<Label>("unsaved-changes-title");
            var save = Button(root, "unsaved-changes-save");

            string playTitle = null, playSave = null, replaceTitle = null, replaceSave = null;

            await AskAndCancel(view, UnsavedChangesKind.Play, () =>
            {
                playTitle = title.text;
                playSave = save.text;
            });
            await AskAndCancel(view, UnsavedChangesKind.Replace, () =>
            {
                replaceTitle = title.text;
                replaceSave = save.text;
            });

            Assert.AreEqual("play title", playTitle);
            Assert.AreEqual("Save and play", playSave);
            Assert.AreEqual("replace title", replaceTitle);
            Assert.AreEqual("Save", replaceSave);
            view.Dispose();
        }

        // REBOUND, not written once: the two labels that change with the kind must still follow a
        // language change, exactly like the two that do not. A plain `.text =` would freeze them in
        // whichever language happened to be live at the first ask.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task ALanguageChange_ReachesTheKindSpecificLabels()
        {
            var view = Built(out var root, out var text);
            var title = root.Q<Label>("unsaved-changes-title");

            await AskAndCancel(view, UnsavedChangesKind.Play, () =>
            {
                text.Set(TitlePlayKey, "translated");
                text.ChangeLanguage();
            });

            Assert.AreEqual("translated", title.text);
            view.Dispose();
        }

        // Every path out of a question that is not one of the three buttons answers Cancel - the only
        // answer a press nobody made may safely mean.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task CancellingTheToken_AnswersCancel()
        {
            var view = Built(out _, out _);

            Assert.AreEqual(UnsavedChangesAnswer.Cancel, await AskAndCancel(view, UnsavedChangesKind.Replace));
            Assert.AreEqual(UnsavedChangesAnswer.Cancel, await AskAndCancel(view, UnsavedChangesKind.Play));
            view.Dispose();
        }

        // A second ask must not park the first one's awaiter forever, and a level browser can produce
        // two clicks. The first is answered Cancel before the second is shown.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task ASecondAsk_AnswersTheFirstAsCancel()
        {
            var view = Built(out _, out _);

            using var first = new CancellationTokenSource();
            var firstTask = view.AskAsync(UnsavedChangesKind.Replace, first.Token);

            var second = await AskAndCancel(view, UnsavedChangesKind.Play);

            Assert.AreEqual(UnsavedChangesAnswer.Cancel, await firstTask);
            Assert.AreEqual(UnsavedChangesAnswer.Cancel, second);
            view.Dispose();
        }

        // Disposing while a question is up answers it rather than dropping it, for the same reason.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task DisposingWhileAsking_AnswersCancel()
        {
            var view = Built(out _, out _);

            using var cancellation = new CancellationTokenSource();
            var task = view.AskAsync(UnsavedChangesKind.Replace, cancellation.Token);

            view.Dispose();

            Assert.AreEqual(UnsavedChangesAnswer.Cancel, await task);
        }
    }
}
