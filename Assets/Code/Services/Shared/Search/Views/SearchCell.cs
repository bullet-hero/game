using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Search.Views
{
    // The one row/cell every search result is drawn into, whichever domain produced it. What used to
    // be nine hand-built CreateCell methods is now one element a provider FILLS: preview, title,
    // subtitle, origin badge, and what choosing it will do.
    //
    // TWO ROWS, not one. The first carries what the author is looking for (the picture and the name),
    // the second everything that answers "which one is this and what happens if I press it" - the
    // type, the id, the origin, the action. Cramming those onto one line made a row that could only
    // be read by width, and the palette mixes domains, so a row has more to say than a picker's does.
    //
    // Uniform across domains on purpose: the palette puts a shape next to a command next to an
    // object, and nine different cell shapes in one list read as nine different lists. What stays
    // per-domain is the PICTURE - the provider binds the preview slot, and everything a domain knows
    // about how to draw itself lives there.
    //
    // The layout difference between a grid cell and a list row is a USS class, not a second element:
    // the parts are the same and only their arrangement changes.

    /// <summary> One search result, in either layout. </summary>
    public class SearchCell : VisualElement
    {
        public const string UssClassName = "search-cell";
        public const string GridUssClassName = "search-cell--grid";
        public const string ListUssClassName = "search-cell--list";
        public const string CurrentUssClassName = "search-cell--current";

        /// <summary>Where the focus ring is standing - not the same fact as <see cref="CurrentUssClassName"/>.</summary>
        public const string FocusedUssClassName = "search-cell--focused";

        private readonly Label _title;

        // WHERE THE ROW CAME FROM, as a chip at the head of the meta line. The level browser is
        // what needs it - a list mixing the player's own levels with the ones the game ships has to
        // say which is which on the ROW, not only in the filter that let it through - and it is
        // empty everywhere else, which costs an unset label.
        private readonly Label _tag;

        private readonly Label _type;

        // The two parents those move between, per layout - see the title row's own comment.
        private readonly VisualElement _titleRow;
        private VisualElement _meta;

        // OPT-IN, because this cell has two callers with opposite needs. The level browser wants its
        // three facts - progress, length, source - pinned to the end of the NAME, where a wide row
        // has the room and they line up down the list. The editor's own search wants its action label
        // where it has always been, at the end of the ROW, because there it reads as "what pressing
        // this does" rather than as a property of the thing named.
        private bool _pinFactsToTitle;
        private readonly Label _subtitle;
        private readonly Label _badge;
        private readonly Label _action;

        // TWO PICTURES BESIDE TWO OF THE LABELS, and the cell does not know what either of them
        // shows. A caller hands in a USS class and the stylesheet decides the image - which is what
        // lets this stay in Services.Shared with no reference to any icon, and what lets the level
        // browser's marks (protected, cleared, cleared by a bot) live in its own sheet beside its
        // other rules.
        //
        // They are ELEMENTS, not `background-image` on the labels themselves: a label's background
        // sits behind its text and is sized by it, so a mark drawn that way disappears the moment
        // the text beside it is empty - which is exactly the case here, since a cleared level shows
        // a mark INSTEAD of a percentage rather than beside one.
        private readonly VisualElement _badgeIcon;
        private readonly VisualElement _actionIcon;

        // What each icon element is currently wearing, so the next call can take it off again. A
        // recycled cell that kept the previous row's class would show a bot mark on a level nobody
        // has played.
        private string _badgeIconClass;
        private string _actionIconClass;

        private System.Action _buttonPressed;

        public SearchPreviewSlot Preview { get; }

        /// <summary>Optional per-row button, hidden unless a provider claims it (audio preview).</summary>
        public Button Button { get; }

        // FOCUSABLE, SO A PAD CAN REACH A LEVEL AT ALL. Every consumer of this cell listens for a
        // `ClickEvent` on it, and `UINavigationService` turns a gamepad's submit into exactly that -
        // so one flag is the whole of it, with no second activation path to keep in step. A plain
        // `VisualElement` needs nothing else: `focusable` gives it `canGrabFocus`, `tabIndex` is
        // already 0, and it delegates focus to nothing, which is `NavigateFocusRing`'s full test.
        //
        // The focus CLASS is separate from `search-cell--current`, and the two mean different
        // things: current is the value a picker is editing, focused is where the ring is standing.
        // Both can be on at once, which is what an author scrolling a picker with a pad sees.
        public SearchCell()
        {
            AddToClassList(UssClassName);

            focusable = true;

            // Registered once here, never per bind: a cell is rebound on every keystroke of a
            // search, and a handler added at bind time would pile up on it for the session - the
            // rule this class already keeps for its own Button.
            RegisterCallback<FocusInEvent>(_ => EnableInClassList(FocusedUssClassName, true));
            RegisterCallback<FocusOutEvent>(_ => EnableInClassList(FocusedUssClassName, false));

            Preview = new SearchPreviewSlot();
            Add(Preview);

            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("search-cell__text");
            Add(text);

            // Row one: the name, and - in the LIST layout - whatever belongs beside it on the far
            // right. A row is wide and its second line is the description; the two facts that decide
            // whether a row is even worth reading (where it came from, how long it is) read better
            // pinned to the end of the name than buried in front of that description. In the GRID
            // layout there is no room for either beside a 180px title, so SetLayout moves them back
            // down to the meta line.
            _titleRow = new VisualElement { pickingMode = PickingMode.Ignore };
            _titleRow.AddToClassList("search-cell__title-row");
            text.Add(_titleRow);

            _title = new Label { pickingMode = PickingMode.Ignore, enableRichText = true };
            _title.AddToClassList("text1");
            _title.AddToClassList("search-cell__title");
            _titleRow.Add(_title);

            // Row two: type, id, origin - everything that tells two similar names apart.
            var meta = new VisualElement { pickingMode = PickingMode.Ignore };
            meta.AddToClassList("search-cell__meta");
            text.Add(meta);
            _meta = meta;

            _type = new Label { pickingMode = PickingMode.Ignore };
            _type.AddToClassList("text1");
            _type.AddToClassList("search-cell__type");
            meta.Add(_type);

            _tag = new Label { pickingMode = PickingMode.Ignore };
            _tag.AddToClassList("text1");
            _tag.AddToClassList("search-cell__tag");
            meta.Add(_tag);

            _subtitle = new Label { pickingMode = PickingMode.Ignore };
            _subtitle.AddToClassList("text1");
            _subtitle.AddToClassList("search-cell__subtitle");
            meta.Add(_subtitle);

            _badgeIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            _badgeIcon.AddToClassList("search-cell__facet-icon");
            _badgeIcon.style.display = DisplayStyle.None;
            meta.Add(_badgeIcon);

            _badge = new Label { pickingMode = PickingMode.Ignore };
            _badge.AddToClassList("text1");
            _badge.AddToClassList("search-cell__badge");
            meta.Add(_badge);

            _actionIcon = new VisualElement { pickingMode = PickingMode.Ignore };
            _actionIcon.AddToClassList("search-cell__facet-icon");
            _actionIcon.style.display = DisplayStyle.None;
            Add(_actionIcon);

            _action = new Label { pickingMode = PickingMode.Ignore };
            _action.AddToClassList("text1");
            _action.AddToClassList("search-cell__action-label");
            Add(_action);

            Button = new Button { text = string.Empty };
            Button.AddToClassList("btn-icon1");
            Button.AddToClassList("search-cell__button");
            Button.style.display = DisplayStyle.None;

            // Registered once here rather than per bind - a virtualised list rebinds continuously, and
            // a handler added per bind accumulates one copy per time the row was ever shown. The
            // propagation stop is what keeps previewing from also picking.
            Button.RegisterCallback<ClickEvent>(evt =>
            {
                _buttonPressed?.Invoke();
                evt.StopPropagation();
            });
            Add(Button);
        }

        /// <summary> Pins progress, length and source to the end of the title row instead of leaving
        /// them on the meta line and the row's end. The level browser's arrangement. </summary>
        public void PinFactsToTitle(bool pin) => _pinFactsToTitle = pin;

        /// <summary> Switches between the grid and list arrangements. </summary>
        public void SetLayout(SearchCellLayout layout)
        {
            var grid = layout == SearchCellLayout.Grid;
            var host = grid || !_pinFactsToTitle ? _meta : _titleRow;

            // Re-parented rather than duplicated: one label per fact, so nothing can show two
            // different answers, and the move is a no-op when the layout has not actually changed.
            if (_tag.parent != host)
            {
                if (host == _meta)
                {
                    _meta.Insert(0, _tag);
                    _meta.Insert(0, _type);
                    Add(_actionIcon);
                    Add(_action);
                }
                else
                {
                    // Progress first, then the length, then the source - left to right, in the order
                    // a row is scanned once the name has been read. The mark leads its own label,
                    // which is why it is re-parented in the same move rather than left behind.
                    _titleRow.Add(_actionIcon);
                    _titleRow.Add(_action);
                    _titleRow.Add(_type);
                    _titleRow.Add(_tag);
                }
            }

            EnableInClassList(GridUssClassName, grid);
            EnableInClassList(ListUssClassName, layout == SearchCellLayout.List);
        }

        /// <summary> The title, with the query's own characters emphasised. </summary>
        public void SetTitle(string title, in SearchMatchRanges ranges)
            => _title.text = SearchHighlight.Build(title, ranges);

        /// <summary> What KIND of thing this is - "Shape", "Theme", "Command". </summary>
        /// <summary> A short chip saying where this row came from. Null hides it. </summary>
        public void SetTag(string tag) => Assign(_tag, tag);

        public void SetType(string type) => Assign(_type, type);

        /// <summary> The identifying detail - an id, a frame range, a tempo. </summary>
        public void SetSubtitle(string subtitle) => Assign(_subtitle, subtitle);

        /// <summary> The origin badge. Hidden for a fixed option, which nobody authored. </summary>
        public void SetBadge(string badge) => Assign(_badge, badge);

        /// <summary> What choosing this row will do - "Select", "Execute", "Go to", "Open". </summary>
        public void SetActionLabel(string action) => Assign(_action, action);

        /// <summary> A picture beside the badge, named by the USS class that draws it. Null hides
        /// it. </summary>
        public void SetBadgeIcon(string ussClass)
            => _badgeIconClass = AssignIcon(_badgeIcon, _badgeIconClass, ussClass);

        /// <summary> A picture beside the action label, named by the USS class that draws it. Null
        /// hides it. </summary>
        public void SetActionIcon(string ussClass)
            => _actionIconClass = AssignIcon(_actionIcon, _actionIconClass, ussClass);

        /// <summary> Marks this cell as holding the value the caller is currently editing. </summary>
        public void SetCurrent(bool current) => EnableInClassList(CurrentUssClassName, current);

        /// <summary> Shows the per-row button with an icon, and what pressing it does. </summary>
        public void SetButton(VectorImage icon, System.Action pressed)
        {
            _buttonPressed = pressed;
            Button.style.backgroundImage = icon == null
                ? new StyleBackground(StyleKeyword.None)
                : new StyleBackground(Background.FromVectorImage(icon));
            Button.style.display = pressed != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary> Everything cleared - what a recycled cell shows before it is filled again. </summary>
        public void ClearCell()
        {
            Preview.SetEmpty();
            SetTitle(string.Empty, SearchMatchRanges.None);
            SetType(null);
            SetSubtitle(null);
            SetBadge(null);
            SetBadgeIcon(null);
            SetActionLabel(null);
            SetActionIcon(null);
            SetCurrent(false);
            SetButton(null, null);
            SetEnabled(true);
            tooltip = null;
        }

        // An empty label still occupies its own margins and pushes the row's second line apart, so it
        // is hidden rather than merely blanked - a recycled row would otherwise be taller than a fresh
        // one showing the same thing.
        private static void Assign(Label label, string value)
        {
            label.text = value ?? string.Empty;
            label.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // Returns what was applied, so the caller keeps exactly one string per icon and this stays
        // static - a cell holds two of these and neither may learn about the other.
        private static string AssignIcon(VisualElement icon, string current, string wanted)
        {
            if (!string.IsNullOrEmpty(current)) icon.RemoveFromClassList(current);
            if (!string.IsNullOrEmpty(wanted)) icon.AddToClassList(wanted);

            icon.style.display = string.IsNullOrEmpty(wanted) ? DisplayStyle.None : DisplayStyle.Flex;
            return wanted;
        }
    }
}