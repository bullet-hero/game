using System;
using System.Collections.Generic;
using System.Reflection;
using BH.GameEditor.Composites;
using BH.GameEditor.Composites.Values;
using BH.SDK.Generators;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Settings;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // The whole point of the generator system: no UI is written per generator. A parameters class is
    // plain public fields, and this turns those fields into a form by reflection - which editor to
    // show comes from the field's own TYPE, and everything a type can't express (order, ranges,
    // units, visibility) comes from the generator's GeneratorHints. Adding a generator adds a class
    // and nothing else.
    //
    // Field order comes from Hints.Order, never from GetFields(): the CLI does not specify that
    // ordering, so a form built on it can silently reshuffle itself after a recompile. Fields
    // missing from Order are appended in reflection order rather than dropped - a generator that
    // forgot one still gets a usable form (and the SDK's own test fails on it).
    //
    // An unrecognised field type produces a disabled placeholder row instead of throwing. A
    // generator with one odd field must still be usable through its other fields.

    /// <summary> Builds a live editing form for a generator's parameters object. </summary>
    public class GeneratorFormBuilder
    {
        private readonly EditorSettings _settings;
        private readonly IThemeRefPicker _themeRefPicker;
        private readonly TextureSelectorView _textureSelector;
        private readonly FontSelectorView _fontSelector;
        private readonly AudioSelectorView _audioSelector;
        private readonly PrefabSelectorView _prefabSelector;
        private readonly ThemeSelectorView _themeSelector;
        private readonly EffectSelectorView _effectSelector;
        private readonly ColliderSelectorView _colliderSelector;
        private readonly ParentSelectorView _parentSelector;
        private readonly EaseSelectorView _easeSelector;
        private readonly StringLocalizedEditorView _localizedEditor;

        public GeneratorFormBuilder(EditorSettings settings, IThemeRefPicker themeRefPicker,
            TextureSelectorView textureSelector, FontSelectorView fontSelector, AudioSelectorView audioSelector,
            PrefabSelectorView prefabSelector, ThemeSelectorView themeSelector, EffectSelectorView effectSelector,
            ColliderSelectorView colliderSelector, ParentSelectorView parentSelector, EaseSelectorView easeSelector,
            StringLocalizedEditorView localizedEditor)
        {
            _settings = settings;
            _themeRefPicker = themeRefPicker;
            _textureSelector = textureSelector;
            _fontSelector = fontSelector;
            _audioSelector = audioSelector;
            _prefabSelector = prefabSelector;
            _themeSelector = themeSelector;
            _effectSelector = effectSelector;
            _colliderSelector = colliderSelector;
            _parentSelector = parentSelector;
            _easeSelector = easeSelector;
            _localizedEditor = localizedEditor;
        }

        /// <summary> Fills container with one row per visible parameter field. onChanged fires after
        /// any committed edit - the caller re-estimates cost off it. </summary>
        public GeneratorForm Build(IGenerator generator, object parameters, VisualElement container,
            Action onChanged = null)
        {
            var form = new GeneratorForm(generator, parameters, onChanged);
            container.Clear();

            foreach (var field in OrderFields(generator))
            {
                var row = CreateRow(generator, field, form);
                container.Add(row.Root);
                form.Add(row);
            }

            form.RefreshVisibility();
            return form;
        }

        // Hints.Order first, then anything it forgot, in reflection order.
        private static IEnumerable<FieldInfo> OrderFields(IGenerator generator)
        {
            var fields = generator.ParametersType.GetFields(BindingFlags.Public | BindingFlags.Instance);
            var byName = new Dictionary<string, FieldInfo>(fields.Length);
            foreach (var field in fields) byName[field.Name] = field;

            var emitted = new HashSet<string>();
            foreach (var name in generator.Hints.Order)
            {
                if (!byName.TryGetValue(name, out var field)) continue;
                if (!emitted.Add(name)) continue;
                yield return field;
            }
            foreach (var field in fields)
                if (emitted.Add(field.Name))
                    yield return field;
        }

        private GeneratorForm.Row CreateRow(IGenerator generator, FieldInfo field, GeneratorForm form)
        {
            var root = new VisualElement { style = { flexGrow = 1 } };
            root.AddToClassList("inspector-fields");

            var label = new Label(BuildLabel(generator, field));
            label.AddToClassList("text1");
            root.Add(label);

            var row = new GeneratorForm.Row(field, root);
            var editor = CreateEditor(generator, field, form, row);
            root.Add(editor);
            return row;
        }

        private static string BuildLabel(IGenerator generator, FieldInfo field)
        {
            var text = GeneratorTextService.FieldLabel(generator, field.Name);
            return generator.Hints.TryGetUnit(field.Name, out var unit) && !string.IsNullOrEmpty(unit)
                ? $"{text}, {unit}"
                : text;
        }

        private VisualElement CreateEditor(IGenerator generator, FieldInfo field, GeneratorForm form,
            GeneratorForm.Row row)
        {
            var type = field.FieldType;
            var hints = generator.Hints;
            var value = field.GetValue(form.Parameters);

            // EaseType before the general enum branch: it has a purpose-built picker showing the
            // actual curve, which a 29-entry dropdown of names can't match.
            if (type == typeof(EaseType))
                return CreatePickerButton(EaseLabel((EaseType)value), button =>
                    _easeSelector.Open((EaseType)field.GetValue(form.Parameters), picked =>
                    {
                        form.Write(field.Name, picked);
                        button.text = EaseLabel(picked);
                    }));

            if (type == typeof(int)) return CreateIntField(field, form, hints, (int)value);
            if (type == typeof(uint)) return CreateUIntField(field, form, hints, (uint)value);
            if (type == typeof(float)) return CreateFloatField(field, form, hints, (float)value);
            if (type == typeof(bool)) return CreateToggle(field, form, (bool)value);
            if (type == typeof(string)) return CreateTextField(field, form, (string)value);
            if (type.IsEnum) return CreateEnumDropdown(field, form, (Enum)value);

            if (type == typeof(Vector2Value)) return CreateVector2Fields(field, form, (Vector2Value)value);

            if (type == typeof(TextureResourceId))
                return CreatePickerButton(IdLabel(((TextureResourceId)value).value), button =>
                    _textureSelector.Open((TextureResourceId)field.GetValue(form.Parameters), picked =>
                        Assign(field, form, button, picked, IdLabel(picked.value))));

            if (type == typeof(FontResourceId))
                return CreatePickerButton(IdLabel(((FontResourceId)value).value), button =>
                    _fontSelector.Open((FontResourceId)field.GetValue(form.Parameters), picked =>
                        Assign(field, form, button, picked, IdLabel(picked.value))));

            if (type == typeof(AudioResourceId))
                return CreatePickerButton(IdLabel(((AudioResourceId)value).value), button =>
                    _audioSelector.Open((AudioResourceId)field.GetValue(form.Parameters), picked =>
                        Assign(field, form, button, picked, IdLabel(picked.value))));

            if (type == typeof(PrefabId))
                return CreatePickerButton(GuidLabel(((PrefabId)value).value), button =>
                    _prefabSelector.Open((PrefabId)field.GetValue(form.Parameters), picked =>
                        Assign(field, form, button, picked, GuidLabel(picked.value))));

            if (type == typeof(ThemeId))
                return CreatePickerButton(GuidLabel(((ThemeId)value).value), button =>
                    _themeSelector.Open((ThemeId)field.GetValue(form.Parameters), picked =>
                        Assign(field, form, button, picked, GuidLabel(picked.value))));

            if (type == typeof(EffectId))
                return CreatePickerButton(GuidLabel(((EffectId)value).value), button =>
                    _effectSelector.Open((EffectId)field.GetValue(form.Parameters), picked =>
                        Assign(field, form, button, picked, GuidLabel(picked.value))));

            if (type == typeof(ColliderId))
                return CreatePickerButton(GuidLabel(((ColliderId)value).value), button =>
                    _colliderSelector.Open((ColliderId)field.GetValue(form.Parameters), picked =>
                        Assign(field, form, button, picked, GuidLabel(picked.value))));

            if (type == typeof(ObjectId))
                return CreatePickerButton(ObjectLabel((ObjectId)value), button =>
                    _parentSelector.Open((ObjectId)field.GetValue(form.Parameters), picked =>
                        Assign(field, form, button, picked, ObjectLabel(picked))));

            // The SDK's polymorphic value interfaces already have full editors - reuse them rather
            // than flattening a themeable color or a random-range float down to a plain number.
            if (typeof(IFloat).IsAssignableFrom(type))
                return Bind(new FloatValueView(_settings.FloatValueViewTemplate, _settings.DirtyFieldDelay),
                    (IFloat)value, field, form, row);
            if (typeof(IVector2).IsAssignableFrom(type))
                return Bind(new Vector2ValueView(_settings.Vector2ValueViewTemplate, _settings.DirtyFieldDelay),
                    (IVector2)value, field, form, row);
            if (typeof(IVector3).IsAssignableFrom(type))
                return Bind(new Vector3ValueView(_settings.Vector3ValueViewTemplate, _settings.DirtyFieldDelay),
                    (IVector3)value, field, form, row);
            if (typeof(IColor4).IsAssignableFrom(type))
                return Bind(new Color4ValueView(_settings.Color4ValueViewTemplate, _settings.ColorWheelViewTemplate,
                    _themeRefPicker), (IColor4)value, field, form, row);
            if (typeof(IColor3).IsAssignableFrom(type))
                return Bind(new Color3ValueView(_settings.Color3ValueViewTemplate, _settings.ColorWheelViewTemplate,
                    _themeRefPicker), (IColor3)value, field, form, row);
            if (typeof(IString).IsAssignableFrom(type))
                return CreateStringValueView(field, form, (IString)value, row);

            return CreatePlaceholder(type);
        }

        private VisualElement CreateIntField(FieldInfo field, GeneratorForm form, GeneratorHints hints, int value)
        {
            var editor = new IntegerField { value = value, isDelayed = true };
            editor.AddToClassList("field1");
            editor.style.flexGrow = 1;
            var runner = form.CreateRunner(_settings.DirtyFieldDelay, () =>
            {
                var current = editor.value;
                if (hints.TryGetRange(field.Name, out var range)) current = range.Clamp(current);
                editor.SetValueWithoutNotify(current);
                form.Write(field.Name, current);
            });
            editor.SubscribeCallbackValue<int>(_ => runner.CallAsync()).AddTo(form.Disposables);
            return editor;
        }

        // uint exists on the contract for one reason - GeneratorContext.Seed - and UI Toolkit has no
        // unsigned field, so it rides on IntegerField with a hard floor at zero.
        private VisualElement CreateUIntField(FieldInfo field, GeneratorForm form, GeneratorHints hints, uint value)
        {
            var editor = new IntegerField { value = (int)value, isDelayed = true };
            editor.AddToClassList("field1");
            editor.style.flexGrow = 1;
            var runner = form.CreateRunner(_settings.DirtyFieldDelay, () =>
            {
                var current = editor.value;
                if (hints.TryGetRange(field.Name, out var range)) current = range.Clamp(current);
                if (current < 0) current = 0;
                editor.SetValueWithoutNotify(current);
                form.Write(field.Name, (uint)current);
            });
            editor.SubscribeCallbackValue<int>(_ => runner.CallAsync()).AddTo(form.Disposables);
            return editor;
        }

        private VisualElement CreateFloatField(FieldInfo field, GeneratorForm form, GeneratorHints hints, float value)
        {
            var editor = new FloatField { value = value, isDelayed = true };
            editor.AddToClassList("field1");
            editor.style.flexGrow = 1;
            var runner = form.CreateRunner(_settings.DirtyFieldDelay, () =>
            {
                var current = editor.value;
                if (hints.TryGetRange(field.Name, out var range)) current = range.Clamp(current);
                editor.SetValueWithoutNotify(current);
                form.Write(field.Name, current);
            });
            editor.SubscribeCallbackValue<float>(_ => runner.CallAsync()).AddTo(form.Disposables);
            return editor;
        }

        // A toggle and a dropdown commit the instant they change - there is nothing to debounce,
        // unlike a text/number field the author types into character by character.
        private static VisualElement CreateToggle(FieldInfo field, GeneratorForm form, bool value)
        {
            var editor = new Toggle { value = value };
            editor.style.flexGrow = 1;
            editor.SubscribeCallbackValue<bool>(evt => form.Write(field.Name, evt.newValue))
                .AddTo(form.Disposables);
            return editor;
        }

        private VisualElement CreateTextField(FieldInfo field, GeneratorForm form, string value)
        {
            var editor = new TextField { value = value ?? string.Empty, isDelayed = true };
            editor.AddToClassList("searchfield1");
            editor.style.flexGrow = 1;
            var runner = form.CreateRunner(_settings.DirtyFieldDelay,
                () => form.Write(field.Name, editor.value));
            editor.SubscribeCallbackValue<string>(_ => runner.CallAsync()).AddTo(form.Disposables);
            return editor;
        }

        private static VisualElement CreateEnumDropdown(FieldInfo field, GeneratorForm form, Enum value)
        {
            var names = new List<string>(Enum.GetNames(field.FieldType));
            var editor = new DropdownField(names, Math.Max(names.IndexOf(value.ToString()), 0));
            editor.AddToClassList("dropdown1");
            editor.style.flexGrow = 1;
            editor.SubscribeCallbackValue<string>(evt => form.Write(field.Name, evt.newValue))
                .AddTo(form.Disposables);
            return editor;
        }

        // Vector2Value is the concrete class, not the IVector2 interface - a polymorphic editor here
        // would let the author pick RandomRect and then fail to store it, so this is plain X/Y.
        private VisualElement CreateVector2Fields(FieldInfo field, GeneratorForm form, Vector2Value value)
        {
            var container = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row } };
            var x = new FloatField("X") { value = value?.X ?? 0f, isDelayed = true };
            var y = new FloatField("Y") { value = value?.Y ?? 0f, isDelayed = true };
            x.AddToClassList("field1");
            y.AddToClassList("field1");
            x.style.flexGrow = 1;
            y.style.flexGrow = 1;
            container.Add(x);
            container.Add(y);

            var runner = form.CreateRunner(_settings.DirtyFieldDelay,
                () => form.Write(field.Name, new Vector2Value(x.value, y.value)));
            x.SubscribeCallbackValue<float>(_ => runner.CallAsync()).AddTo(form.Disposables);
            y.SubscribeCallbackValue<float>(_ => runner.CallAsync()).AddTo(form.Disposables);
            return container;
        }

        // StringValueView is built against markup rather than a VisualTreeAsset (it is the one
        // Composites/Values editor with no template of its own - see its constructor), so the
        // element names it queries have to be produced here by hand.
        private VisualElement CreateStringValueView(FieldInfo field, GeneratorForm form, IString value,
            GeneratorForm.Row row)
        {
            var container = new VisualElement { style = { flexGrow = 1 } };
            container.AddToClassList("inspector-fields");

            var type = new DropdownField { name = "inspector-text-type" };
            type.AddToClassList("dropdown1");
            container.Add(type);

            var single = new TextField { name = "inspector-text-single" };
            single.AddToClassList("searchfield1");
            container.Add(single);

            var localizedPanel = new VisualElement
            {
                name = "inspector-text-localized-panel",
                style = { flexDirection = FlexDirection.Row, alignItems = Align.Center },
            };
            var summary = new Label("No languages yet") { name = "inspector-text-localized-summary" };
            summary.AddToClassList("text1");
            summary.style.flexGrow = 1;
            var edit = new Button { name = "inspector-text-localized-edit", text = "Edit Localized Text..." };
            edit.AddToClassList("btn1");
            localizedPanel.Add(summary);
            localizedPanel.Add(edit);
            container.Add(localizedPanel);

            var view = new StringValueView(container);
            row.Attach(view);
            view.Bind(value ?? new StringValue());
            view.ValueChanged.Subscribe(picked => form.Write(field.Name, picked)).AddTo(form.Disposables);
            view.EditLocalizedRequested.Subscribe(_ =>
                _localizedEditor.Open((IString)field.GetValue(form.Parameters), picked =>
                {
                    form.Write(field.Name, picked);
                    view.Bind(picked);
                })).AddTo(form.Disposables);

            return container;
        }

        private TView Bind<TView, TValue>(TView view, TValue value, FieldInfo field, GeneratorForm form,
            GeneratorForm.Row row)
            where TView : VisualElement, IValueView<TValue>
        {
            view.style.flexGrow = 1;
            row.Attach(view);
            if (value != null) view.Bind(value);
            view.ValueChanged.Subscribe(picked => form.Write(field.Name, picked)).AddTo(form.Disposables);
            return view;
        }

        private static Button CreatePickerButton(string text, Action<Button> onClick)
        {
            Button button = null;
            button = new Button(() => onClick(button)) { text = text };
            button.AddToClassList("btn1");
            button.style.flexGrow = 1;
            return button;
        }

        private static void Assign<TValue>(FieldInfo field, GeneratorForm form, Button button, TValue picked, string text)
        {
            form.Write(field.Name, picked);
            button.text = text;
        }

        private static VisualElement CreatePlaceholder(Type type)
        {
            var placeholder = new Label($"({type.Name} is not editable here)");
            placeholder.AddToClassList("text1");
            placeholder.style.flexGrow = 1;
            placeholder.SetEnabled(false);
            return placeholder;
        }

        private static string IdLabel(int value) => value == 0 ? "None" : value.ToString();
        private static string GuidLabel(Guid value) => value == Guid.Empty ? "None" : value.ToString()[..8];
        private static string ObjectLabel(ObjectId value) => value.IsNotNull() ? value.value.ToString() : "None";
        private static string EaseLabel(EaseType value) => value.ToString();
    }

    /// <summary> One built form: the rows, their disposables, and the visibility pass that reruns
    /// after every edit (a Visible predicate reads the whole parameters object, so changing one
    /// field can show or hide another). </summary>
    public class GeneratorForm : IDisposable
    {
        private readonly IGenerator _generator;
        private readonly Action _onChanged;
        private readonly List<Row> _rows = new();
        private readonly List<IDisposable> _runners = new();

        public object Parameters { get; }
        public CompositeDisposable Disposables { get; } = new(16);

        public GeneratorForm(IGenerator generator, object parameters, Action onChanged)
        {
            _generator = generator;
            Parameters = parameters;
            _onChanged = onChanged;
        }

        internal void Add(Row row) => _rows.Add(row);

        // The debounce wrapper for typed fields. It does not commit - every write callback already
        // goes through Write, which commits once; doing it here too would re-estimate twice per
        // keystroke-batch.
        internal AsyncRunner CreateRunner(float delay, Action write)
        {
            var runner = new AsyncRunner(_ =>
            {
                write();
                return UniTask.CompletedTask;
            }, delay);
            _runners.Add(runner);
            return runner;
        }

        // Every editor writes through here rather than calling FieldInfo.SetValue itself. Two
        // reasons: one place converts what a UI control hands over (a dropdown gives a string, not
        // an enum) into what the field takes, and a caller with no UI - a test, a preset loader, a
        // future scripting surface - can drive the same path. UI Toolkit only dispatches
        // ChangeEvent when a control is attached to a panel, so an event-only write path would be
        // untestable outside a live editor by construction.

        /// <summary> Writes one parameter field and commits. The value is converted to the field's
        /// type where the UI hands over something looser; an unconvertible value is ignored rather
        /// than throwing, since it can only come from a control that does not match the field. </summary>
        public bool Write(string fieldName, object value)
        {
            foreach (var row in _rows)
            {
                if (row.Field.Name != fieldName) continue;
                if (!TryConvert(value, row.Field.FieldType, out var converted)) return false;

                row.Field.SetValue(Parameters, converted);
                Commit();
                return true;
            }
            return false;
        }

        private static bool TryConvert(object value, Type target, out object converted)
        {
            converted = value;
            if (value == null) return !target.IsValueType;
            if (target.IsInstanceOfType(value)) return true;

            if (target.IsEnum)
            {
                if (value is string name)
                {
                    if (!Enum.IsDefined(target, name)) return false;
                    converted = Enum.Parse(target, name);
                    return true;
                }
                converted = Enum.ToObject(target, value);
                return true;
            }

            try
            {
                converted = Convert.ChangeType(value, target);
                return true;
            }
            catch (Exception exception) when (exception is InvalidCastException or FormatException
                                                  or OverflowException)
            {
                return false;
            }
        }

        /// <summary> Called after any committed edit: refresh which rows are visible, then let the
        /// owner re-estimate. </summary>
        public void Commit()
        {
            RefreshVisibility();
            _onChanged?.Invoke();
        }

        public void RefreshVisibility()
        {
            foreach (var row in _rows)
            {
                var visible = _generator.Hints.IsVisible(row.Field.Name, Parameters);
                row.Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        public void Dispose()
        {
            Disposables.Dispose();
            foreach (var runner in _runners) runner.Dispose();
            _runners.Clear();
            foreach (var row in _rows) row.Dispose();
            _rows.Clear();
        }

        public class Row : IDisposable
        {
            public FieldInfo Field { get; }
            public VisualElement Root { get; }

            private IDisposable _view;

            public Row(FieldInfo field, VisualElement root)
            {
                Field = field;
                Root = root;
            }

            /// <summary> A Composites/Values editor owns disposables of its own (its subscriptions
            /// and Subjects), so the row has to dispose it - unlike a plain UI Toolkit field. </summary>
            internal void Attach(IDisposable view) => _view = view;

            public void Dispose() => _view?.Dispose();
        }
    }
}
