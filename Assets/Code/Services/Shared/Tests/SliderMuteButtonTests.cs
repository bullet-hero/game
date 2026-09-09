using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // A mute stores no flag of its own - "is it muted" is read back off the slider, and the level to
    // come back to is remembered only for the session. These tests are here for the two ways that
    // arrangement can quietly go wrong: an unmute with nothing to restore (muted at load, or muted a
    // second time from zero) landing on silence, and the glyph disagreeing with a slider somebody
    // else wrote - the settings screen pushes its sliders from the file, so the class it wears has to
    // follow the slider rather than the click.
    //
    // NOTHING IS DISPATCHED HERE, and that is a property of the harness rather than a shortcut: UI
    // Toolkit sends no event to an element that is not on a panel, and an EditMode test has none -
    // so a ClickEvent goes nowhere and `slider.value = x` raises no ChangeEvent either. The decision
    // is reached through `Toggle`/`Refresh`, which is exactly what the two callbacks call and the
    // reason they are public. No layout is asserted for the same reason - no rect is ever computed;
    // where the button is INSERTED is asserted instead, since that is the whole reason this type
    // exists rather than a Button authored beside the slider in the .uxml.
    [TestFixture]
    public class SliderMuteButtonTests
    {
        private static Slider NewSlider(float value)
        {
            var slider = new Slider("Master Audio", 0f, 1f) { name = "audio-volume" };
            slider.SetValueWithoutNotify(value);
            return slider;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_InsertsTheButtonDirectlyAfterTheLabel()
        {
            var slider = NewSlider(1f);

            var mute = new SliderMuteButton(slider, "btn-icon1", "settings-mute");

            var labelIndex = slider.hierarchy.IndexOf(slider.labelElement);
            Assert.AreEqual(labelIndex + 1, slider.hierarchy.IndexOf(mute.Button),
                "The button belongs in the gap between the caption column and the track.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Dispose_TakesTheButtonBackOutOfTheSlider()
        {
            var slider = NewSlider(1f);
            var mute = new SliderMuteButton(slider, "btn-icon1");
            using (mute.Register())
            {
            }

            mute.Dispose();

            Assert.IsNull(mute.Button.parent, "A disposed wrapper leaves its button behind.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Toggle_MutesToTheLowValue_AndTogglingAgainRestoresWhatWasThere()
        {
            var slider = NewSlider(1f);
            var mute = new SliderMuteButton(slider, "btn-icon1");
            using var registration = mute.Register();

            slider.value = 0.42f;
            mute.Toggle();
            Assert.AreEqual(0f, slider.value, 0.0001f, "A mute writes the slider's low value.");
            Assert.IsTrue(mute.Button.ClassListContains(SliderMuteButton.MutedClass));

            mute.Toggle();
            Assert.AreEqual(0.42f, slider.value, 0.0001f, "An unmute restores the level that was there.");
            Assert.IsFalse(mute.Button.ClassListContains(SliderMuteButton.MutedClass));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Unmute_WithNothingToRestore_LandsOnTheHighValue()
        {
            var slider = NewSlider(0f);
            var mute = new SliderMuteButton(slider, "btn-icon1");
            using var registration = mute.Register();

            Assert.IsTrue(mute.Button.ClassListContains(SliderMuteButton.MutedClass),
                "A slider already at zero reads as muted the moment the button is registered.");

            mute.Toggle();

            Assert.AreEqual(1f, slider.value, 0.0001f,
                "There was no level to come back to, so the slider goes to its own maximum.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Glyph_FollowsTheSlider_WhenSomethingElseWritesIt()
        {
            var slider = NewSlider(1f);
            var mute = new SliderMuteButton(slider, "btn-icon1");
            using var registration = mute.Register();

            // What SettingsValues.Push does when the file says silence; on a live panel the
            // slider's own ChangeEvent is what calls Refresh, which is the one line not run here.
            slider.value = 0f;
            mute.Refresh();
            Assert.IsTrue(mute.Button.ClassListContains(SliderMuteButton.MutedClass));

            slider.value = 0.5f;
            mute.Refresh();
            Assert.IsFalse(mute.Button.ClassListContains(SliderMuteButton.MutedClass));
        }
    }
}