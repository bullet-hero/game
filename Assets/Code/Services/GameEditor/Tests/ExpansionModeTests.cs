using System;
using BH.SDK.Models.Enums.Settings;
using BH.Services.GameEditor.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// ExpansionMode.Next - the order one fold button steps through. Two views press that button,
    /// so the order is declared once; what these pin is that it really is a CYCLE, since a Next
    /// that dead-ended would leave a surface on a rung nothing can press it off.
    /// </summary>
    public class ExpansionModeTests
    {
        [TestCase(ExpansionMode.Expanded, ExpansionMode.Partial)]
        [TestCase(ExpansionMode.Partial, ExpansionMode.Collapsed)]
        [TestCase(ExpansionMode.Collapsed, ExpansionMode.Expanded)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Next_StepsToTheDeclaredRung(ExpansionMode from, ExpansionMode expected)
            => Assert.AreEqual(expected, from.Next());

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryRungReturnsToItselfInThreeSteps()
        {
            foreach (ExpansionMode mode in Enum.GetValues(typeof(ExpansionMode)))
                Assert.AreEqual(mode, mode.Next().Next().Next(), $"{mode} is not on the cycle");
        }
    }
}
