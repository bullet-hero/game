using BH.Services.Shared.Controls;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Tests
{
    /// <summary> MouseBackgroundInput undoes exactly one change: a mouse disabled while the app has no focus.
    /// The listener itself runs in desktop players only. </summary>
    public class MouseBackgroundInputTests
    {
        [TestCase(true, InputDeviceChange.Disabled, false, true)]
        [TestCase(true, InputDeviceChange.Disabled, true, false)]
        [TestCase(false, InputDeviceChange.Disabled, false, false)]
        [TestCase(true, InputDeviceChange.Enabled, false, false)]
        [TestCase(true, InputDeviceChange.Removed, false, false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldReenable_OnlyAMouseDisabledWithoutFocus(bool isMouse, InputDeviceChange change,
            bool focused, bool expected)
        {
            Assert.AreEqual(expected, MouseBackgroundInput.ShouldReenable(isMouse, change, focused));
        }
    }
}