using System;
using BH.Shared.Extensions;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // Two grids show the same 64 slots (theme editor, ThemeRef picker), so the cell is built once. It stays a
    // bare swatch: the grid is read as a MATRIX, and index and name answer beside it for the selected slot
    // only. A faint border is always drawn so a transparent slot reads as an empty box.

    /// <summary> One cell of the 8x8 theme palette: a swatch that can be selected. </summary>
    public sealed class ThemeSlotCell
    {
        private static readonly Color IdleBorder = new(1f, 1f, 1f, 0.2f);

        // 56 for a phone touch target (40px swatches with 4px gaps are under every finger floor). Containers
        // are 8 * (CellSize + margins) PLUS 16px slack and flex-shrink: 0: an exact fit rounds down and wraps
        // the eighth cell.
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