using System;
using System.Collections.Generic;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Localization;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    // A host and nothing else now. It used to be the one block that showed the SELECTED device - the
    // shared knobs here, one device panel below them - and re-bound itself to the priority list's
    // selection. The list is gone and every device is shown at once, each panel carrying its own shared
    // fields (BaseControlsDevicePanelView), so what is left is adopting the four and merging their edits.

    /// <summary>
    /// The four device panels, adopted as children and pushed together.
    /// </summary>
    public class ControlsDeviceView : BaseControlsPanelView
    {
        private readonly List<BaseControlsDevicePanelView> _panels;

        public ControlsDeviceView(GameData gameData, ControlService controls,
            ControlsKeyboardMouseView keyboardMouse, ControlsTouchscreenView touchscreen,
            ControlsGamepadView gamepad, ControlsDeviceGyroView deviceGyro, ILocalizedText text,
            VisualElement root)
            : base(gameData, controls, text, root)
        {
            _panels = new List<BaseControlsDevicePanelView>
            {
                keyboardMouse, touchscreen, gamepad, deviceGyro,
            };

            foreach (var panel in _panels)
                AddChild(panel);
        }

        /// <summary> Every edit made anywhere inside this block, its child panels included. </summary>
        public IObservable<Unit> OnAnyChangedDeep
        {
            get
            {
                var streams = new List<IObservable<Unit>>(_panels.Count + 1) { OnAnyChanged };
                foreach (var panel in _panels)
                    streams.Add(panel.OnAnyChanged);

                return Observable.Merge(streams);
            }
        }

        protected override void RegisterImpl()
        {
        }

        protected override void PushImpl()
        {
            foreach (var panel in _panels)
                panel.Push();
        }
    }
}