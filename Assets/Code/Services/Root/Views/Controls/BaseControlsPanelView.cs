using System;
using System.Collections.Generic;
using System.Text;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Elements;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    // Seven independent settings groups, each its own .uxml and unmanaged view. Two rules, each a silent bug
    // if broken: Write() ignores edits made while pushing; MarkChanged() resets the control session. Panels
    // never save.

    /// <summary>
    /// Base of every Controls-tab panel: model access, the push/write guard, and the shared UI helpers.
    /// </summary>
    public abstract class BaseControlsPanelView : ViewParent
    {
        protected readonly GameData GameData;
        protected readonly ControlService Controls;

        /// <summary>Every panel here draws enum values a player reads, so the contract is taken by the
        /// base rather than by each of the eight.</summary>
        protected readonly ILocalizedText Text;

        protected readonly CompositeDisposable Disposables = new();

        private readonly Subject<Unit> _onAnyChanged = new();
        // Refresh delegates rather than the editors themselves: EnumMaskEditor is generic over
        // its own flags enum, and the four masks on this screen are two different ones.
        private readonly List<Action> _maskRefreshers = new();

        private bool _pushing;

        /// <summary> Fires on every edit this panel made. SettingsView owns the save. </summary>
        public IObservable<Unit> OnAnyChanged => _onAnyChanged;

        protected ControlsSettings Settings => GameData.Settings.Controls;
        protected bool IsPushing => _pushing;

        protected BaseControlsPanelView(GameData gameData, ControlService controls,
            ILocalizedText text, VisualElement root)
            : base(root)
        {
            GameData = gameData;
            Controls = controls;
            Text = text;
        }

        /// <summary> An enum member as the player reads it, falling back to the humanized member name
        /// for one the table has no entry for. </summary>
        protected string Localized<TEnum>(TEnum value) where TEnum : struct, Enum
            => Text == null
                ? Humanize(value.ToString())
                : Text.GetOr(EnumKeys.Key(value), Humanize(value.ToString()));

        // LocalizedDropdown reads by index and rebuilds its own list on a language change. Writing member
        // names into a list and parsing them back throws as soon as a choice is not English.

        /// <summary> A dropdown over an enum whose rows come from the table and whose value is read
        /// back by index. Registered for this panel's lifetime; write through <paramref name="write"/>.
        /// </summary>
        protected LocalizedEnumDropdown<TEnum> LocalizedDropdown<TEnum>(DropdownField field,
            Action<TEnum> write) where TEnum : struct, Enum
        {
            var dropdown = new LocalizedEnumDropdown<TEnum>(field, Text);
            dropdown.Register().AddTo(Disposables);
            dropdown.Value.Subscribe(value => Write(() => write(value))).AddTo(Disposables);
            return dropdown;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RegisterImpl();
            Push();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            Disposables.Dispose();
            _onAnyChanged.Dispose();
        }

        /// <summary> Model to UI, for this panel and every mask it owns. </summary>
        public void Push()
        {
            _pushing = true;

            PushImpl();
            RefreshMasks();

            _pushing = false;
        }

        /// <summary> Subscribe every field once. Called before the first push. </summary>
        protected abstract void RegisterImpl();

        /// <summary> Write the model into the controls. Runs with the write guard held. </summary>
        protected abstract void PushImpl();

        protected void Write(Action action)
        {
            if (_pushing) return;

            action();
            MarkChanged();
        }

        protected void MarkChanged()
        {
            Controls.ResetSession();
            _onAnyChanged.OnNext(Unit.Default);
        }

        #region Masks

        // Building is shared (EnumMaskEditor draws one toggle per declared bit); only this screen's two rules
        // stay here. No binary readout: a dash-key mask reads as a list of keys, and a bit string would name
        // bits whose order nobody here knows.

        /// <summary> Fills a container with one toggle per declared flag. </summary>
        protected void BuildMask<TFlags>(VisualElement container, Func<TFlags> read, Action<TFlags> write)
            where TFlags : struct, Enum
        {
            var editor = new EnumMaskEditor<TFlags>(container, read,
                value => Write(() => write(value)),
                flag => Humanize(flag.ToString()), binaryReadout: false);

            _maskRefreshers.Add(editor.Refresh);
            editor.AddTo(Disposables);
        }

        private void RefreshMasks()
        {
            for (var i = 0; i < _maskRefreshers.Count; i++) _maskRefreshers[i]();
        }

        #endregion

        #region Helpers

        protected static void Display(VisualElement element, bool visible)
            => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        // No FillEnumChoices/ParseEnum on purpose: they work only while rows are English. Use
        // LocalizedDropdown, or the next panel reintroduces the defect.

        // What a device or mode looks like is a USS class derived from the enum member's name, so a new
        // ControlDevice needs one rule and nothing here; a member with no rule draws nothing. Mode pictures:
        // ControlsStyle.uss. Device pictures: Style.uss, shared with the corner device indicator.

        /// <summary> Puts `stem--{kebab of value}` on the element, clearing whichever modifier of
        /// that same stem it carried before. </summary>
        protected static void ApplyIconClass<TEnum>(VisualElement element, string stem, TEnum value)
            where TEnum : struct, Enum
        {
            if (element == null) return;

            foreach (TEnum member in Enum.GetValues(typeof(TEnum)))
                element.RemoveFromClassList(stem + "--" + Kebab(member.ToString()));

            element.AddToClassList(stem);
            element.AddToClassList(stem + "--" + Kebab(value.ToString()));
        }

        /// <summary> "KeyboardMouse" to "keyboard-mouse" - an enum member spelled the way USS is. </summary>
        protected static string Kebab(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;

            var builder = new StringBuilder(value.Length + 4);
            builder.Append(char.ToLowerInvariant(value[0]));

            for (var i = 1; i < value.Length; i++)
            {
                if (char.IsUpper(value[i]) && !char.IsUpper(value[i - 1])) builder.Append('-');
                builder.Append(char.ToLowerInvariant(value[i]));
            }

            return builder.ToString();
        }

        // Fallback for a key with no entry, and the ONLY spelling of the mask toggles: a dash key or pad
        // button is the label printed on the hardware, the same word in every language. Prose goes through
        // Localized*.

        /// <summary> "KeyboardMouse" to "Keyboard Mouse". </summary>
        protected static string Humanize(string value) => MaskBits.Humanize(value);

        #endregion
    }
}