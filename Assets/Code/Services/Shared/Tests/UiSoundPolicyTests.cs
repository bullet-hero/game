using System;
using BH.Services.Shared.Audio;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // THE EDITOR'S SILENCE IS A FEATURE AND THEREFORE HAS TO BE PINNED. It is not enforced in the
    // router (which is untestable, needing a live panel) but inside AppAudioService.PlayUi, past
    // which nothing can make an interface sound - so this is the one place the rule can be stated,
    // and it covers the shared modals and the busy slot as well as the router.
    //
    // The two halves fail in opposite directions and both matter: an editor that stops saying
    // "saved" or "refused" loses the only feedback an author has without looking, while an editor
    // that starts clicking under every press is what the whole design refuses.

    /// <summary> Which roles each screen is allowed to make. </summary>
    public class UiSoundPolicyTests
    {
        [TestCase(UiSound.Error)]
        [TestCase(UiSound.Confirm)]
        [TestCase(UiSound.Tick)]
        [TestCase(UiSound.Drop)]
        [TestCase(UiSound.Switch)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheEditor_SaysItsOutcomes(UiSound sound)
        {
            Assert.IsTrue(UiSoundPolicy.IsAllowed(UiSoundScale.Editor, sound));
        }

        [TestCase(UiSound.Click)]
        [TestCase(UiSound.Hover)]
        [TestCase(UiSound.Back)]
        [TestCase(UiSound.Select)]
        [TestCase(UiSound.Open)]
        [TestCase(UiSound.Close)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheEditor_SaysNothingAboutTheActionItself(UiSound sound)
        {
            Assert.IsFalse(UiSoundPolicy.IsAllowed(UiSoundScale.Editor, sound));
        }

        // THE TRANSPORT IS THE CASE THAT MADE THIS A SECOND AXIS. Its play/pause button wears
        // .btn-check1 like every other two-state control, so the router resolved Switch from it -
        // the one action role the editor allows, because its own mode changes say the same thing.
        // The press therefore clicked under a control documented as silent, and no list of ROLES
        // could have told the two apart.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheEditor_SaysNothingWhenAControlIsPressed()
        {
            foreach (UiSound sound in Enum.GetValues(typeof(UiSound)))
                Assert.IsFalse(
                    UiSoundPolicy.IsAllowed(UiSoundScale.Editor, sound, UiSoundOrigin.Control),
                    $"{sound}");
        }

        // Outcome is the zero member, so every direct caller that says nothing about where its
        // sound came from keeps the answer it had before the axis existed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OutcomeIsTheZeroMember()
        {
            Assert.AreEqual(UiSoundOrigin.Outcome, default(UiSoundOrigin));
        }

        [TestCase(UiSoundOrigin.Outcome)]
        [TestCase(UiSoundOrigin.Control)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheShell_AllowsEveryRole_WhateverRaisedIt(UiSoundOrigin origin)
        {
            foreach (UiSound sound in Enum.GetValues(typeof(UiSound)))
                Assert.IsTrue(UiSoundPolicy.IsAllowed(UiSoundScale.Shell, sound, origin), $"{sound}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheShell_AllowsEveryRole()
        {
            foreach (UiSound sound in Enum.GetValues(typeof(UiSound)))
                Assert.IsTrue(UiSoundPolicy.IsAllowed(UiSoundScale.Shell, sound), $"{sound}");
        }

        // Shell is the zero member on purpose - it is what is live between two screens, and what an
        // unset value would resolve to. Both have to be the permissive answer, or a sound made in
        // the gap between screens would go missing depending on timing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShellIsTheZeroMember()
        {
            Assert.AreEqual(UiSoundScale.Shell, default(UiSoundScale));
        }
    }
}
