using System;
using System.Collections.Generic;
using BH.Shared.Extensions;
using SimpleUITK.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // A FACE, NOT A CONTROL: the dropdown stays the one element binders read and write; a press sets its
    // INDEX, so its ChangeEvent reaches them. For 2-4 short members. It cannot hear a push: the owner calls
    // Refresh after every push. Pointer and Submit are stopped at the group.

    /// <summary> Draws a short DropdownField's choices as a segmented row in place of its popup. </summary>
    public sealed class SegmentedDropdown : IDisposable
    {
        public const string UssClassName = "segmented-dropdown";

        private readonly DropdownField _dropdown;
        private readonly ToggleButtonGroup _group;
        private readonly VisualElement _input;
        private readonly List<string> _shown = new();
        private readonly CompositeDisposable _disposables = new(4);

        private bool _rebuilding;

        public SegmentedDropdown(DropdownField dropdown)
        {
            _dropdown = dropdown ?? throw new ArgumentNullException(nameof(dropdown));

            _input = dropdown.Q(className: BasePopupField<string, string>.inputUssClassName);
            if (_input != null) _input.style.display = DisplayStyle.None;

            _group = new ToggleButtonGroup { allowEmptySelection = true, isMultipleSelection = false };
            _group.AddToClassList("btngroup1");
            _group.AddToClassList(UssClassName);
            _dropdown.Add(_group);

            _group.RegisterValueChangedCallback(OnPicked);
            _group.RegisterCallback<PointerDownEvent>(StopAtGroup);
            _group.RegisterCallback<NavigationSubmitEvent>(StopAtGroup);
            _dropdown.SubscribeCallbackValue<string>(_ => Refresh()).AddTo(_disposables);

            Refresh();
        }

        // A language change RENAMES the segments, never rebuilds them: a rebuilt group with
        // allowEmptySelection false selects button 0 itself and reports a change. The group MAY BE EMPTY, so
        // only a press selects; a press on the lit segment clears it and OnPicked relights.

        /// <summary> Re-reads the dropdown's choices and selection. Call after every push. </summary>
        public void Refresh()
        {
            var choices = _dropdown.choices;
            if (choices == null) return;

            if (choices.Count == _shown.Count && _group.childCount == _shown.Count)
            {
                for (var i = 0; i < choices.Count; i++)
                {
                    if (string.Equals(choices[i], _shown[i], StringComparison.Ordinal)) continue;

                    _shown[i] = choices[i];
                    if (_group[i] is Button button) button.text = choices[i];
                }
            }
            else
            {
                _rebuilding = true;
                try
                {
                    _group.Clear();
                    _shown.Clear();
                    foreach (var choice in choices)
                    {
                        _shown.Add(choice);
                        _group.Add(new Button { text = choice, focusable = true });
                    }
                }
                finally
                {
                    _rebuilding = false;
                }
            }

            var index = _dropdown.index;
            if (index >= 0 && index < _shown.Count)
                _group.SetSingleValueWithoutNotify(index, _shown.Count);
            else if (_shown.Count > 0)
                _group.SetValueWithoutNotify(new ToggleButtonGroupState(0UL, _shown.Count));
        }

        public void Dispose()
        {
            _group.UnregisterValueChangedCallback(OnPicked);
            _group.UnregisterCallback<PointerDownEvent>(StopAtGroup);
            _group.UnregisterCallback<NavigationSubmitEvent>(StopAtGroup);
            _disposables.Dispose();
        }

        private void OnPicked(ChangeEvent<ToggleButtonGroupState> e)
        {
            e.StopPropagation();
            if (_rebuilding) return;

            var index = e.newValue.GetFirstActiveValue();
            if (index < 0)
            {
                // A press on the lit segment cleared it; a segmented row always shows its value.
                var current = _dropdown.index;
                if (current >= 0 && current < _shown.Count)
                    _group.SetSingleValueWithoutNotify(current, _shown.Count);
                return;
            }

            if (index == _dropdown.index) return;

            // A state the group no longer holds is an event queued from a rebuild, not a press.
            if (_group.value.GetFirstActiveValue() != index) return;

            _dropdown.index = index;
        }

        private static void StopAtGroup(EventBase e) => e.StopPropagation();
    }
}