using System;
using BH.Services.Shared.Audio;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The editor's silence is enforced in AppAudioService.PlayUi and is the only place it can be stated.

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

        // The transport wears .btn-check1 and resolved Switch, the one role the editor allows: a second axis.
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
