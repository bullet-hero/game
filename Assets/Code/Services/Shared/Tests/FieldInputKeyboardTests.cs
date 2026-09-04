using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // Small, and pinned anyway: the sign button is the only way to type a negative number on
    // Android, whose numeric layouts ship no minus key. A kind quietly losing it would make every
    // negative position unenterable on a phone, and nothing on screen would say why.
    public class FieldInputKeyboardTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Integer_IsNumberPad()
        {
            Assert.AreEqual(TouchScreenKeyboardType.NumberPad,
                FieldInputKeyboard.Resolve(FieldInputKind.Integer));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Decimal_IsDecimalPad()
        {
            Assert.AreEqual(TouchScreenKeyboardType.DecimalPad,
                FieldInputKeyboard.Resolve(FieldInputKind.Decimal));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Text_IsDefault()
        {
            Assert.AreEqual(TouchScreenKeyboardType.Default,
                FieldInputKeyboard.Resolve(FieldInputKind.Text));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeedsSignButton_EveryNumericKind_IsTrue()
        {
            Assert.IsTrue(FieldInputKeyboard.NeedsSignButton(FieldInputKind.Integer));
            Assert.IsTrue(FieldInputKeyboard.NeedsSignButton(FieldInputKind.Decimal));
            Assert.IsFalse(FieldInputKeyboard.NeedsSignButton(FieldInputKind.Text));
        }
    }
}
