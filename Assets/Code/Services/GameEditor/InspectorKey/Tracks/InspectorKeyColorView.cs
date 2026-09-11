using BH.GameEditor.Composites.Fields;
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
    /// <summary>
    /// Handles the single shared "Color" foldout for BOTH object types that have a Color track -
    /// TextObject (plain Color4Key.Value: IColor) and ShapeObject (IColor4X4Key: 1/2/4 corners
    /// depending on Color4X4KeyType). Unlike every other track this can't be two separate
    /// InspectorKeyValueTrackView leaves, since both would fight over the same Foldout - only one
    /// of {TextObject, ShapeObject} is ever bound at a time anyway (a given ObjectId is only
    /// ever one concrete type), so one class owning the Foldout outright is simpler and correct.
    ///
    /// The shape (Color4X4KeyType) shown for a ShapeObject's Color key is derived purely from
    /// the bound keyframe's own GetModelType() - there's no more author-facing switch for it (the
    /// old "keyframe-type" DropdownField was removed from EditorScreen.uxml in favor of the
    /// keyframe-prev/keyframe-next navigation buttons; see InspectorKeyView).
    /// </summary>
    public class InspectorKeyColorView : IInspectorKeyTrackView
    {
        private enum Mode { None, Text, Texture }

        private readonly Foldout _foldout;
        private readonly Color4ValueView[] _colorViews;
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
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker, ILocalizedText text)
        {
            _foldout = root.Q<Foldout>("keyframe-color-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            // Two fields, not one: ShapeObject.Colors and TextObject.Colors share the wire key
            // "clr" but are separate declarations and so separate ids. Both are passed because one
            // view serves both object types, and a given ObjectId is only ever one of them - so at
            // most one of the two can ever be found, and the toggle reads "any of these".
            var overrideToggle = new Toggle { label = "Override" };
            _foldout.Add(overrideToggle);
            _overrideToggle = new OverrideToggle(editor, operationPool, gameData, overrideToggle, ModificationFields.ShapeColors, ModificationFields.TextColors);

            _colorViews = new Color4ValueView[4];
            for (var i = 0; i < 4; i++)
            {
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
            for (var i = 0; i < _colorViews.Length; i++)
                _colorViews[i].style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
        }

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
            foreach (var view in _colorViews)
                view.Dispose();
        }
    }
}
