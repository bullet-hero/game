using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Keyframes;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Values;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorKey.Tracks
{
    /// <summary>
    /// Handles the single shared "Color" foldout for BOTH object types that have a Color track -
    /// TextObject (plain Color4Key.Value: IColor) and TextureObject (IColor4X4Key: 1/2/4 corners
    /// depending on Color4X4KeyType). Unlike every other track this can't be two separate
    /// InspectorKeyValueTrackView leaves, since both would fight over the same Foldout - only one
    /// of {TextObject, TextureObject} is ever bound at a time anyway (a given ObjectId is only
    /// ever one concrete type), so one class owning the Foldout outright is simpler and correct.
    ///
    /// Also owns the top-level "keyframe-type" DropdownField (Color4X4KeyType switch) - it lives
    /// outside the foldout in EditorScreen.uxml, so it's queried from the same tab root and shown
    /// only while a TextureObject's Color key is bound.
    /// </summary>
    public class InspectorKeyColorView : IInspectorKeyTrackView
    {
        private static readonly List<string> ShapeChoices = new()
        {
            nameof(Color4X4KeyType.Value), nameof(Color4X4KeyType.Horizontal),
            nameof(Color4X4KeyType.Vertical), nameof(Color4X4KeyType.BariCentrical),
        };

        private enum Mode { None, Text, Texture }

        private readonly Foldout _foldout;
        private readonly DropdownField _shapeDropdown;
        private readonly ColorValueView[] _colorViews;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly CompositeDisposable _disposables = new(8);

        private readonly IColor[] _cornerColors = new IColor[4];

        private Mode _mode = Mode.None;
        private ObjectId _objectId;
        private int _frame;
        private EaseType _ease;
        private Color4X4KeyType _currentShape;

        public bool IsBind => _mode != Mode.None;
        public EaseType CurrentEase => _ease;

        public InspectorKeyColorView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _foldout = root.Q<Foldout>("keyframe-color-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows
            _shapeDropdown = root.Q<DropdownField>("keyframe-type");
            _shapeDropdown.choices = new List<string>(ShapeChoices);
            _shapeDropdown.style.display = DisplayStyle.None;

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _colorViews = new ColorValueView[4];
            for (var i = 0; i < 4; i++)
            {
                var view = new ColorValueView(settings.ColorValueViewTemplate, settings.DirtyFieldDelay);
                view.style.flexGrow = 1; // stretch to the Foldout's full width (VisualElements don't grow by default)
                _colorViews[i] = view;
                _foldout.Add(view);

                var cornerIndex = i;
                view.ValueChanged.Subscribe(value => OnColorChanged(cornerIndex, value)).AddTo(_disposables);
            }

            _shapeDropdown.SubscribeCallbackValue(OnShapeChanged).AddTo(_disposables);
        }

        public void Bind(RectObject obj, int frame)
        {
            if (obj is TextureObject) BindTexture(obj, frame);
            else BindText(obj, frame);
        }

        private void BindText(RectObject obj, int frame)
        {
            var list = ((TextObject)obj).Colors;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;
            var keyframe = list[index];

            _mode = Mode.Text;
            _objectId = obj.ObjectId;
            _frame = frame;
            _ease = keyframe.Ease;

            _foldout.style.display = DisplayStyle.Flex;
            _shapeDropdown.style.display = DisplayStyle.None;
            ShowCorners(1);
            _cornerColors[0] = keyframe.Value;
            _colorViews[0].Bind(keyframe.Value);
        }
        private void BindTexture(RectObject obj, int frame)
        {
            var list = ((TextureObject)obj).Colors;
            var index = FindIndexByFrame(list, frame);
            if (index < 0) return;
            var keyframe = list[index];

            _mode = Mode.Texture;
            _objectId = obj.ObjectId;
            _frame = frame;
            _ease = keyframe.Ease;
            _currentShape = keyframe.GetModelType();

            _foldout.style.display = DisplayStyle.Flex;
            _shapeDropdown.style.display = DisplayStyle.Flex;
            _shapeDropdown.SetValueWithoutNotify(_currentShape.ToString());
            ApplyShape(keyframe);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            _mode = Mode.None;

            foreach (var view in _colorViews)
                view.Unbind();
            _foldout.style.display = DisplayStyle.None;
            _shapeDropdown.style.display = DisplayStyle.None;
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
                    Bind(0, horizontal.ColorLeft);
                    Bind(1, horizontal.ColorRight);
                    break;
                }
                case Color4X4KeyType.Vertical:
                {
                    var vertical = (ColorVerticalKey)keyframe;
                    ShowCorners(2);
                    Bind(0, vertical.ColorBottom);
                    Bind(1, vertical.ColorTop);
                    break;
                }
                case Color4X4KeyType.BariCentrical:
                {
                    var bariCentric = (Color4X4Key)keyframe;
                    ShowCorners(4);
                    Bind(0, bariCentric.ColorBL);
                    Bind(1, bariCentric.ColorBR);
                    Bind(2, bariCentric.ColorTL);
                    Bind(3, bariCentric.ColorTR);
                    break;
                }
            }

            void Bind(int corner, IColor value)
            {
                _cornerColors[corner] = value;
                _colorViews[corner].Bind(value);
            }
        }
        private void ShowCorners(int count)
        {
            for (var i = 0; i < _colorViews.Length; i++)
                _colorViews[i].style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Switching the Color4X4KeyType shape carries corner[0]'s current color over as a seed
        // for every newly-shown corner, same "don't lose the author's place" philosophy as the
        // generic Value views' own type dropdowns.
        private void OnShapeChanged(ChangeEvent<string> evt)
        {
            if (_mode != Mode.Texture) return;

            var newShape = (Color4X4KeyType)Enum.Parse(typeof(Color4X4KeyType), evt.newValue);
            var seed = _cornerColors[0] ?? new ColorValue(1f, 1f, 1f, 1f);
            _currentShape = newShape;

            IColor4X4Key keyframe = newShape switch
            {
                Color4X4KeyType.Value => new Color4Key(seed, _frame, _ease),
                Color4X4KeyType.Horizontal => new ColorHorizontalKey(seed, _frame, _ease),
                Color4X4KeyType.Vertical => new ColorVerticalKey(seed, _frame, _ease),
                Color4X4KeyType.BariCentrical => new Color4X4Key(seed, _frame, _ease),
                _ => new Color4Key(seed, _frame, _ease),
            };

            ApplyShape(keyframe);
            ExecuteTexture(keyframe);
        }

        /// <summary> Re-executes the currently bound corner(s) under a new Ease (InspectorKeyView's Ease picker button). </summary>
        public void SetEase(EaseType ease)
        {
            if (!IsBind) return;
            _ease = ease;

            if (_mode == Mode.Text)
            {
                ExecuteText(_cornerColors[0]);
                return;
            }
            ExecuteTexture(BuildTextureKeyframeFromCorners());
        }

        private void OnColorChanged(int cornerIndex, IColor value)
        {
            _cornerColors[cornerIndex] = value;
            if (!IsBind) return;

            if (_mode == Mode.Text)
            {
                ExecuteText(value);
                return;
            }
            ExecuteTexture(BuildTextureKeyframeFromCorners());
        }

        private IColor4X4Key BuildTextureKeyframeFromCorners() => _currentShape switch
        {
            Color4X4KeyType.Value => new Color4Key(_cornerColors[0], _frame, _ease),
            Color4X4KeyType.Horizontal => new ColorHorizontalKey(_cornerColors[0], _cornerColors[1], _frame, _ease),
            Color4X4KeyType.Vertical => new ColorVerticalKey(_cornerColors[0], _cornerColors[1], _frame, _ease),
            Color4X4KeyType.BariCentrical => new Color4X4Key(_cornerColors[0], _cornerColors[1], _cornerColors[2], _cornerColors[3], _frame, _ease),
            _ => new Color4Key(_cornerColors[0], _frame, _ease),
        };

        private void ExecuteText(IColor value)
        {
            var keyframe = new Color4Key(value, _frame, _ease);
            var operation = _operationPool.Get<OpKeyTextColorValue>();
            operation.Init(_objectId, _frame, keyframe);
            _editor.Execute(operation, _gameData);
        }
        private void ExecuteTexture(IColor4X4Key keyframe)
        {
            var operation = _operationPool.Get<OpKeyTextureColorValue>();
            operation.Init(_objectId, _frame, keyframe);
            _editor.Execute(operation, _gameData);
        }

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
