using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // The one dropdown whose choices a .uxml cannot carry (the display's modes), so NOT a
    // LocalizedEnumDropdown: "1920 x 1080" is the same in every language. Leads with the NATIVE entry (the
    // zero sentinel), so a new monitor never pins a size. Duplicates per refresh rate are dropped.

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

        // The native row is the only translatable one, passed in (this class sits below localization).
        // TryResolve answers FALSE for anything that is not a size, so the native row is identified by that,
        // not by spelling.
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