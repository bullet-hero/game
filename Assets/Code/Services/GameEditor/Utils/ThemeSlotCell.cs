using System;
using BH.Shared.Extensions;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // Two grids show the same 64 slots - the theme editor, where a slot is coloured and named, and
    // the ThemeRef picker, where one is chosen - so the cell is built once here rather than twice.
    // It stays a bare swatch: the grid is read as a MATRIX, and a number or a name under every cell
    // turns it into a list. A slot's index and name are answered beside the grid, for the selected
    // one alone. What the cell does carry is a faint border of its own at all times, so a fully
    // transparent slot reads as an empty box instead of vanishing into the window - an unset
    // palette used to look like a grid with holes punched in it.

    /// <summary> One cell of the 8x8 theme palette: a swatch that can be selected. </summary>
    public sealed class ThemeSlotCell
    {
        private static readonly Color IdleBorder = new(1f, 1f, 1f, 0.2f);

        // 56 rather than the 40 this started at: the grid is a touch target on a phone, and a
        // 40px swatch with 4px between them is below every finger-size floor there is. The two
        // grids' own containers are sized from it - 8 * (CellSize + margins), PLUS 16px of
        // slack and flex-shrink: 0. An exact 8 * 60 container shrinks or rounds down by a
        // fraction of a pixel and wraps the eighth cell onto a ninth row; the slack is what
        // keeps the matrix square.
        public const float CellSize = 56f;

        private const float IdleBorderWidth = 1f;

        private readonly VisualElement _root;

        public VisualElement Root => _root;

        public ThemeSlotCell(int index, Action<int> onClick)
        {
            _root = new VisualElement();
            _root.style.width = CellSize;
            _root.style.height = CellSize;
            _root.style.marginTop = 2;
            _root.style.marginRight = 2;
            _root.style.marginBottom = 2;
            _root.style.marginLeft = 2;

            // The grid is built in code rather than from a template, so this is also the one place
            // the shared `--radius-small` rung has to be spelled out as a number.
            _root.style.borderTopLeftRadius = 4;
            _root.style.borderTopRightRadius = 4;
            _root.style.borderBottomLeftRadius = 4;
            _root.style.borderBottomRightRadius = 4;
            _root.SetBorderColor(IdleBorder, IdleBorderWidth);

            _root.RegisterCallback<ClickEvent>(_ => onClick(index));
        }

        /// <summary> The slot's colour, or nothing when there is no level to resolve it against. </summary>
        public void SetColor(Color? color) =>
            _root.style.backgroundColor =
                color.HasValue ? new StyleColor(color.Value) : new StyleColor(StyleKeyword.Null);

        public void SetSelected(bool selected, Color color, float width) =>
            _root.SetBorderColor(selected ? color : IdleBorder, selected ? width : IdleBorderWidth);
    }
}