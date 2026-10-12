using System.Linq;
using BH.Services.Shared.Controls;
using NUnit.Framework;
using UnityEngine.InputSystem.Layouts;

namespace BH.Services.Shared.Tests
{
    /// <summary> MouseBackgroundInput's override is a valid layout that extends the mouse and marks it as able
    /// to run in the background. The installer itself runs in desktop players only. </summary>
    public class MouseBackgroundInputTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Layout_ExtendsMouse_AndRunsInBackground()
        {
            var layout = InputControlLayout.FromJson(MouseBackgroundInput.Layout);

            CollectionAssert.AreEqual(new[] { "Mouse" }, layout.baseLayouts.Select(name => name.ToString()));
            Assert.AreEqual(true, layout.canRunInBackground);
        }
    }
}