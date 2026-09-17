using System;
using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Services.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Localization;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    // The priority order is a ListView because reordering IS this panel, and a ListView already knows how
    // to drag a row. The up/down buttons stay next to the drag handle rather than being replaced by it: a
    // drag is awkward with a thumb and impossible with a gamepad, and both paths end in the same one-step
    // move, so nothing is duplicated except the gesture.
    //
    // A row is a checkbox and a name, and deliberately nothing else. It used to carry the device's mode
    // dropdown too, which put a popup inside a virtualized, reorderable list - it rendered against the
    // recycled row rather than the one clicked - and split "this device's settings" across two places. The
    // mode now sits with the rest of them, in the device panel below.
    //
    // The list is the full six, always, in the player's own order. A device this platform does not permit
    // keeps its row and is disabled - hiding it would leave a player looking for "gyro" concluding the
    // game lost it, instead of reading that this platform does not offer it.
    //
    // itemsSource is a List the view owns rather than ControlsSettings.Priority itself: a ListView reorders
    // its source in place mid-drag, and handing it the model would mean the settings file could be saved
    // from a half-finished gesture. Commit() copies it over once the move is done.

    /// <summary>
    /// The reorderable device priority list: order, per-device active flag, and per-device mode.
    /// </summary>
    public class ControlsPriorityView : BaseControlsPanelView
    {
        private readonly ListView _list;
        private readonly List<ControlDevice> _order = new();

        private readonly Subject<ControlDevice?> _deviceSelected = new();

        // Clicking the selected row again clears the selection, and that needs to tell a real click apart
        // from the one that made the selection in the first place: a ListView raises selectionChanged only
        // when the index actually moves, and both events arrive from the same pointer press. The flag is
        // set by the selection and consumed by the click that caused it.
        private bool _selectionJustChanged;

        // The list is exactly as tall as its contents - there are four devices and there will never be a
        // fifth by surprise. The height is MEASURED off a real row rather than written down as a number,
        // because a row's height is the sum of a checkbox min-height, a button's font and padding and the
        // row's own padding, all of them living in the shared stylesheet: a hardcoded number is a copy of
        // four other numbers that no one updates, and being wrong shows up as either a scrollbar on a
        // four-item list or a band of dead space under it.
        private const int VisibleRows = 4;
        private bool _heightMeasured;

        /// <summary> The row a player clicked, or null when nothing is selected - what the device panel
        /// binds to. </summary>
        public IObservable<ControlDevice?> DeviceSelected => _deviceSelected;

        /// <summary> Null means no row is selected: the device block hides entirely. </summary>
        public ControlDevice? Selected { get; private set; }

        public ControlsPriorityView(GameData gameData, ControlService controls, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _list = Root.Q<ListView>("controls-priority-list");
        }

        protected override void RegisterImpl()
        {
            _list.itemsSource = _order;
            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;

            _list.itemIndexChanged += OnItemMoved;
            _list.selectionChanged += OnSelectionChanged;
        }

        protected override void DisposeImpl()
        {
            _list.itemIndexChanged -= OnItemMoved;
            _list.selectionChanged -= OnSelectionChanged;

            _deviceSelected.Dispose();

            base.DisposeImpl();
        }

        protected override void PushImpl()
        {
            _order.Clear();
            foreach (var device in Settings.Priority ?? ControlDeviceCatalog.Devices)
                _order.Add(device);

            _list.Rebuild();

            if (!Selected.HasValue)
            {
                _list.ClearSelection();
                return;
            }

            var index = _order.IndexOf(Selected.Value);
            if (index >= 0) _list.SetSelectionWithoutNotify(new[] { index });
        }

        #region Rows

        private VisualElement MakeItem()
        {
            var row = new VisualElement();
            row.AddToClassList("controls-priority-row");

            var active = new Toggle();
            active.AddToClassList("toggle1");

            var name = new Label();
            name.AddToClassList("text1");
            name.AddToClassList("controls-priority-name");

            var up = new Button();
            var down = new Button();
            up.AddToClassList("btn1");
            down.AddToClassList("btn1");
            up.AddToClassList("controls-priority-move");
            down.AddToClassList("controls-priority-move");
            up.AddToClassList("controls-priority-move--up");
            down.AddToClassList("controls-priority-move--down");

            var icon = new VisualElement();
            icon.AddToClassList("controls-device-icon");

            row.Add(active);
            row.Add(icon);
            row.Add(name);
            row.Add(up);
            row.Add(down);

            var data = new RowData(row, active, name) { Up = up, Down = down, Icon = icon };
            row.userData = data;

            if (!_heightMeasured) row.RegisterCallback<GeometryChangedEvent>(MeasureRowHeight);

            // Callbacks are attached once, in makeItem, and read the row's CURRENT device from its own
            // userData: a ListView recycles its rows, so a callback capturing the index it was built with
            // would edit whichever device later landed in that slot.
            active.SubscribeCallbackValue(_ => OnActiveChanged(data)).AddTo(Disposables);
            up.SubscribeCallback<ClickEvent>(_ => Move(data.Device, -1)).AddTo(Disposables);
            down.SubscribeCallback<ClickEvent>(_ => Move(data.Device, 1)).AddTo(Disposables);
            row.SubscribeCallback<ClickEvent>(_ => OnRowClicked(data)).AddTo(Disposables);

            return row;
        }

        private void MeasureRowHeight(GeometryChangedEvent evt)
        {
            if (evt.target is not VisualElement row) return;

            var height = row.resolvedStyle.height;
            if (height <= 0f) return; // laid out but not resolved yet - the next pass will carry a size

            row.UnregisterCallback<GeometryChangedEvent>(MeasureRowHeight);

            _heightMeasured = true;
            _list.style.height = height * VisibleRows;
        }

        private void BindItem(VisualElement element, int index)
        {
            if (element.userData is not RowData data) return;
            if (index < 0 || index >= _order.Count) return;

            var device = _order[index];
            var group = Settings.GetDevice(device);
            var permitted = InputPlatformRules.IsPermitted(Controls.Platform, device);

            data.Device = device;
            data.Name.text = Localized(device);
            ApplyIconClass(data.Icon, "controls-device-icon", device);
            data.Active.SetValueWithoutNotify(group.Active);

            // The ROW stays enabled even for a device this platform does not permit - only its controls
            // are disabled. A disabled element receives no pointer events at all, so disabling the whole
            // row made such a device impossible to deselect once picked, and the banner explaining why it
            // is unavailable impossible to dismiss.
            data.Active.SetEnabled(permitted);
            data.Up.SetEnabled(permitted);
            data.Down.SetEnabled(permitted);

            data.Root.EnableInClassList("controls-row-disabled", !permitted);
        }

        #endregion

        #region Editing

        // The second of the three places the "at least one active device" invariant is enforced (the SDK
        // rule and settings load are the others): the last remaining checkbox refuses to clear, because a
        // player who clears it can no longer reach this screen to undo it.
        private void OnActiveChanged(RowData data)
        {
            if (IsPushing) return;

            var wanted = data.Active.value;
            if (!wanted && !AnyOtherActive(data.Device))
            {
                data.Active.SetValueWithoutNotify(true);
                return;
            }

            Settings.GetDevice(data.Device).Active = wanted;
            MarkChanged();
        }

        private bool AnyOtherActive(ControlDevice device)
        {
            foreach (var other in ControlDeviceCatalog.Devices)
            {
                if (other == device) continue;
                if (!InputPlatformRules.IsPermitted(Controls.Platform, other)) continue;
                if (Settings.GetDevice(other).Active) return true;
            }
            return false;
        }

        private void Move(ControlDevice device, int delta)
        {
            var index = _order.IndexOf(device);
            var target = index + delta;
            if (index < 0 || target < 0 || target >= _order.Count) return;

            (_order[index], _order[target]) = (_order[target], _order[index]);

            Commit();
            _list.Rebuild();
            _list.SetSelectionWithoutNotify(new[] { target });

            Select(device);
        }

        private void OnItemMoved(int from, int to)
        {
            // The ListView has already reordered _order by the time this fires; all that is left is to
            // make the model agree with it.
            Commit();
        }

        private void OnSelectionChanged(IEnumerable<object> selection)
        {
            foreach (var item in selection)
            {
                if (item is not ControlDevice device) continue;

                _selectionJustChanged = true;
                Select(device);
                return;
            }

            Select(null);
        }

        // A second click on the row that is already selected clears it, so the device block can be put
        // away without picking some other device instead.
        private void OnRowClicked(RowData data)
        {
            if (_selectionJustChanged)
            {
                _selectionJustChanged = false;
                return;
            }

            if (Selected != data.Device) return;

            _list.ClearSelection();
            Select(null);
        }

        private void Select(ControlDevice? device)
        {
            Selected = device;
            _deviceSelected.OnNext(device);
        }

        private void Commit()
        {
            Settings.Priority = _order.ToArray();
            MarkChanged();
        }

        #endregion

        private class RowData
        {
            public readonly VisualElement Root;
            public readonly Toggle Active;
            public readonly Label Name;
            public Button Up;
            public Button Down;
            public VisualElement Icon;

            public ControlDevice Device;

            public RowData(VisualElement root, Toggle active, Label name)
            {
                Root = root;
                Active = active;
                Name = name;
            }
        }
    }
}
