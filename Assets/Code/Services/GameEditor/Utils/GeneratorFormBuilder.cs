using System;
using BH.Core.Services;
using BH.Core;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Composites;
using BH.SDK.Generators;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using BH.Shared.Localization;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Reflection;
using UniRx;
using UnityEngine.UIElements;
using UnityEngine;
using BH.Services.Shared.Elements;
using BH.Services.Shared.Search.Models;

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
    // Rows are then GROUPED by Hints.SectionOf, sections in the order they first appear in Order
    // (Main before Additional for every shipped generator), and each group gets a header row. A
    // form with a single section gets no header - one header over everything is noise, and it keeps
    // a parameterless/unsectioned generator's form exactly as flat as it was.
    //
    // An unrecognised field type produces a disabled placeholder row instead of throwing. A
    // generator with one odd field must still be usable through its other fields.

    /// <summary> Builds a live editing form for a generator's parameters object. </summary>
    public class GeneratorFormBuilder
    {
        /// <summary>Captions of the Main section - see SectionClass.</summary>
        public const string MainUssClassName = "gen-section--main";

        /// <summary>Captions of the Additional section, and of anything unassigned.</summary>
        public const string AdditionalUssClassName = "gen-section--additional";

        /// <summary>On the section header alone, so it can take the saturated end of its own hue.</summary>
        public const string HeaderUssClassName = "gen-section__header";

        private readonly EditorSettings _settings;
        private readonly RegistryManager _registryManager;
        private readonly GameResources _gameResources;
        private readonly GameData _gameData;
        private readonly IThemeRefPicker _themeRefPicker;
        private readonly SearchPickerView _picker;
        private readonly ReferenceNameService _names;
        private readonly StringLocalizedEditorView _localizedEditor;
        private readonly ILocalizedText _loc;

        public GeneratorFormBuilder(EditorSettings settings, RegistryManager registryManager,
            GameResources gameResources, GameData gameData, IThemeRefPicker themeRefPicker,
            SearchPickerView picker, ReferenceNameService names,
            StringLocalizedEditorView localizedEditor, ILocalizedText loc)
        {
            _loc = loc;
            _settings = settings;
            _registryManager = registryManager;
            _gameResources = gameResources;
            _gameData = gameData;
            _themeRefPicker = themeRefPicker;
            _picker = picker;
            _names = names;
            _localizedEditor = localizedEditor;
        }

        /// <summary> Fills container with one row per visible parameter field. onChanged fires after
        /// any committed edit - the caller re-estimates cost off it. </summary>
        public GeneratorForm Build(IGenerator generator, object parameters, VisualElement container,
            Action onChanged = null)
        {
            var form = new GeneratorForm(generator, parameters, onChanged);
            container.Clear();

            var sections = GroupBySection(generator);
            foreach (var section in sections)
            {
                if (sections.Count > 1)
                {
                    var header = CreateHeader(section.Key);
                    container.Add(header);
                    form.AddHeader(section.Key, header);
                }

                foreach (var field in section.Value)
                {
                    var row = CreateRow(generator, field, form, section.Key);
                    container.Add(row.Root);
                    form.Add(row);
                }
            }

            form.RefreshVisibility();
            return form;
        }

        // Section buckets in first-appearance order, each holding its fields in Order order. Both
        // orders come from the same list, so a section header can never end up above a field that
        // Order puts somewhere else entirely.
        private static List<KeyValuePair<string, List<FieldInfo>>> GroupBySection(IGenerator generator)
        {
            var sections = new List<KeyValuePair<string, List<FieldInfo>>>();
            var byKey = new Dictionary<string, List<FieldInfo>>();

            foreach (var field in OrderFields(generator))
            {
                var key = generator.Hints.SectionOf(field.Name);
                if (!byKey.TryGetValue(key, out var fields))
                {
                    fields = new List<FieldInfo>();
                    byKey[key] = fields;
                    sections.Add(new KeyValuePair<string, List<FieldInfo>>(key, fields));
                }

                fields.Add(field);
            }

            return sections;
        }

        // The header is a ROW rather than a bare label so the section's own hint can sit on it. The
        // element AddHeader is handed stays this row, which is what the form shows and hides - a
        // section whose fields are all hidden must take its hint with it.
        private VisualElement CreateHeader(string sectionKey)
        {
            var header = new Label(GeneratorTextService.SectionLabel(sectionKey, _loc));
            header.AddToClassList("text1");
            header.AddToClassList(SectionClass(sectionKey));
            header.AddToClassList(HeaderUssClassName);
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.flexGrow = 1;

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 8;
            row.Add(header);
            row.Add(new HintTooltipButton { HintKey = GeneratorTextService.SectionHintKey(sectionKey) });
            return row;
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

        private GeneratorForm.Row CreateRow(IGenerator generator, FieldInfo field, GeneratorForm form,
            string sectionKey)
        {
            var root = new VisualElement { style = { flexGrow = 1 } };
            root.AddToClassList("inspector-fields");

            var label = new Label(BuildLabel(generator, field));
            label.AddToClassList("text1");
            label.AddToClassList(SectionClass(sectionKey));
            root.Add(label);

            var row = new GeneratorForm.Row(field, root, sectionKey);
            var editor = CreateEditor(generator, field, form, row);

            // Only the editor is disabled, never the row: the label has to stay readable, since the
            // whole point of a read-only field is being read (the level's current framerate beside
            // the one being typed). Hidden would be the other hint - Visible - and means the opposite.
            if (generator.Hints.IsReadOnly(field.Name)) editor.SetEnabled(false);

            root.Add(editor);
            return row;
        }

        // COLOUR IS THE ONLY THING SEPARATING THE TWO GROUPS, and it had to become something: a
        // generator's form is a column of caption-over-editor pairs, a dozen of them, and two bold
        // headers in the middle of it were the whole of the structure - so the block read as one
        // list and the author had to count rows back to the last header to know which half they were
        // in. Every caption now carries its section's hue, header included, so the group is readable
        // from any row in it.
        //
        // THE CLASS IS ON THE LABEL, NOT ON A WRAPPER, and the section is the class rather than an
        // inline colour, so the palette stays in EditorStyle.uss with the rest of the screen's.
        // A section this table does not know falls back to Additional's, which is exactly where
        // GeneratorHints.SectionOf puts a field nobody assigned (GeneratorSections.Default).

        /// <summary> The USS class one section's captions wear. </summary>
        private static string SectionClass(string sectionKey)
            => sectionKey == GeneratorSections.Main ? MainUssClassName : AdditionalUssClassName;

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
                    _picker.Open(SearchPickerRequest.For(SearchDomain.Ease,
                        SearchPayload.FromInt((int)(EaseType)field.GetValue(form.Parameters)),
                        payload =>
                        {
                            var picked = (EaseType)payload.Int;
                            form.Write(field.Name, picked);
                            button.text = EaseLabel(picked);
                        })));

            if (type == typeof(int)) return CreateIntField(field, form, hints, (int)value);
            if (type == typeof(uint)) return CreateUIntField(field, form, hints, (uint)value);
            if (type == typeof(float)) return CreateFloatField(field, form, hints, (float)value);
            if (type == typeof(bool)) return CreateToggle(field, form, (bool)value);
            if (type == typeof(string)) return CreateTextField(field, form, (string)value);
            if (type.IsEnum) return CreateEnumDropdown(field, form, (Enum)value);

            if (type == typeof(Vector2Value)) return CreateVector2Fields(field, form, (Vector2Value)value);

            if (type == typeof(TextureResourceId))
                return CreateTextureEditor(field, form, (TextureResourceId)value);

            if (type == typeof(FontResourceId))
                return CreatePickerButton(Label((FontResourceId)value), button =>
                    _picker.Open(SearchPickerRequest.For(SearchDomain.Font,
                        SearchPayload.Of((FontResourceId)field.GetValue(form.Parameters)),
                        payload =>
                        {
                            var picked = payload.AsFontResourceId();
                            Assign(field, form, button, picked, Label(picked));
                        })));

            // Null is offered here but not in the Inspector's audio picker: a generator's clip
            // parameter is optional (an ExternalAnalysis generator handed nothing produces nothing),
            // while a LevelTrack's own AudioResourceId must reference something.
            if (type == typeof(AudioResourceId))
                return CreatePickerButton(Label((AudioResourceId)value), button =>
                    _picker.Open(SearchPickerRequest.For(SearchDomain.Audio,
                        SearchPayload.Of((AudioResourceId)field.GetValue(form.Parameters)),
                        payload =>
                        {
                            var picked = payload.AsAudioResourceId();
                            Assign(field, form, button, picked, Label(picked));
                        },
                        extraOptions: new[]
                        {
                            new SearchFixedOption("editor_search-option_none", SearchPayload.Of(AudioResourceId.Null),
                                !((AudioResourceId)field.GetValue(form.Parameters)).IsValid(),
                                "editor_search-option_no-clip"),
                        })));

            if (type == typeof(PrefabId))
                return CreatePickerButton(Label((PrefabId)value), button =>
                    _picker.Open(SearchPickerRequest.For(SearchDomain.Prefab,
                        SearchPayload.Of((PrefabId)field.GetValue(form.Parameters)),
                        payload =>
                        {
                            var picked = payload.AsPrefabId();
                            Assign(field, form, button, picked, Label(picked));
                        })));

            if (type == typeof(ThemeId))
                return CreatePickerButton(Label((ThemeId)value), button =>
                    _picker.Open(SearchPickerRequest.For(SearchDomain.Theme,
                        SearchPayload.Of((ThemeId)field.GetValue(form.Parameters)),
                        payload =>
                        {
                            var picked = payload.AsThemeId();
                            Assign(field, form, button, picked, Label(picked));
                        }, offerLibrary: false)));

            if (type == typeof(EffectId))
                return CreatePickerButton(Label((EffectId)value), button =>
                    _picker.Open(SearchPickerRequest.For(SearchDomain.Effect,
                        SearchPayload.Of((EffectId)field.GetValue(form.Parameters)),
                        payload =>
                        {
                            var picked = payload.AsEffectId();
                            Assign(field, form, button, picked, Label(picked));
                        }, offerLibrary: false)));

            if (type == typeof(ShapeId))
                return CreateColliderEditor(field, form, (ShapeId)value);

            if (type == typeof(ObjectId))
                return CreatePickerButton(Label((ObjectId)value), button =>
                    _picker.Open(SearchPickerRequest.For(SearchDomain.Object,
                        SearchPayload.Of((ObjectId)field.GetValue(form.Parameters)),
                        payload =>
                        {
                            var picked = payload.AsObjectId();
                            Assign(field, form, button, picked, Label(picked));
                        },
                        _loc.Get("editor_picker_select-object"))));

            // The SDK's polymorphic value interfaces already have full editors - reuse them rather
            // than flattening a themeable color or a random-range float down to a plain number.
            if (typeof(IInt).IsAssignableFrom(type))
                return Bind(
                    new IntValueView(_settings.Templates.IntValueView,
                        _gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _loc,
                        ValueRange.Unbounded, field.Name),
                    (IInt)value, field, form, row);
            if (typeof(IFloat).IsAssignableFrom(type))
                return Bind(
                    new FloatValueView(_settings.Templates.FloatValueView,
                        _gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _loc,
                        ValueRange.Unbounded, field.Name),
                    (IFloat)value, field, form, row);
            if (typeof(IVector2).IsAssignableFrom(type))
                return Bind(
                    new Vector2ValueView(_settings.Templates.Vector2ValueView,
                        _gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _loc,
                        ValueRange.Unbounded, field.Name),
                    (IVector2)value, field, form, row);
            if (typeof(IVector3).IsAssignableFrom(type))
                return Bind(
                    new Vector3ValueView(_settings.Templates.Vector3ValueView,
                        _gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _loc,
                        ValueRange.Unbounded, field.Name),
                    (IVector3)value, field, form, row);
            if (typeof(IVector4).IsAssignableFrom(type))
                return Bind(
                    new Vector4ValueView(_settings.Templates.Vector4ValueView,
                        _gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _loc,
                        ValueRange.Unbounded, field.Name),
                    (IVector4)value, field, form, row);
            if (typeof(IColor4).IsAssignableFrom(type))
                return Bind(new Color4ValueView(_settings.Templates.Color4ValueView, _settings.Templates.ColorWheelView,
                    _themeRefPicker, _loc), (IColor4)value, field, form, row);
            if (typeof(IColor3).IsAssignableFrom(type))
                return Bind(new Color3ValueView(_settings.Templates.Color3ValueView, _settings.Templates.ColorWheelView,
                    _themeRefPicker, _loc), (IColor3)value, field, form, row);
            if (typeof(IString).IsAssignableFrom(type))
                return CreateStringValueView(field, form, (IString)value, row);

            return CreatePlaceholder(type);
        }

        private VisualElement CreateIntField(FieldInfo field, GeneratorForm form, GeneratorHints hints, int value)
        {
            var editor = new IntegerField { value = value, isDelayed = true };
            editor.AddToClassList("field1");
            editor.style.flexGrow = 1;
            var runner = form.CreateRunner(_gameData.Settings.GameEditor.Interface.DirtyFieldDelay, () =>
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
            var runner = form.CreateRunner(_gameData.Settings.GameEditor.Interface.DirtyFieldDelay, () =>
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
            var runner = form.CreateRunner(_gameData.Settings.GameEditor.Interface.DirtyFieldDelay, () =>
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
            var runner = form.CreateRunner(_gameData.Settings.GameEditor.Interface.DirtyFieldDelay,
                () => form.Write(field.Name, editor.value));
            editor.SubscribeCallbackValue<string>(_ => runner.CallAsync()).AddTo(form.Disposables);
            return editor;
        }

        private static VisualElement CreateEnumDropdown(FieldInfo field, GeneratorForm form, Enum value)
        {
            var names = new List<string>(Enum.GetNames(field.FieldType));
            var editor = new DropdownField(names, Math.Max(names.IndexOf(value.ToString()), 0));
            editor.AddToClassList("dropdown1");
            StretchDropdown(editor);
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

            var runner = form.CreateRunner(_gameData.Settings.GameEditor.Interface.DirtyFieldDelay,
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
            StretchDropdown(type);
            container.Add(type);

            var single = new TextField { name = "inspector-text-single" };
            single.AddToClassList("searchfield1");
            container.Add(single);

            var localizedPanel = new VisualElement
            {
                name = "inspector-text-localized-panel",
                style = { flexDirection = FlexDirection.Row, alignItems = Align.Center },
            };
            var summary = new Label(_loc.Get("editor_generators_no-languages"))
                { name = "inspector-text-localized-summary" };
            summary.AddToClassList("text1");
            summary.style.flexGrow = 1;
            var edit = new Button
            {
                name = "inspector-text-localized-edit",
                text = _loc.Get("editor_generators_localized-edit"),
            };
            edit.AddToClassList("btn1");
            localizedPanel.Add(summary);
            localizedPanel.Add(edit);
            container.Add(localizedPanel);

            var view = new StringValueView(container, _loc);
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

        // Texture and collider are the two ids nobody can read as a number: the same picker button
        // the other ids get, plus the preview the Inspector already shows next to them
        // (InspectorShapeView) - a picked shape has to be recognisable without opening the picker
        // again. Everything here degrades to the bare button when the registries aren't available,
        // which is what makes the builder constructible in an EditMode test.
        private VisualElement CreateTextureEditor(FieldInfo field, GeneratorForm form, TextureResourceId value)
        {
            var container = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row } };

            var preview = new Image { scaleMode = ScaleMode.ScaleToFit };
            preview.AddToClassList("img1");
            preview.style.width = PreviewSize;
            preview.style.height = PreviewSize;
            preview.style.marginRight = 4;
            container.Add(preview);

            var button = CreatePickerButton(Label(value), picker =>
                _picker.Open(SearchPickerRequest.For(SearchDomain.Texture,
                    SearchPayload.Of((TextureResourceId)field.GetValue(form.Parameters)),
                    payload =>
                    {
                        var picked = payload.AsTextureResourceId();
                        Assign(field, form, picker, picked, Label(picked));
                        ApplyTexturePreview(preview, picked);
                    })));
            container.Add(button);

            ApplyTexturePreview(preview, value);
            return container;
        }

        // Same two-step assignment as InspectorShapeView: every game-defined texture shares one
        // atlas Texture and differs only by uv, so re-assigning the identical reference doesn't
        // reliably repaint - clearing it first forces a real change.
        private void ApplyTexturePreview(Image preview, TextureResourceId id)
        {
            if (_registryManager != null && _registryManager.Textures.Indexes.TryGetValue(id, out var entry))
            {
                var uv = entry.UV;
                preview.image = null;
                preview.image = entry.Texture;
                preview.uv = new Rect(uv.z, uv.w, uv.x, uv.y);
                return;
            }

            preview.image = null;
        }

        private VisualElement CreateColliderEditor(FieldInfo field, GeneratorForm form, ShapeId value)
        {
            var container = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row } };

            var preview = new ShapePreviewCanvas(_settings);
            preview.style.width = PreviewSize;
            preview.style.height = PreviewSize;
            preview.style.marginRight = 4;
            container.Add(preview);

            // Null is a real choice for a spawned object - decoration, drawn but never collided with.
            var button = CreatePickerButton(Label(value), picker =>
                _picker.Open(SearchPickerRequest.For(SearchDomain.Shape,
                    SearchPayload.Of((ShapeId)field.GetValue(form.Parameters)),
                    payload =>
                    {
                        var picked = payload.AsShapeId();
                        Assign(field, form, picker, picked, Label(picked));
                        ApplyColliderPreview(preview, picked);
                    },
                    _loc.Get("editor_picker_select-collider"),
                    new[]
                    {
                        new SearchFixedOption("editor_search-option_none", SearchPayload.Of(ShapeId.Null),
                            !((ShapeId)field.GetValue(form.Parameters)).IsEnabled(),
                            "editor_search-option_no-collider"),
                    }, offerLibrary: false)));
            container.Add(button);

            ApplyColliderPreview(preview, value);
            return container;
        }

        private void ApplyColliderPreview(ShapePreviewCanvas preview, ShapeId id)
        {
            if (_gameResources == null || _gameData == null) return;
            preview.SetTriangles(ShapePreviewUtils.GetTriangles(_gameResources, _gameData, id));
        }

        // Every picked reference is shown by NAME, with its id only where nothing names it - the same
        // rule the Inspector's own rows follow, and the same resolver behind both
        // (ReferenceNameService). The service is allowed to be absent, which is what makes this
        // builder constructible without registries in an EditMode test; the id fallbacks below are
        // what it would have produced anyway.
        private string Label(TextureResourceId id) => _names?.Name(id) ?? IdLabel(id.value);
        private string Label(FontResourceId id) => _names?.Name(id) ?? IdLabel(id.value);
        private string Label(AudioResourceId id) => _names?.Name(id) ?? IdLabel(id.value);
        private string Label(ShapeId id) => _names?.Name(id) ?? GuidLabel(id.value);
        private string Label(ThemeId id) => _names?.Name(id) ?? GuidLabel(id.value);
        private string Label(EffectId id) => _names?.Name(id) ?? GuidLabel(id.value);
        private string Label(PrefabId id) => _names?.Name(id) ?? GuidLabel(id.value);
        private string Label(ObjectId id) => _names?.Name(id) ?? ObjectLabel(id);

        private static Button CreatePickerButton(string text, Action<Button> onClick)
        {
            Button button = null;
            button = new Button(() => onClick(button)) { text = text };
            button.AddToClassList("btn1");
            button.style.flexGrow = 1;
            return button;
        }

        private static void Assign<TValue>(FieldInfo field, GeneratorForm form, Button button, TValue picked,
            string text)
        {
            form.Write(field.Name, picked);
            button.text = text;
        }

        // The TYPE NAME is the point of this line - it names the parameter shape nothing here can
        // draw yet, which is a developer-facing fact even though a player can read it.
        private VisualElement CreatePlaceholder(Type type)
        {
            var placeholder = new Label(_loc.Get("editor_generators_not-editable", type.Name));
            placeholder.AddToClassList("text1");
            placeholder.style.flexGrow = 1;
            placeholder.SetEnabled(false);
            return placeholder;
        }

        private const int PreviewSize = 40;

        // .dropdown1 (shared Style.uss) sets `align-self: center` plus an 8px margin, so a dropdown
        // shrink-wraps its current text instead of filling its row - the reason every hand-written
        // dropdown in the project's UXML overrides `width: 100%; margin: 0`. A code-built one has to
        // do the same, or it comes out narrow and clipped no matter what the row does.
        private static void StretchDropdown(DropdownField dropdown)
        {
            dropdown.style.alignSelf = Align.Stretch;
            dropdown.style.width = Length.Percent(100);
            dropdown.style.flexGrow = 1;
            dropdown.style.marginTop = 0;
            dropdown.style.marginRight = 0;
            dropdown.style.marginBottom = 0;
            dropdown.style.marginLeft = 0;
            dropdown.style.paddingTop = 4;
            dropdown.style.paddingRight = 4;
            dropdown.style.paddingBottom = 4;
            dropdown.style.paddingLeft = 4;
        }

        private static string IdLabel(int value) => value == 0 ? "None" : value.ToString();

        // The whole Guid, not a prefix of it. A truncated one reads as a complete value cut off at
        // the first dash, and two shapes can share those eight characters - if an id has to be shown
        // raw at all (no name resolver for this kind yet), it is shown in full.
        private static string GuidLabel(Guid value) => value == Guid.Empty ? "None" : value.ToString();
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
        private readonly List<(string Section, VisualElement Element)> _headers = new();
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
        internal void AddHeader(string section, VisualElement element) => _headers.Add((section, element));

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

                row.Field.SetValue(Parameters, Clamp(fieldName, converted));
                Commit();
                return true;
            }

            return false;
        }

        // Clamping lives here, at the one write path, rather than in each editor: the plain number
        // fields could clamp themselves (and do, so the control also SHOWS the clamp), but a
        // Composites/Values editor hands over a whole IFloat/IVector2 and has no idea what the
        // generator considers legal. Without this, typing 1e9 into a Size field produces objects the
        // format's own rules reject - and the control would keep showing the number it wrote.
        //
        // Only the literal Value variants are clamped. A RandomMinMax/RandomRect carries bounds of
        // its own, and rewriting an author's random range into a clamp is a different (and worse)
        // behaviour than refusing the one number they typed.
        private object Clamp(string fieldName, object value)
        {
            if (!_generator.Hints.TryGetRange(fieldName, out var range)) return value;

            return value switch
            {
                int number => range.Clamp(number),
                uint number => (uint)Math.Max(0, range.Clamp((int)number)),
                float number => range.Clamp(number),
                FloatValue single => new FloatValue(range.Clamp(single.Value)),
                Vector2Value point => new Vector2Value(range.Clamp(point.X), range.Clamp(point.Y)),
                Vector3Value point => new Vector3Value(range.Clamp(point.X), range.Clamp(point.Y),
                    range.Clamp(point.Z)),
                _ => value,
            };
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

        // A section whose every field is currently hidden hides its header too - gen_beat_flash's
        // only external input lives in one section, and a lone "Additional" heading over nothing is
        // worse than no heading.
        public void RefreshVisibility()
        {
            foreach (var row in _rows)
            {
                var visible = _generator.Hints.IsVisible(row.Field.Name, Parameters);
                row.Root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }

            foreach (var (section, element) in _headers)
                element.style.display = HasVisibleRow(section) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private bool HasVisibleRow(string section)
        {
            foreach (var row in _rows)
            {
                if (row.Section != section) continue;
                if (_generator.Hints.IsVisible(row.Field.Name, Parameters)) return true;
            }

            return false;
        }

        public void Dispose()
        {
            Disposables.Dispose();
            foreach (var runner in _runners) runner.Dispose();
            _runners.Clear();
            foreach (var row in _rows) row.Dispose();
            _rows.Clear();
            _headers.Clear();
        }

        public class Row : IDisposable
        {
            public FieldInfo Field { get; }
            public VisualElement Root { get; }
            public string Section { get; }

            private IDisposable _view;

            public Row(FieldInfo field, VisualElement root, string section)
            {
                Field = field;
                Root = root;
                Section = section;
            }

            /// <summary> A Composites/Values editor owns disposables of its own (its subscriptions
            /// and Subjects), so the row has to dispose it - unlike a plain UI Toolkit field. </summary>
            internal void Attach(IDisposable view) => _view = view;

            public void Dispose() => _view?.Dispose();
        }
    }
}