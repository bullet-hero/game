using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.KeyframeValues;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Keyframes;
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
    /// The shape (Color4X4KeyType) shown for a TextureObject's Color key is derived purely from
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
        private ObjectId _objectId;
        private int _frame;
        private int _globalFrame;
        private EaseType _ease;
        private Color4X4KeyType _currentShape;

        public bool IsBind => _mode != Mode.None;
        public EaseType CurrentEase => _ease;

        public InspectorKeyColorView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, IThemeRefPicker themeRefPicker)
        {
            _foldout = root.Q<Foldout>("keyframe-color-foldout");
            _foldout.Clear();
            _foldout.style.display = DisplayStyle.None; // hidden until Bind() - only the selected key's track shows

            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            // Same JsonProperty ("clr") on both TextObject and TextureObject - a given ObjectId is
            // only ever one concrete type, so there's no collision recording overrides under it.
            var overrideToggle = new Toggle { label = "Override" };
            _foldout.Add(overrideToggle);
            _overrideToggle = new OverrideToggle(editor, operationPool, gameData, overrideToggle, Names.Color);

            _colorViews = new Color4ValueView[4];
            for (var i = 0; i < 4; i++)
            {
                var view = new Color4ValueView(settings.Color4ValueViewTemplate, settings.ColorWheelViewTemplate, themeRefPicker);
                view.style.flexGrow = 1; // stretch to the Foldout's full width (VisualElements don't grow by default)
                _colorViews[i] = view;
                _foldout.Add(view);

                var cornerIndex = i;
                view.ValueChanged.Subscribe(value => OnColorChanged(cornerIndex, value)).AddTo(_disposables);
            }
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
            // ThemeKeyframe.Frame is always GLOBAL (Theme is a level-wide GameEvents track, not
            // per-object) - this track's own frame is LOCAL to obj, so it must be converted before
            // any bound Color4ValueView can resolve/pick a ThemeRef correctly (see IThemeRefAware).
            _globalFrame = obj.Span.ToGlobalFrame(frame);
            _ease = keyframe.Ease;

            _foldout.style.display = DisplayStyle.Flex;
            ShowCorners(1);
            _cornerColors[0] = keyframe.Value;
            _colorViews[0].SetGlobalFrame(_globalFrame);
            _colorViews[0].Bind(keyframe.Value);
            _overrideToggle.Refresh(_objectId);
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
            _globalFrame = obj.Span.ToGlobalFrame(frame);
            _ease = keyframe.Ease;
            _currentShape = keyframe.GetModelType();

            _foldout.style.display = DisplayStyle.Flex;
            ApplyShape(keyframe);
            _overrideToggle.Refresh(_objectId);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            _mode = Mode.None;

            foreach (var view in _colorViews)
                view.Unbind();
            _foldout.style.display = DisplayStyle.None;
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
            }
        }
        private void ShowCorners(int count)
        {
            for (var i = 0; i < _colorViews.Length; i++)
                _colorViews[i].style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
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

        private void OnColorChanged(int cornerIndex, IColor4 value)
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

        private void ExecuteText(IColor4 value)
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
