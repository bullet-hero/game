using BH.GameEditor.Composites.Fields;
using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Keyframes;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Values;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary> The one "Color" foldout shared by TextObject (a single Color4Key) and ShapeObject
    /// (IColor4X4Key, 1/2/4 corners) - two leaves would fight over the same Foldout. A ShapeObject
    /// also picks its corner layout (Color4X4KeyType) with the "Gradient" dropdown built here in
    /// code; the layout is never derived, since a new key only copies its neighbour's. </summary>
    public class InspectorKeyColorView : IInspectorKeyTrackView
    {
        private enum Mode { None, Text, Texture }

        // The offered values, in the order the dropdown lists them - the wrapper reads the selection
        // back BY INDEX into this, never by parsing the (translated) text.
        private static readonly Color4X4KeyType[] ShapeValues = (Color4X4KeyType[])Enum.GetValues(typeof(Color4X4KeyType));

        private const string KeyShape = "editor_keyframe-color_layout";

        // One caption per shown corner, per layout, in the corner order TryGetCorner and
        // BuildShapeKeyframeFromCorners already use. A single colour needs no caption.
        private static readonly string[] HorizontalCaptions =
            { "editor_keyframe-color_left", "editor_keyframe-color_right" };
        private static readonly string[] VerticalCaptions =
            { "editor_keyframe-color_bottom", "editor_keyframe-color_top" };
        private static readonly string[] CornerCaptions =
        {
            "editor_keyframe-color_bottom-left", "editor_keyframe-color_bottom-right",
            "editor_keyframe-color_top-left", "editor_keyframe-color_top-right",
        };

        private readonly Foldout _foldout;
        private readonly DropdownField _shape;
        private readonly LocalizedEnumDropdown<Color4X4KeyType> _shapeChoices;
        private readonly Label[] _cornerLabels;
        private readonly Color4ValueView[] _colorViews;
        private readonly LocalizedBinder _binder;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly OverrideToggle _overrideToggle;
        private readonly CompositeDisposable _disposables = new(8);

        private readonly IColor4[] _cornerColors = new IColor4[4];

        private Mode _mode = Mode.None;
        private readonly List<ObjectKeyTarget> _targets = new();
        private readonly List<ObjectId> _overrideIds = new();

        private int _globalFrame;
        private EaseType _ease;
        private Color4X4KeyType _currentShape;

        public bool IsBind => _mode != Mode.None && _targets.Count > 0;

        // Null once the bound keyframes disagree - the Ease button shows a dash rather than one of
        // them, and picking still applies the choice to every one.
        public EaseType? CurrentEase { get; private set; }

        public InspectorKeyColorView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker, ILocalizedText text,
            LocalizedBinder binder)
        {
            _foldout = root.Q<Foldout>("keyframe-color-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _binder = binder;

            // Two fields, not one: ShapeObject.Colors and TextObject.Colors share the wire key
            // "clr" but are separate declarations and so separate ids. Both are passed because one
            // view serves both object types, and a given ObjectId is only ever one of them - so at
            // most one of the two can ever be found, and the toggle reads "any of these".
            var overrideToggle = new Toggle { label = "Override" };
            _foldout.Add(overrideToggle);
            _overrideToggle = new OverrideToggle(editor, operationPool, gameData, overrideToggle, ModificationFields.ShapeColors, ModificationFields.TextColors);

            _shape = new DropdownField(text.Get(KeyShape));
            _shapeChoices = new LocalizedEnumDropdown<Color4X4KeyType>(_shape, text, ShapeValues);
            binder.BindLabel(_shape, KeyShape);
            _shape.AddToClassList("dropdown1");
            _shape.style.flexGrow = 1;
            _shape.style.width = new StyleLength(new Length(100f, LengthUnit.Percent));
            _shape.style.display = DisplayStyle.None; // shape mode only, see BindShape
            _foldout.Add(_shape);
            _shapeChoices.Register().AddTo(_disposables);
            _shape.SubscribeCallbackValue(OnShapeChanged).AddTo(_disposables);

            _cornerLabels = new Label[4];
            _colorViews = new Color4ValueView[4];
            for (var i = 0; i < 4; i++)
            {
                var label = new Label();
                label.AddToClassList("text1");
                label.style.display = DisplayStyle.None;
                _cornerLabels[i] = label;
                _foldout.Add(label);

                var view = new Color4ValueView(settings.Templates.Color4ValueView, settings.Templates.ColorWheelView, themeRefPicker, text);
                view.style.flexGrow = 1; // stretch to the Foldout's full width (VisualElements don't grow by default)
                _colorViews[i] = view;
                _foldout.Add(view);

                var cornerIndex = i;
                view.ValueChanged.Subscribe(value => OnColorChanged(cornerIndex, value)).AddTo(_disposables);
            }
        }

        // One KeyTrack.Color serves both TextObject and ShapeObject, so a selection can straddle the
        // two - and their keyframes are different types edited through different operations. The
        // representative decides the mode and the rest of that mode's targets come along; targets of
        // the OTHER kind are dropped rather than silently edited through the wrong operation.
        public void Bind(IReadOnlyList<ObjectKeyTarget> targets)
        {
            _targets.Clear();
            if (targets == null || targets.Count == 0)
            {
                Unbind();
                return;
            }

            var shapeMode = targets[0].Object is ShapeObject;
            for (var i = 0; i < targets.Count; i++)
            {
                if (targets[i].Object is ShapeObject != shapeMode) continue;
                if (Keyframe(targets[i]) == null) continue; // the selection outlived this keyframe - skip it, never abort
                _targets.Add(targets[i]);
            }
            if (_targets.Count == 0)
            {
                Unbind();
                return;
            }

            _mode = shapeMode ? Mode.Texture : Mode.Text;
            if (shapeMode) BindShape();
            else BindText();

            _overrideIds.Clear();
            for (var i = 0; i < _targets.Count; i++) _overrideIds.Add(_targets[i].ObjectId);
            _overrideToggle.Refresh(_overrideIds);
        }

        private void BindText()
        {
            var keyframe = (Color4Key)Keyframe(_targets[0]);
            // ThemeKeyframe.Frame is always GLOBAL (Theme is a level-wide GameEvents track, not
            // per-object) - this track's own frame is LOCAL to the object, so it must be converted
            // before any bound Color4ValueView can resolve/pick a ThemeRef (see IThemeRefAware).
            _globalFrame = _targets[0].Object.Span.ToGlobalFrame(_targets[0].Frame);
            _ease = keyframe.Ease;
            RefreshCommonEase();

            _foldout.style.display = DisplayStyle.Flex;
            _shape.style.display = DisplayStyle.None;
            ShowCorners(1);
            _cornerColors[0] = keyframe.Value;
            _colorViews[0].SetGlobalFrame(_globalFrame);
            _colorViews[0].Bind(keyframe.Value);
            _colorViews[0].SetMixed(CornerMixedMask(0));
        }
        private void BindShape()
        {
            var keyframe = (IColor4X4Key)Keyframe(_targets[0]);
            _globalFrame = _targets[0].Object.Span.ToGlobalFrame(_targets[0].Frame);
            _ease = keyframe.Ease;
            RefreshCommonEase();
            _currentShape = keyframe.GetModelType();

            // Value first, flag second, and the flag cleared when the targets agree - see MixedValueUI.
            var mixed = false;
            for (var i = 1; i < _targets.Count && !mixed; i++)
                mixed = Keyframe(_targets[i]) is IColor4X4Key other && other.GetModelType() != _currentShape;
            _shapeChoices.SetValueWithoutNotify(_currentShape);
            _shape.showMixedValue = mixed;
            _shape.style.display = DisplayStyle.Flex;

            _foldout.style.display = DisplayStyle.Flex;
            ApplyShape(keyframe);
        }
        public void Unbind()
        {
            _mode = Mode.None;
            _targets.Clear();
            CurrentEase = null;

            foreach (var view in _colorViews)
                view.Unbind();
            _shape.style.display = DisplayStyle.None;
            _foldout.style.display = DisplayStyle.None;
        }

        // ==================== Multi-target plumbing ====================

        // The two owner kinds keep different keyframe types on the same KeyTrack, so the lookup is
        // written once over IKeyframe rather than twice over two concrete lists.
        private static IKeyframe Keyframe(ObjectKeyTarget target)
        {
            if (target.Object is ShapeObject shape)
                return Find(shape.Colors, target.Frame);
            return Find(((TextObject)target.Object).Colors, target.Frame);

            static IKeyframe Find<TKeyframe>(List<TKeyframe> list, int frame) where TKeyframe : IKeyframe
            {
                var index = FindIndexByFrame(list, frame);
                return index < 0 ? null : list[index];
            }
        }

        private void RefreshCommonEase()
        {
            EaseType? common = null;
            for (var i = 0; i < _targets.Count; i++)
            {
                var keyframe = Keyframe(_targets[i]);
                if (keyframe == null) continue;
                if (common == null) common = keyframe.Ease;
                else if (common.Value != keyframe.Ease) { CurrentEase = null; return; }
            }
            CurrentEase = common;
        }

        // A corner is mixed when the bound keyframes hold different colours THERE - the other
        // corners keep showing their own shared value, which is the whole point of a per-control
        // marker rather than one flag for the foldout.
        private ValueMixedMask CornerMixedMask(int corner)
        {
            IColor4 first = null;
            for (var i = 0; i < _targets.Count; i++)
            {
                if (!TryGetCorner(Keyframe(_targets[i]), corner, out var value)) continue;
                if (first == null) first = value;
                else if (!Equals(first, value)) return ValueMixedMask.All;
            }
            return ValueMixedMask.None;
        }
        private static bool TryGetCorner(IKeyframe keyframe, int corner, out IColor4 value)
        {
            value = null;
            switch (keyframe)
            {
                case Color4Key single:
                    if (corner != 0) return false;
                    value = single.Value;
                    return true;
                case ColorHorizontalKey horizontal:
                    value = corner == 0 ? horizontal.Color4Left : corner == 1 ? horizontal.Color4Right : null;
                    return value != null;
                case ColorVerticalKey vertical:
                    value = corner == 0 ? vertical.Color4Bottom : corner == 1 ? vertical.Color4Top : null;
                    return value != null;
                case Color4X4Key bari:
                    value = corner switch
                    {
                        0 => bari.Color4BL, 1 => bari.Color4BR, 2 => bari.Color4TL, 3 => bari.Color4TR, _ => null,
                    };
                    return value != null;
                default: return false;
            }
        }

        private void ApplyShape(IColor4X4Key keyframe)
        {
            switch (_currentShape)
            {
                case Color4X4KeyType.Value:
                {
                    var value = (Color4Key)keyframe;
                    ShowCorners(1);
                    Bind(0, value.Value);
                    break;
                }
                case Color4X4KeyType.Horizontal:
                {
                    var horizontal = (ColorHorizontalKey)keyframe;
                    ShowCorners(2);
                    Bind(0, horizontal.Color4Left);
                    Bind(1, horizontal.Color4Right);
                    break;
                }
                case Color4X4KeyType.Vertical:
                {
                    var vertical = (ColorVerticalKey)keyframe;
                    ShowCorners(2);
                    Bind(0, vertical.Color4Bottom);
                    Bind(1, vertical.Color4Top);
                    break;
                }
                case Color4X4KeyType.BariCentrical:
                {
                    var bariCentric = (Color4X4Key)keyframe;
                    ShowCorners(4);
                    Bind(0, bariCentric.Color4BL);
                    Bind(1, bariCentric.Color4BR);
                    Bind(2, bariCentric.Color4TL);
                    Bind(3, bariCentric.Color4TR);
                    break;
                }
            }

            void Bind(int corner, IColor4 value)
            {
                _cornerColors[corner] = value;
                _colorViews[corner].SetGlobalFrame(_globalFrame);
                _colorViews[corner].Bind(value);
                _colorViews[corner].SetMixed(CornerMixedMask(corner));
            }
        }
        private void ShowCorners(int count)
        {
            var captions = count switch
            {
                2 => _currentShape == Color4X4KeyType.Vertical ? VerticalCaptions : HorizontalCaptions,
                4 => CornerCaptions,
                _ => null,
            };
            for (var i = 0; i < _colorViews.Length; i++)
            {
                var shown = i < count;
                _colorViews[i].style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

                // A hidden corner forgets its colour, so a layout switch seeds it afresh from the
                // first corner instead of resurrecting whatever another keyframe left there.
                if (!shown) _cornerColors[i] = null;

                var label = _cornerLabels[i];
                _binder.Unbind(label);
                if (shown && captions != null)
                {
                    _binder.BindText(label, captions[i]);
                    label.style.display = DisplayStyle.Flex;
                }
                else label.style.display = DisplayStyle.None;
            }
        }

        // A layout switch keeps the corners that stay visible and seeds each new one from the first,
        // so a fresh gradient starts flat. Applied to every bound keyframe, like any colour edit.
        private void OnShapeChanged(ChangeEvent<string> evt)
        {
            if (!IsBind || _mode != Mode.Texture) return;

            _currentShape = _shapeChoices.Value.Value;
            var seed = _cornerColors[0] ?? Color4Value.white;
            var count = CornerCount(_currentShape);
            for (var i = 0; i < count; i++)
                _cornerColors[i] ??= seed.Copy();

            using (var group = _editor.BeginGroup(_operationPool, _gameData))
            {
                AddEdits(group);
                group.Commit();
            }

            // Re-read rather than trust the edit: a locked editor refuses it, and the dropdown has
            // to fall back to the layout the keyframe really holds.
            BindShape();
        }

        private static int CornerCount(Color4X4KeyType shape) => shape switch
        {
            Color4X4KeyType.Horizontal or Color4X4KeyType.Vertical => 2,
            Color4X4KeyType.BariCentrical => 4,
            _ => 1,
        };

        public void AddSetEase(GroupBuilder builder, EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;
            CurrentEase = ease;
            AddEdits(builder);
        }

        private void OnColorChanged(int cornerIndex, IColor4 value)
        {
            _cornerColors[cornerIndex] = value;
            if (!IsBind) return;

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            AddEdits(group);
            group.Commit();
        }

        // The corner colours the author sees are written to every bound keyframe as an ABSOLUTE
        // value, and the SHAPE follows the representative too: applying a 4-corner gradient to a
        // selection that held single-colour keys is a legitimate "make them all this" edit, not an
        // error. Only the Frame is taken from each target, because a keyframe carries its own.
        private void AddEdits(GroupBuilder builder)
        {
            if (_mode == Mode.Text)
            {
                KeyTrackMultiEdit.AddObjectEdits(builder, typeof(OpKeyTextColorValue), _targets,
                    target => new Color4Key(_cornerColors[0], target.Frame, _ease));
                return;
            }
            KeyTrackMultiEdit.AddObjectEdits(builder, typeof(OpKeyShapeColorValue), _targets,
                target => (IKeyframe)BuildShapeKeyframeFromCorners(target.Frame));
        }

        private IColor4X4Key BuildShapeKeyframeFromCorners(int frame) => _currentShape switch
        {
            Color4X4KeyType.Value => new Color4Key(_cornerColors[0], frame, _ease),
            Color4X4KeyType.Horizontal => new ColorHorizontalKey(_cornerColors[0], _cornerColors[1], frame, _ease),
            Color4X4KeyType.Vertical => new ColorVerticalKey(_cornerColors[0], _cornerColors[1], frame, _ease),
            Color4X4KeyType.BariCentrical => new Color4X4Key(_cornerColors[0], _cornerColors[1], _cornerColors[2], _cornerColors[3], frame, _ease),
            _ => new Color4Key(_cornerColors[0], frame, _ease),
        };

        private static int FindIndexByFrame<TKeyframe>(List<TKeyframe> list, int frame) where TKeyframe : IKeyframe
        {
            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _shapeChoices.Dispose();
            foreach (var view in _colorViews)
                view.Dispose();
        }
    }
}
