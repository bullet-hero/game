using System;
using System.Collections.Generic;
using System.Text;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views.Controls
{
    // The Controls tab is seven panels, each its own .uxml and its own unmanaged view, and this is what
    // they share. The split is not cosmetic: the settings tree is seven independent groups (common,
    // priority, the four devices, the pad-wide block), and one 800-line view binding all of them made the
    // per-device parts impossible to find and impossible to show conditionally without a switch per field.
    //
    // Two rules every panel follows, and both exist because breaking either produces a silent bug:
    //
    //   Write() ignores edits made while pushing. Every SetValueWithoutNotify in the world still leaves
    //   dropdowns, which have no such overload for their string value - so a push that sets one would
    //   otherwise write the pushed value straight back into the model as if the player had typed it.
    //
    //   MarkChanged() resets the control session. Recency, the cursor and every driver's gesture state are
    //   derived from these settings, so a changed mode or a cleared checkbox has to start from a clean
    //   slate rather than from whatever the previous configuration accumulated.
    //
    // Panels never save anything: they raise OnAnyChanged and SettingsView debounces the one write, the
    // same contract SettingsValues has.

    /// <summary>
    /// Base of every Controls-tab panel: model access, the push/write guard, and the shared UI helpers.
    /// </summary>
    public abstract class BaseControlsPanelView : ViewParent
    {
        protected readonly GameData GameData;
        protected readonly ControlService Controls;

        protected readonly CompositeDisposable Disposables = new();

        private readonly Subject<Unit> _onAnyChanged = new();
        private readonly List<MaskToggle> _maskToggles = new();

        private bool _pushing;

        /// <summary> Fires on every edit this panel made. SettingsView owns the save. </summary>
        public IObservable<Unit> OnAnyChanged => _onAnyChanged;

        protected ControlsSettings Settings => GameData.Settings.Controls;
        protected bool IsPushing => _pushing;

        protected BaseControlsPanelView(GameData gameData, ControlService controls, VisualElement root)
            : base(root)
        {
            GameData = gameData;
            Controls = controls;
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

        // A flags enum is one toggle per declared bit, built from the enum itself: spelling the four masks
        // out in UXML would be forty-odd elements that must stay in step with the enums by hand.

        /// <summary> Fills a container with one toggle per declared flag. </summary>
        protected void BuildMask<TFlags>(VisualElement container, Func<TFlags> read, Action<TFlags> write)
            where TFlags : struct, Enum
        {
            container.Clear();

            foreach (TFlags flag in Enum.GetValues(typeof(TFlags)))
            {
                if (Convert.ToInt64(flag) == 0) continue;

                var toggle = new Toggle(Humanize(flag.ToString()));
                toggle.AddToClassList("toggle1");
                toggle.AddToClassList("controls-mask-toggle");
                container.Add(toggle);

                var captured = flag;
                toggle.SubscribeCallbackValue(_ => Write(() =>
                    write(toggle.value ? Add(read(), captured) : Remove(read(), captured)))).AddTo(Disposables);

                _maskToggles.Add(new MaskToggle(toggle, () => Has(read(), captured)));
            }
        }

        private void RefreshMasks()
        {
            foreach (var mask in _maskToggles)
                mask.Toggle.SetValueWithoutNotify(mask.Read());
        }

        private static bool Has<TFlags>(TFlags mask, TFlags flag) where TFlags : struct, Enum
            => (Convert.ToInt64(mask) & Convert.ToInt64(flag)) != 0;

        private static TFlags Add<TFlags>(TFlags mask, TFlags flag) where TFlags : struct, Enum
            => (TFlags)Enum.ToObject(typeof(TFlags), Convert.ToInt64(mask) | Convert.ToInt64(flag));

        private static TFlags Remove<TFlags>(TFlags mask, TFlags flag) where TFlags : struct, Enum
            => (TFlags)Enum.ToObject(typeof(TFlags), Convert.ToInt64(mask) & ~Convert.ToInt64(flag));

        private class MaskToggle
        {
            public readonly Toggle Toggle;
            public readonly Func<bool> Read;

            public MaskToggle(Toggle toggle, Func<bool> read)
            {
                Toggle = toggle;
                Read = read;
            }
        }

        #endregion

        #region Helpers

        protected static void Display(VisualElement element, bool visible)
            => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        protected static void FillEnumChoices<TEnum>(DropdownField field) where TEnum : struct, Enum
        {
            var choices = new List<string>();
            foreach (var value in Enum.GetValues(typeof(TEnum)))
                choices.Add(value.ToString());

            field.choices = choices;
        }

        protected static TEnum ParseEnum<TEnum>(string value, TEnum fallback) where TEnum : struct, Enum
            => Enum.TryParse<TEnum>(value, out var parsed) ? parsed : fallback;

        // WHAT A DEVICE OR A MODE LOOKS LIKE IS A USS CLASS, never a texture this layer holds, and
        // the modifier is DERIVED from the enum member's own name - so a fifth ControlDevice gets
        // its picture by adding one rule and nothing at all here. A member with no rule draws
        // nothing, which is what an unstyled class does everywhere else rather than a special case.
        //
        // The MODE pictures live in ControlsStyle.uss, which is this screen's own sheet and their
        // only reader. The DEVICE ones moved to Style.uss once the device indicator started drawing
        // the same four pictures in the corner of every screen.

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

        /// <summary> "KeyboardMouse" to "Keyboard Mouse" - the placeholder until these strings come from
        /// the localization table the rest of the settings UI already uses. </summary>
        protected static string Humanize(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;

            var builder = new StringBuilder(value.Length + 4);
            builder.Append(value[0]);

            for (var i = 1; i < value.Length; i++)
            {
                if (char.IsUpper(value[i]) && !char.IsUpper(value[i - 1])) builder.Append(' ');
                builder.Append(value[i]);
            }

            return builder.ToString();
        }

        #endregion
    }
}