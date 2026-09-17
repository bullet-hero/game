using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // THE ONE DROPDOWN WHOSE CHOICES A .uxml CANNOT CARRY. Every other list in the settings screen
    // is an enum the project owns, so the markup can spell the options out and the binder reads the
    // selection back by index; this one is whatever modes the player's display reports, which is
    // known only at runtime and differs between two machines running the same build.
    //
    // It is therefore NOT a LocalizedEnumDropdown and deliberately not localized at all: "1920 x
    // 1080" is the same string in every language, and a translator handed it could only get it
    // wrong. The label above it is localized; the numbers are not.
    //
    // The list always leads with a NATIVE entry, which is the zero sentinel
    // (DisplayGraphicsSettings.NativeResolution) rather than a resolution - a fresh install and a
    // player who moved the game to a different monitor both want the display's own size, and storing
    // a concrete one would pin them to whatever the first machine happened to be.
    //
    // Duplicates are dropped: Screen.resolutions lists one entry per refresh rate, so a 144 Hz
    // monitor reports 1920x1080 four or five times over. The refresh rate is deliberately not part
    // of the setting (Screen.SetResolution without one keeps the current rate), so the sizes are all
    // this needs.

    /// <summary>
    /// Fills a <see cref="DropdownField"/> with the resolutions this display reports and converts
    /// between the selected row and the width/height pair stored in the settings.
    /// </summary>
    public sealed class ResolutionDropdown
    {
        /// <summary> What the native row reads before anything localized it, and what it keeps
        /// reading if the table carries no entry. </summary>
        public const string NativeChoice = "Native";

        private readonly DropdownField _field;
        private readonly List<Vector2Int> _sizes = new();

        // THE NATIVE ROW IS THE ONLY TRANSLATABLE ONE - every other row is "1920 x 1080", which is
        // the same in both languages. It is passed in rather than resolved here, because this class
        // sits below the localization contract and has no business asking for text.
        //
        // Translating it is safe for a reason worth stating: TryResolve matches a row against the
        // formatted sizes and answers FALSE for anything else, so the native row is identified by
        // not being a size rather than by its own spelling.
        private string _nativeChoice;

        public ResolutionDropdown(DropdownField field, string nativeChoice = NativeChoice)
        {
            _field = field;
            _nativeChoice = string.IsNullOrEmpty(nativeChoice) ? NativeChoice : nativeChoice;
            if (_field == null) return;

            Rebuild();
        }

        /// <summary> Re-labels the native row, for a language change. Keeps the selected row.
        /// </summary>
        public void SetNativeChoice(string nativeChoice)
        {
            if (string.IsNullOrEmpty(nativeChoice) || nativeChoice == _nativeChoice) return;

            _nativeChoice = nativeChoice;
            if (_field == null) return;

            var index = _field.index;
            Rebuild();
            if (index >= 0 && index < _field.choices.Count)
                _field.SetValueWithoutNotify(_field.choices[index]);
        }

        /// <summary> Rebuilds the list from the display's current modes. </summary>
        public void Rebuild()
        {
            if (_field == null) return;

            _sizes.Clear();

            var choices = new List<string> { _nativeChoice };

            foreach (var resolution in Screen.resolutions)
            {
                var size = new Vector2Int(resolution.width, resolution.height);
                if (_sizes.Contains(size)) continue;

                _sizes.Add(size);
                choices.Add(Format(size.x, size.y));
            }

            _field.choices = choices;
        }

        /// <summary> The width/height a selected row stands for. False for the native row, whose
        /// answer is the zero sentinel rather than a size. </summary>
        public bool TryResolve(string choice, out int width, out int height)
        {
            for (var i = 0; i < _sizes.Count; i++)
            {
                if (Format(_sizes[i].x, _sizes[i].y) != choice) continue;

                width = _sizes[i].x;
                height = _sizes[i].y;
                return true;
            }

            width = 0;
            height = 0;
            return false;
        }

        // A stored size the display no longer reports - the player moved the window to another
        // monitor - falls back to the native row rather than adding a phantom entry: the setting
        // still says what it said, and the list still says only what this display can do.

        /// <summary> Selects the row for a stored size, without raising a change event. </summary>
        public void SetValueWithoutNotify(int width, int height)
        {
            if (_field == null) return;

            var index = 0;
            for (var i = 0; i < _sizes.Count; i++)
            {
                if (_sizes[i].x != width || _sizes[i].y != height) continue;

                index = i + 1; // +1 for the native row at the head of the list
                break;
            }

            _field.SetValueWithoutNotify(_field.choices[index]);
        }

        private static string Format(int width, int height) => width + " x " + height;
    }
}