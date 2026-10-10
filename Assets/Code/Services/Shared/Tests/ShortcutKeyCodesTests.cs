using System;
using System.Collections.Generic;
using BH.Services.Shared.Keybindings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Tests
{
    // A failing alias means a shortcut that silently never fires. The generated half covers ordinary keys;
    // the alias list is CLOSED and MINIMAL and restated here on purpose. Docs/TESTING-LOCKS.md

    /// <summary> ShortcutKeyCodes: the Input System key to legacy KeyCode bridge, its generated half
    /// and its closed alias list. </summary>
    public class ShortcutKeyCodesTests
    {
        // Every alias the table declares, and nothing else.
        private static readonly (Key Key, KeyCode Code)[] Aliases =
        {
            (Key.Digit0, KeyCode.Alpha0), (Key.Digit1, KeyCode.Alpha1), (Key.Digit2, KeyCode.Alpha2),
            (Key.Digit3, KeyCode.Alpha3), (Key.Digit4, KeyCode.Alpha4), (Key.Digit5, KeyCode.Alpha5),
            (Key.Digit6, KeyCode.Alpha6), (Key.Digit7, KeyCode.Alpha7), (Key.Digit8, KeyCode.Alpha8),
            (Key.Digit9, KeyCode.Alpha9),

            (Key.Numpad0, KeyCode.Keypad0), (Key.Numpad1, KeyCode.Keypad1), (Key.Numpad2, KeyCode.Keypad2),
            (Key.Numpad3, KeyCode.Keypad3), (Key.Numpad4, KeyCode.Keypad4), (Key.Numpad5, KeyCode.Keypad5),
            (Key.Numpad6, KeyCode.Keypad6), (Key.Numpad7, KeyCode.Keypad7), (Key.Numpad8, KeyCode.Keypad8),
            (Key.Numpad9, KeyCode.Keypad9),
            (Key.NumpadEnter, KeyCode.KeypadEnter), (Key.NumpadDivide, KeyCode.KeypadDivide),
            (Key.NumpadMultiply, KeyCode.KeypadMultiply), (Key.NumpadMinus, KeyCode.KeypadMinus),
            (Key.NumpadPlus, KeyCode.KeypadPlus), (Key.NumpadPeriod, KeyCode.KeypadPeriod),
            (Key.NumpadEquals, KeyCode.KeypadEquals),

            (Key.Enter, KeyCode.Return),
            (Key.LeftCtrl, KeyCode.LeftControl), (Key.RightCtrl, KeyCode.RightControl),
            (Key.LeftMeta, KeyCode.LeftCommand), (Key.RightMeta, KeyCode.RightCommand),
            (Key.ContextMenu, KeyCode.Menu), (Key.PrintScreen, KeyCode.Print),
            (Key.Backquote, KeyCode.BackQuote),
        };

        // The keys the editor's own focus-scoped handlers actually press: the four arrows a timeline
        // and the frame hierarchy navigate with, and the digits the gizmo modes sit on.
        private static readonly Key[] FocusScoped =
        {
            Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow,
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7,
        };

        // Redundant today (Key and KeyCode both alias Meta/Command/Apple) but kept; the RIGHT pair is
        // load-bearing.
        private static readonly string[] KnownRedundant =
        {
            "LeftCommand -> LeftMeta",
        };

        private static KeyCode CodeOf(Key key)
        {
            Assert.IsTrue(ShortcutKeyCodes.TryGetKeyCode(key, out var code), $"{key} translates to nothing");
            return code;
        }

        #region The generated half

        // The bulk of the table is a name match, and these are the shapes it has to cover: a letter,
        // a function key, a word, and the arrows every navigating handler in the editor reads.
        [TestCase(Key.A, KeyCode.A)]
        [TestCase(Key.Z, KeyCode.Z)]
        [TestCase(Key.F1, KeyCode.F1)]
        [TestCase(Key.F12, KeyCode.F12)]
        [TestCase(Key.Space, KeyCode.Space)]
        [TestCase(Key.Escape, KeyCode.Escape)]
        [TestCase(Key.Tab, KeyCode.Tab)]
        [TestCase(Key.Delete, KeyCode.Delete)]
        [TestCase(Key.UpArrow, KeyCode.UpArrow)]
        [TestCase(Key.DownArrow, KeyCode.DownArrow)]
        [TestCase(Key.LeftArrow, KeyCode.LeftArrow)]
        [TestCase(Key.RightArrow, KeyCode.RightArrow)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AKeyWhoseNameMatches_IsTranslatedWithNoAlias(Key key, KeyCode expected)
        {
            Assert.AreEqual(expected, CodeOf(key));
        }

        // None is the absence of a key, not a key - translating it would let an unbound shortcut
        // match whatever KeyCode happens to sit at zero.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void None_TranslatesToNothing()
        {
            Assert.IsFalse(ShortcutKeyCodes.TryGetKeyCode(Key.None, out var code));
            Assert.AreEqual(default(KeyCode), code, "the out value was left holding something");
        }

        #endregion

        #region The alias list

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryAlias_TranslatesToWhatItDeclares()
        {
            foreach (var (key, code) in Aliases)
            {
                Assert.IsTrue(Enum.IsDefined(typeof(KeyCode), code), $"{code} is not a KeyCode member");
                Assert.AreEqual(code, CodeOf(key), $"{key} no longer aliases {code}");
            }
        }

        // MINIMAL: an alias whose two names already agree is dead weight, and dead weight in a
        // hand-maintained list is what makes it stop being read. The sweep reports every offender
        // at once rather than the first, since the answer moves with the Unity version.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryAlias_IsAKeyTheGeneratedHalfWouldHaveMissed()
        {
            var redundant = new List<string>();

            foreach (var (key, code) in Aliases)
            {
                var parsed = Enum.TryParse<KeyCode>(key.ToString(), out var byName);
                if (!parsed || byName != code) continue;

                redundant.Add($"{key} -> {code}");
            }

            CollectionAssert.AreEquivalent(KnownRedundant, redundant,
                "the set of aliases the generated half already covers has moved");
        }

        // The two families the table's own comment calls the bulk of it, stated as the rule rather
        // than as thirty rows: the Input System spells them DigitN/NumpadN, the legacy enum AlphaN/
        // KeypadN.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryDigitAndNumpadDigit_LandsOnItsLegacySpelling()
        {
            for (var digit = 0; digit <= 9; digit++)
            {
                var top = (Key)Enum.Parse(typeof(Key), $"Digit{digit}");
                var pad = (Key)Enum.Parse(typeof(Key), $"Numpad{digit}");

                Assert.AreEqual(Enum.Parse(typeof(KeyCode), $"Alpha{digit}"), CodeOf(top));
                Assert.AreEqual(Enum.Parse(typeof(KeyCode), $"Keypad{digit}"), CodeOf(pad));
            }
        }

        // The top row and the numpad are different keys and must stay different codes, or the gizmo
        // digits fire from a numpad press that the polled half never saw.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheTopRowAndTheNumpad_DoNotShareACode()
        {
            for (var digit = 0; digit <= 9; digit++)
            {
                var top = CodeOf((Key)Enum.Parse(typeof(Key), $"Digit{digit}"));
                var pad = CodeOf((Key)Enum.Parse(typeof(Key), $"Numpad{digit}"));

                Assert.AreNotEqual(top, pad, $"digit {digit} translates to one code from both rows");
            }
        }

        #endregion

        #region The table as a whole

        // A shared code means one KeyDownEvent matches two different bound keys, so a shortcut fires
        // from a key nobody bound it to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoTwoKeys_TranslateToOneCode()
        {
            var owners = new Dictionary<KeyCode, Key>();
            var seen = new HashSet<Key>();
            var translated = 0;

            // Enum.GetValues answers per field, so aliased members arrive twice: the owner map is keyed by
            // VALUE.
            foreach (Key key in Enum.GetValues(typeof(Key)))
            {
                if (key == Key.None) continue;
                if (!seen.Add(key)) continue;
                if (!ShortcutKeyCodes.TryGetKeyCode(key, out var code)) continue;

                translated++;
                Assert.IsFalse(owners.TryGetValue(code, out var owner),
                    $"{key} and {owner} both translate to {code}");
                owners[code] = key;
            }

            Assert.Greater(translated, 50, "the table translates almost nothing - it was not built");
        }

        // The keys this bridge exists for. A miss here is the whole failure mode: the handler stays
        // registered, the press arrives, and nothing matches it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryFocusScopedKeyTheEditorPresses_Translates()
        {
            foreach (var key in FocusScoped)
                Assert.IsTrue(ShortcutKeyCodes.TryGetKeyCode(key, out _),
                    $"{key} is pressed by a focus-scoped handler and translates to nothing");
        }

        #endregion
    }
}
