using System;
using System.Collections.Generic;
using BH.Shared.Extensions;
using SimpleUITK.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // A FACE, NOT A CONTROL. The dropdown stays exactly what it was - the one element its binding code
    // reads and writes, the one its localized label and tooltip are bound to - and this only hides
    // its popup input and draws the same choices as a row of segments in that slot. A press sets the
    // dropdown's INDEX, which raises the dropdown's own ChangeEvent, so every binder in the project
    // (SettingsValues, LocalizedEnumDropdown, the Controls panels) goes on working without knowing
    // this exists.
    //
    // For an enum of two to four short members: every option visible at once is one press instead
    // of two, and a player reads the whole range without opening anything. A longer list (texture
    // size, window mode) stays a dropdown - seven segments do not fit a phone's row.
    //
    // WHAT IT CANNOT HEAR is a push: SetValueWithoutNotify moves the dropdown silently, and a choices
    // list rebuilt on a language change raises nothing either. So the owner calls Refresh after every
    // push - SettingsView does it wherever it pushes - rather than this polling the dropdown.
    //
    // The popup would still open from inside the field: a pointer or a submit on a segment bubbles
    // up to the DropdownField, whose own handlers open its menu. Both are stopped at the group.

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

        // A LANGUAGE CHANGE RENAMES THE SEGMENTS, IT DOES NOT REBUILD THEM. Clearing the group and
        // adding fresh buttons leaves a ToggleButtonGroup with no selection, and one that may not be
        // empty (allowEmptySelection = false) selects its FIRST button on its own and reports it as
        // a change - which OnPicked read as a press and wrote into the dropdown. Every segmented
        // setting jumped to its first member on a language switch that way; the menu background
        // (first member None, default Bot) is where it was visible. A rebuild is still needed when
        // the NUMBER of choices moves, so that path is fenced too: _rebuilding for an event raised
        // inside it, and the stale check in OnPicked for one the dispatcher queued until after.
        //
        // AND THE GROUP MAY BE EMPTY, which removes the mechanism rather than fencing it. The rename
        // and the two fences above held, yet the setting kept landing on None on a phone: as long as
        // allowEmptySelection is false, Unity selects button 0 by itself whenever the group finds
        // itself empty, and every path that reaches that state is one more fence to get right. With
        // it true, nothing but a press ever selects a segment. The cost is that a press on the lit
        // segment now CLEARS it, which OnPicked answers by lighting the dropdown's index again.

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