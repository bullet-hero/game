using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Text;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    /// <summary>
    /// The Text object's 3x3 Horizontal x Vertical alignment picker - one mutually-exclusive grid
    /// (unlike Services.Shared.UI.ButtonMaskGroupWrapper's independent multi-toggle BitMask64),
    /// since exactly one of the 9 cells is ever the "current" alignment. Reuses the same
    /// SetCheckedPseudoState ":checked" highlight convention as ButtonMaskGroupWrapper/
    /// TimelineItemsDrawer, just scoped to one (Horizontal, Vertical) pair instead of a mask.
    /// Manually `new`'d by InspectorTextView (its owner), not DI-registered - same convention as
    /// ButtonMaskGroupWrapper/ToggleImageButtonWrapper.
    /// </summary>
    public class TextAlignmentGridWrapper : IDisposable
    {
        private readonly struct Cell
        {
            public readonly Button Button;
            public readonly TextObjectHorizontalAlignment Horizontal;
            public readonly TextObjectVerticalAlignment Vertical;

            public Cell(Button button, TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical)
            {
                Button = button;
                Horizontal = horizontal;
                Vertical = vertical;
            }
        }

        private readonly List<Cell> _cells = new(9);
        private readonly CompositeDisposable _disposables = new(9);
        private readonly Subject<(TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical)> _picked = new();

        /// <summary> Fires only when the user picks a DIFFERENT cell than the current one - see SetCurrent. </summary>
        public IObservable<(TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical)> Picked => _picked;

        private bool _mixed;
        private TextObjectHorizontalAlignment _currentHorizontal;
        private TextObjectVerticalAlignment _currentVertical;

        /// <summary> Registers one of the 9 grid buttons for its (Horizontal, Vertical) pair - call once per button, before any Bind/SetCurrent. </summary>
        public void Add(Button button, TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical)
        {
            var cell = new Cell(button, horizontal, vertical);
            _cells.Add(cell);
            _disposables.Add(button.SubscribeCallback<ClickEvent>(_ => OnClicked(cell)));
        }

        /// <summary> Refreshes which cell shows :checked to match the object's current alignment - call on Bind and after every external change (Undo/Redo, AnyApplied). </summary>
        public void SetCurrent(TextObjectHorizontalAlignment horizontal, TextObjectVerticalAlignment vertical)
        {
            _mixed = false;
            _currentHorizontal = horizontal;
            _currentVertical = vertical;
            foreach (var cell in _cells)
                cell.Button.SetCheckedPseudoState(cell.Horizontal == horizontal && cell.Vertical == vertical);
        }

        // No cell is current when the bound objects disagree - a 3x3 grid has no square meaning
        // "several answers", so the honest reading is none of them highlighted. Clicking one still
        // commits that absolute alignment to every target, which is why the same-cell no-op below
        // has to be skipped while mixed: the cell that LOOKS unselected may already be the
        // representative's, and refusing the click would make the grid feel broken.
        public void SetMixed()
        {
            _mixed = true;
            foreach (var cell in _cells)
                cell.Button.SetCheckedPseudoState(false);
        }

        private void OnClicked(Cell cell)
        {
            if (!_mixed && cell.Horizontal == _currentHorizontal && cell.Vertical == _currentVertical) return; // already the current cell - no-op, matches other pickers skipping same-value re-execution
            SetCurrent(cell.Horizontal, cell.Vertical);
            _picked.OnNext((cell.Horizontal, cell.Vertical));
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _picked.Dispose();
            _cells.Clear();
        }
    }
}
