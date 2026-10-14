using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Services.Skins;
using BH.SDK.Utils;
using BH.Services.AvatarHub.Services;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Controls;
using BH.Services.Shared.ShapeMesh;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.AvatarHub.Views
{
    // One panel, no tabs: shapes, colours, body parts, then the editor. Every click edits a working copy;
    // a valid copy is written by one debounced save, an invalid one shows why and is not written. The live
    // avatar on the left follows the save through AvatarSkinService.Changed.

    /// <summary> The Avatar Hub's screen: the panel beside the live avatar, the bot switch, Back. </summary>
    public class AvatarHubView : ViewParent
    {
        private const string BackKey = "menu_avatar_back-btn";
        private const string TitleKey = "menu_avatar_title";
        private const string SkinsKey = "menu_avatar_tab-skins";
        private const string BotKey = "menu_avatar_bot";
        private const string ShapesKey = "menu_avatar_tab-shapes";
        private const string ColorsKey = "menu_avatar_tab-colors";
        private const string EyesKey = "menu_avatar_target-eyes";
        private const string ElementsKey = "menu_avatar_elements";
        private const string EditorKey = "menu_avatar_editor";
        private const string NameKey = "menu_avatar_name";
        private const string ColumnsKey = "menu_avatar_columns";
        private const string RowsKey = "menu_avatar_rows";
        private const string SizeKey = "menu_avatar_size";
        private const string ColorCountKey = "menu_avatar_color-count";
        private const string PaintKey = "menu_avatar_paint";
        private const string EraseKey = "menu_avatar_erase";
        private const string PiecesKey = "menu_avatar_pieces";
        private const string ShapeKey = "menu_avatar_shape";
        private const string ColorKey = "menu_avatar_color";
        private const string RotationKey = "menu_avatar_rotation";
        private const string MirrorKey = "menu_avatar_mirror";
        private const string ScaleKey = "menu_avatar_scale";
        private const string NewMeshKey = "menu_avatar_new-mesh";
        private const string EditMeshKey = "menu_avatar_edit-mesh";
        private const string DamageKey = "menu_avatar_damage";
        private const string ClassicKey = "menu_avatar_classic";
        private const string FewCellsKey = "menu_avatar_error-few-cells";
        private const string SplitKey = "menu_avatar_error-split";
        private const string OtherErrorKey = "menu_avatar_error-other";
        private const string RandomizeKey = "menu_avatar_randomize";
        private const string RotateLeftKey = "menu_avatar_rotate-left";
        private const string RotateRightKey = "menu_avatar_rotate-right";
        private const string MenuScope = "Menu";

        private const int SaveDelayMs = 250;
        private const int EyesTarget = -1;

        // The catalogue shapes a piece can take, in shown order; a skin's own meshes follow them.
        private static readonly string[] CatalogueShapes =
            { "Square", "Circle", "Triangle", "RightTriangle", "Pentagon", "Hexagon", "Octagon", "Circle_T4", "Square_T4" };

        private static readonly float[] Rotations = { 0f, 90f, 180f, 270f };

        // The toggles in uxml order, beside the string each is labelled with.
        private static readonly (string Name, AvatarSkinElements Element, string Key)[] ElementToggles =
        {
            ("element-eyes", AvatarSkinElements.Eyes, "menu_avatar_element-eyes"),
            ("element-hands", AvatarSkinElements.Hands, "menu_avatar_element-hands"),
            ("element-shadow", AvatarSkinElements.Shadow, "menu_avatar_element-shadow"),
            ("element-move-effect", AvatarSkinElements.MoveEffect, "menu_avatar_element-move-trail"),
            ("element-dash-effect", AvatarSkinElements.DashEffect, "menu_avatar_element-dash-trail"),
            ("element-dash-body", AvatarSkinElements.DashBody, "menu_avatar_element-dash-tint"),
            ("element-damage-effect", AvatarSkinElements.DamageEffect, "menu_avatar_element-hit-burst"),
        };

        private readonly AvatarSkinService _skins;
        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;
        private readonly ScopeManager _scopeManager;
        private readonly AvatarHubAvatarService _avatar;
        private readonly AvatarHubCameraService _camera;
        private readonly AvatarSkinsModalView _skinsModal;
        private readonly AvatarMeshEditorView _meshEditor;
        private readonly OnScreenControlsView _onScreenControls;
        private readonly ShapeMeshStyle _chipStyle = new();
        private readonly AvatarPreviewFace _face;
        private readonly System.Random _random = new();

        private readonly VisualElement _container;
        private readonly VisualElement _top;
        private readonly VisualElement _panel;
        private readonly VisualElement _arena;
        private readonly VisualElement _bottom;
        private readonly Button _randomize;
        private readonly Button _rotateLeft;
        private readonly Button _rotateRight;
        private readonly Button _back;
        private readonly Label _title;
        private readonly Button _skinsButton;
        private readonly Button _bot;
        private readonly Button[] _jumps;
        private readonly ScrollView _scroll;
        private readonly Label _shapesLabel;
        private readonly VisualElement _cards;
        private readonly Label _colorsLabel;
        private readonly VisualElement _targets;
        private readonly VisualElement _swatches;
        private readonly Label _elementsLabel;
        private readonly Button[] _elements;
        private readonly Label _editorLabel;
        private readonly TextField _name;
        private readonly Label _columnsLabel;
        private readonly Label _columnsValue;
        private readonly Button _columnsLess;
        private readonly Button _columnsMore;
        private readonly Label _rowsLabel;
        private readonly Label _rowsValue;
        private readonly Button _rowsLess;
        private readonly Button _rowsMore;
        private readonly Label _colorCountLabel;
        private readonly Label _colorCountValue;
        private readonly Button _colorCountLess;
        private readonly Button _colorCountMore;
        private readonly Slider _size;
        private readonly AvatarSkinGridElement _grid;
        private readonly Button _paint;
        private readonly Button _erase;
        private readonly Label _error;
        private readonly Label _piecesLabel;
        private readonly VisualElement _pieces;
        private readonly Button _pieceAdd;
        private readonly Button _pieceRemove;
        private readonly Label _shapeLabel;
        private readonly VisualElement _shapes;
        private readonly Button _editMesh;
        private readonly Label _colorLabel;
        private readonly VisualElement _pieceColors;
        private readonly Label _rotationLabel;
        private readonly Button[] _rotations;
        private readonly Button _mirror;
        private readonly Slider _scale;
        private readonly Label _damageLabel;
        private readonly Slider _damage;

        private readonly CompositeDisposable _shown = new();
        private IReadOnlyList<AvatarSkin> _presets = Array.Empty<AvatarSkin>();
        private IDisposable _cancelDisposable;
        private CancellationTokenSource _saveDelay;
        private AvatarSkin _working;
        private int _target;
        private int _piece;
        private bool _erasing;

        public AvatarHubView(AvatarSkinService skins, ILocalizedText text, KeybindingsService keybindings,
            ScopeManager scopeManager, AvatarHubAvatarService avatar, AvatarHubCameraService camera,
            AvatarSkinsModalView skinsModal, AvatarMeshEditorView meshEditor, OnScreenControlsView onScreenControls,
            AvatarSettings avatarSettings, VisualElement root) : base(root)
        {
            _face = AvatarPreviewFace.From(avatarSettings);
            _skins = skins;
            _text = text;
            _keybindings = keybindings;
            _scopeManager = scopeManager;
            _avatar = avatar;
            _camera = camera;
            _skinsModal = skinsModal;
            _meshEditor = meshEditor;
            _onScreenControls = onScreenControls;

            _container = Root.Q("container");
            _top = Root.Q("top");
            _panel = Root.Q("panel");
            _arena = Root.Q("arena");
            _bottom = Root.Q("bottom");
            _randomize = Root.Q<Button>("randomize");
            _rotateLeft = Root.Q<Button>("rotate-left");
            _rotateRight = Root.Q<Button>("rotate-right");
            _back = Root.Q<Button>("back");
            _title = Root.Q<Label>("title");
            _skinsButton = Root.Q<Button>("skins");
            _bot = Root.Q<Button>("bot");
            _jumps = new[]
            {
                Root.Q<Button>("jump-shapes"), Root.Q<Button>("jump-colors"), Root.Q<Button>("jump-elements"),
                Root.Q<Button>("jump-editor"),
            };
            _scroll = Root.Q<ScrollView>("panel-scroll");
            _shapesLabel = Root.Q<Label>("shapes-label");
            _cards = Root.Q("cards");
            _colorsLabel = Root.Q<Label>("colors-label");
            _targets = Root.Q("targets");
            _swatches = Root.Q("swatches");
            _elementsLabel = Root.Q<Label>("elements-label");
            _elements = new Button[ElementToggles.Length];
            for (var i = 0; i < _elements.Length; i++) _elements[i] = Root.Q<Button>(ElementToggles[i].Name);
            _editorLabel = Root.Q<Label>("editor-label");
            _name = Root.Q<TextField>("name");
            _columnsLabel = Root.Q<Label>("columns-label");
            _columnsValue = Root.Q<Label>("columns-value");
            _columnsLess = Root.Q<Button>("columns-less");
            _columnsMore = Root.Q<Button>("columns-more");
            _rowsLabel = Root.Q<Label>("rows-label");
            _rowsValue = Root.Q<Label>("rows-value");
            _rowsLess = Root.Q<Button>("rows-less");
            _rowsMore = Root.Q<Button>("rows-more");
            _colorCountLabel = Root.Q<Label>("color-count-label");
            _colorCountValue = Root.Q<Label>("color-count-value");
            _colorCountLess = Root.Q<Button>("color-count-less");
            _colorCountMore = Root.Q<Button>("color-count-more");
            _size = Root.Q<Slider>("size");
            _grid = new AvatarSkinGridElement();
            Root.Q("grid-host").Add(_grid);
            _paint = Root.Q<Button>("paint");
            _erase = Root.Q<Button>("erase");
            _error = Root.Q<Label>("error");
            _piecesLabel = Root.Q<Label>("pieces-label");
            _pieces = Root.Q("pieces");
            _pieceAdd = Root.Q<Button>("piece-add");
            _pieceRemove = Root.Q<Button>("piece-remove");
            _shapeLabel = Root.Q<Label>("shape-label");
            _shapes = Root.Q("shapes");
            _editMesh = Root.Q<Button>("edit-mesh");
            _colorLabel = Root.Q<Label>("color-label");
            _pieceColors = Root.Q("piece-colors");
            _rotationLabel = Root.Q<Label>("rotation-label");
            _rotations = new[]
            {
                Root.Q<Button>("rotation-0"), Root.Q<Button>("rotation-90"), Root.Q<Button>("rotation-180"),
                Root.Q<Button>("rotation-270"),
            };
            _mirror = Root.Q<Button>("mirror");
            _scale = Root.Q<Slider>("scale");
            _damageLabel = Root.Q<Label>("damage-label");
            _damage = Root.Q<Slider>("damage");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            AddChild(_onScreenControls);

            OnClick(_back, Exit);
            OnClick(_skinsButton, () => _skinsModal.Open(FlushSave));
            OnClick(_bot, ToggleBot);
            OnClick(_randomize, Randomize);
            OnClick(_rotateLeft, () => Edit(() => AvatarSkinEditing.Rotate(_working, clockwise: false)));
            OnClick(_rotateRight, () => Edit(() => AvatarSkinEditing.Rotate(_working, clockwise: true)));
            var sections = new VisualElement[] { _shapesLabel, _colorsLabel, _elementsLabel, _editorLabel };
            for (var i = 0; i < _jumps.Length; i++)
            {
                var section = sections[i];
                OnClick(_jumps[i], () => _scroll.scrollOffset = new Vector2(0f, section.layout.y));
            }
            for (var i = 0; i < _elements.Length; i++)
            {
                var element = ElementToggles[i].Element;
                OnClick(_elements[i], () => ToggleElement(element));
            }

            foreach (var color in AvatarColorPalette.Colors)
            {
                var swatch = new Button { userData = color };
                swatch.AddToClassList("avatar-hub-swatch");
                swatch.style.backgroundColor = new Color(color.R, color.G, color.B, 1f);
                OnClick(swatch, () => PickColor((Color4Value)swatch.userData));
                _swatches.Add(swatch);
            }

            _name.RegisterValueChangedCallback(OnNameChanged);
            OnClick(_columnsLess, () => Resize(-1, 0));
            OnClick(_columnsMore, () => Resize(1, 0));
            OnClick(_rowsLess, () => Resize(0, -1));
            OnClick(_rowsMore, () => Resize(0, 1));
            OnClick(_colorCountLess, () => ChangeColorCount(-1));
            OnClick(_colorCountMore, () => ChangeColorCount(1));
            _size.lowValue = AvatarSkinRules.MinBodySize;
            _size.highValue = AvatarSkinRules.MaxBodySize;
            _size.RegisterValueChangedCallback(e => Edit(() => _working.Size = e.newValue));
            _grid.CellPressed.Subscribe(cell => PaintCell(cell.x, cell.y));
            OnClick(_paint, () => SetErasing(false));
            OnClick(_erase, () => SetErasing(true));
            OnClick(_pieceAdd, AddPiece);
            OnClick(_pieceRemove, RemovePiece);
            OnClick(_editMesh, EditMesh);
            for (var i = 0; i < _rotations.Length; i++)
            {
                var rotation = Rotations[i];
                OnClick(_rotations[i], () => EditPiece(part => part.Rotation = rotation));
            }

            OnClick(_mirror, () => EditPiece(part => part.Mirror = !part.Mirror));
            _scale.lowValue = AvatarSkinRules.MinPartScale;
            _scale.highValue = AvatarSkinRules.MaxPartScale;
            _scale.RegisterValueChangedCallback(e => EditPiece(part => part.Scale = e.newValue, rebuild: false));
            _damage.RegisterValueChangedCallback(e => _avatar.Damage = e.newValue);
            Root.RegisterCallback<GeometryChangedEvent>(_ => Layout());
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _saveDelay?.Cancel();
            _saveDelay?.Dispose();
            _grid.Dispose();
            _shown.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Exit);
            _text.LanguageChanged.Subscribe(_ => ApplyTexts()).AddTo(_shown);
            _skins.Changed.Subscribe(_ => OnWornChanged()).AddTo(_shown);

            ApplyTexts();
            OnWornChanged();
            RefreshBot();
            LoadPresetsAsync().Forget();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _shown.Clear();
            FlushSave();
        }

        private void Exit()
        {
            FlushSave();
            _scopeManager.Load(MenuScope);
        }

        // ClickEvent, not Button.clicked: a pad's submit reaches a button as a synthesised ClickEvent only.
        private static void OnClick(VisualElement element, Action action) =>
            element.RegisterCallback<ClickEvent>(_ => action());

        private void ApplyTexts()
        {
            _back.text = _text.Get(BackKey);
            _skinsButton.text = _text.Get(SkinsKey);
            _randomize.text = _text.Get(RandomizeKey);
            _rotateLeft.text = _text.Get(RotateLeftKey);
            _rotateRight.text = _text.Get(RotateRightKey);
            _bot.text = _text.Get(BotKey);
            _shapesLabel.text = _text.Get(ShapesKey);
            _colorsLabel.text = _text.Get(ColorsKey);
            _elementsLabel.text = _text.Get(ElementsKey);
            _jumps[0].text = _shapesLabel.text;
            _jumps[1].text = _colorsLabel.text;
            _jumps[2].text = _elementsLabel.text;
            _jumps[3].text = _text.Get(EditorKey);
            for (var i = 0; i < _elements.Length; i++) _elements[i].text = _text.Get(ElementToggles[i].Key);
            _editorLabel.text = _text.Get(EditorKey);
            _name.label = _text.Get(NameKey);
            _columnsLabel.text = _text.Get(ColumnsKey);
            _rowsLabel.text = _text.Get(RowsKey);
            _colorCountLabel.text = _text.Get(ColorCountKey);
            _size.label = _text.Get(SizeKey);
            _paint.text = _text.Get(PaintKey);
            _erase.text = _text.Get(EraseKey);
            _piecesLabel.text = _text.Get(PiecesKey);
            _shapeLabel.text = _text.Get(ShapeKey);
            _colorLabel.text = _text.Get(ColorKey);
            _rotationLabel.text = _text.Get(RotationKey);
            _mirror.text = _text.Get(MirrorKey);
            _scale.label = _text.Get(ScaleKey);
            _damageLabel.text = _text.Get(DamageKey);
            RefreshAll();
        }

        private void OnWornChanged()
        {
            if (_saveDelay != null && _working != null) return;

            _working = _skins.CurrentModel.Copy();
            _piece = Math.Min(_piece, _working.Parts.Count - 1);
            RefreshAll();
        }

        // Layout

        // The panel docks right on a wide screen and at the bottom on a tall one; the camera centres the
        // avatar in whatever is left, below the top bar.
        private void Layout()
        {
            var root = Root.worldBound;
            if (root.width <= 0f || root.height <= 0f) return;

            var portrait = root.width < root.height;
            _container.EnableInClassList("avatar-hub--portrait", portrait);

            var panel = _panel.worldBound;
            var top = _top.worldBound.yMax;
            var bottom = _bottom.worldBound.yMin;
            var free = portrait
                ? Rect.MinMaxRect(root.xMin, top, root.xMax, bottom)
                : Rect.MinMaxRect(root.xMin, top, panel.xMin, bottom);
            _camera.SetFreeArea(new Rect((free.x - root.x) / root.width, (free.y - root.y) / root.height,
                free.width / root.width, free.height / root.height));

            // The arena is where a press steers; everything around it is blocked by the screen's root.
            var origin = _container.worldBound;
            _arena.style.left = free.x - origin.x;
            _arena.style.top = free.y - origin.y;
            _arena.style.width = free.width;
            _arena.style.height = free.height;
        }

        private void ToggleBot()
        {
            _avatar.BotPlays = !_avatar.BotPlays;
            RefreshBot();
        }

        private void RefreshBot() => _bot.EnableInClassList("avatar-hub-chip--on", _avatar.BotPlays);

        // Shapes

        private async UniTaskVoid LoadPresetsAsync()
        {
            _presets = await _skins.LoadPresets();
            _cards.Clear();
            for (var i = 0; i < _presets.Count; i++)
            {
                var index = i;
                var card = new Button();
                card.AddToClassList("avatar-hub-card");
                card.Add(new AvatarSkinPreviewElement { Face = _face });
                OnClick(card, () => PickPreset(index));
                _cards.Add(card);
            }

            RefreshCards();
        }

        // A preset carries geometry only; its card shows it in the colours the player has picked.
        private void RefreshCards()
        {
            for (var i = 0; i < _cards.childCount && i < _presets.Count; i++)
            {
                var shown = _presets[i].Copy();
                if (_working != null) shown.Colors = ColorsFor(shown.Colors.Count);
                ((AvatarSkinPreviewElement)_cards[i][0]).Skin = shown;
            }
        }

        // The player's colours stretched to a preset's count: extra ones repeat the last.
        private List<Color4Value> ColorsFor(int count)
        {
            var colors = new List<Color4Value>(count);
            for (var i = 0; i < count; i++) colors.Add(_working.Colors[Math.Min(i, _working.Colors.Count - 1)].Copy());
            return colors;
        }

        // The geometry and the eyes come from the preset - it knows whether its shape suits eyes. The Classic
        // card is a preset like any other: its cube goes into the skin; the built-in itself is worn from
        // "My skins".
        private void PickPreset(int index)
        {
            if (index < 0 || index >= _presets.Count) return;

            var preset = _presets[index];

            _working.Size = preset.Size;
            _working.Columns = preset.Columns;
            _working.Rows = preset.Rows;
            _working.Mask = preset.Mask;
            _working.Cells = new List<int>(preset.Cells);
            _working.Parts = new List<AvatarSkinPart>();
            foreach (var part in preset.Parts) _working.Parts.Add(part.Copy());
            _working.Meshes = new List<AvatarSkinShape>();
            foreach (var mesh in preset.Meshes) _working.Meshes.Add(mesh.Copy());
            _working.Colors = ColorsFor(preset.Colors.Count);
            _working.Elements = (_working.Elements & ~AvatarSkinElements.Eyes) | (preset.Elements & AvatarSkinElements.Eyes);
            _piece = 0;
            Edited();
        }

        // A random preset in a random palette scheme; the skin keeps its id and name, or it would not save.
        private void Randomize()
        {
            if (_skins.CurrentId.IsBuiltin()) return;

            var made = AvatarSkinRandom.Make(_presets, _random);
            made.Id = _working.Id;
            made.Name = _working.Name;
            _working = made;
            _piece = 0;
            Edited();
        }

        // Colours

        private void RefreshTargets()
        {
            if (_target != EyesTarget && _target >= _working.Colors.Count) _target = 0;

            _targets.Clear();
            for (var i = 0; i < _working.Colors.Count; i++)
                _targets.Add(Target(i, (i + 1).ToString(), _working.Colors[i]));
            _targets.Add(Target(EyesTarget, _text.Get(EyesKey), _working.Eyes));
        }

        private Button Target(int target, string label, Color4Value color)
        {
            var button = new Button { text = label };
            button.AddToClassList("btn1");
            button.AddToClassList("avatar-hub-target");
            button.EnableInClassList("avatar-hub-chip--on", target == _target);
            button.style.borderBottomColor = new Color(color.R, color.G, color.B, 1f);
            OnClick(button, () =>
            {
                _target = target;
                RefreshTargets();
            });
            return button;
        }

        private void PickColor(Color4Value color)
        {
            if (_target == EyesTarget) _working.Eyes = color.Copy();
            else _working.Colors[_target] = color.Copy();
            AvatarSkinDerivation.FromColors(_working);
            Edited();
        }

        private void ToggleElement(AvatarSkinElements element) => Edit(() => _working.Elements ^= element);

        // Editor

        private void OnNameChanged(ChangeEvent<string> e)
        {
            if (_skins.CurrentId.IsBuiltin() || e.newValue == _working.Name) return;
            _working.Name = e.newValue;
            QueueSave();
        }

        private void Resize(int columns, int rows) =>
            Edit(() => AvatarSkinEditing.Resize(_working, _working.Columns + columns, _working.Rows + rows));

        private void ChangeColorCount(int delta)
        {
            if (delta > 0) AvatarSkinEditing.AddColor(_working, _working.Colors[_working.Colors.Count - 1].Copy());
            else AvatarSkinEditing.RemoveColor(_working, _working.Colors.Count - 1);
            Edited();
        }

        private void SetErasing(bool erasing)
        {
            _erasing = erasing;
            RefreshTools();
        }

        private void PaintCell(int column, int row)
        {
            var changed = _erasing
                ? AvatarSkinEditing.Erase(_working, column, row)
                : AvatarSkinEditing.Paint(_working, column, row, _piece);
            if (changed) Edited();
        }

        private void AddPiece()
        {
            var source = _working.Parts[Math.Max(_piece, 0)];
            var index = AvatarSkinEditing.AddPart(_working, source.Copy());
            if (index < 0) return;
            _piece = index;
            Edited();
        }

        private void RemovePiece()
        {
            if (!AvatarSkinEditing.RemovePart(_working, _piece)) return;
            _piece = Math.Min(_piece, _working.Parts.Count - 1);
            AvatarSkinEditing.RemoveUnusedMeshes(_working);
            Edited();
        }

        private void EditPiece(Action<AvatarSkinPart> edit, bool rebuild = true)
        {
            if (_piece < 0 || _piece >= _working.Parts.Count) return;
            edit(_working.Parts[_piece]);
            if (rebuild) Edited();
            else Saved();
        }

        private void SetPieceShape(ShapeId shape)
        {
            EditPiece(part => part.Shape = shape);
            AvatarSkinEditing.RemoveUnusedMeshes(_working);
            RefreshEditor();
        }

        private void EditMesh()
        {
            var part = _working.Parts[_piece];
            var mesh = _working.Meshes.Find(candidate => candidate.Id == part.Shape);
            _meshEditor.Open(mesh, (vertices, indices) =>
            {
                if (mesh != null) AvatarSkinEditing.ReplaceMesh(_working, mesh.Id, vertices, indices);
                else
                {
                    var id = AvatarSkinEditing.AddMesh(_working, vertices, indices);
                    if (!id.IsEnabled()) return;
                    _working.Parts[_piece].Shape = id;
                }

                Edited();
            });
        }

        private void Edit(Action edit)
        {
            edit();
            Edited();
        }

        private void Edited()
        {
            RefreshEditor();
            RefreshCards();
            Saved();
        }

        // Only a drawable skin is written; a broken one waits on screen with the reason under the grid.
        private void Saved()
        {
            if (ShowValidity()) QueueSave();
        }

        private bool ShowValidity()
        {
            _grid.Refresh();
            var error = ErrorText();
            _error.text = error ?? string.Empty;
            _error.style.display = error == null ? DisplayStyle.None : DisplayStyle.Flex;
            return error == null;
        }

        private string ErrorText()
        {
            var raw = AvatarSkinEditing.FirstError(_working);
            if (raw == null) return null;

            var filled = AvatarSkinMask.Count(_working.Mask);
            if (filled < AvatarSkinRules.MinFilledCells) return _text.Get(FewCellsKey, AvatarSkinRules.MinFilledCells);
            if (AvatarSkinMask.CountConnected(_working.Mask, _working.Columns, _working.Rows) != filled)
                return _text.Get(SplitKey);
            return _text.Get(OtherErrorKey, raw);
        }

        // Refreshing

        private void RefreshAll()
        {
            if (_working == null) return;

            _title.text = _skins.CurrentId.IsBuiltin() ? _text.Get(ClassicKey) : _working.Name;
            // The built-in is read-only, so a roll over it would write a new file: "Create skin" is for that.
            _randomize.SetEnabled(!_skins.CurrentId.IsBuiltin());
            RefreshEditor();
            RefreshCards();
            ShowValidity();
        }

        private void RefreshEditor()
        {
            RefreshTargets();
            for (var i = 0; i < _elements.Length; i++)
                _elements[i].EnableInClassList("avatar-hub-chip--on", (_working.Elements & ElementToggles[i].Element) != 0);

            var builtin = _skins.CurrentId.IsBuiltin();
            _name.SetEnabled(!builtin);
            _name.SetValueWithoutNotify(builtin ? _text.Get(ClassicKey) : _working.Name);
            _columnsValue.text = _working.Columns.ToString();
            _rowsValue.text = _working.Rows.ToString();
            _colorCountValue.text = _working.Colors.Count.ToString();
            _columnsLess.SetEnabled(_working.Columns > AvatarSkinRules.MinGridSide);
            _columnsMore.SetEnabled(_working.Columns < AvatarSkinRules.MaxGridSide);
            _rowsLess.SetEnabled(_working.Rows > AvatarSkinRules.MinGridSide);
            _rowsMore.SetEnabled(_working.Rows < AvatarSkinRules.MaxGridSide);
            _colorCountLess.SetEnabled(_working.Colors.Count > 1);
            _colorCountMore.SetEnabled(_working.Colors.Count < AvatarSkinRules.MaxColors);
            _size.SetValueWithoutNotify(_working.Size);
            _grid.Skin = _working;
            RefreshTools();
            RefreshPieces();
        }

        private void RefreshTools()
        {
            _paint.EnableInClassList("avatar-hub-chip--on", !_erasing);
            _erase.EnableInClassList("avatar-hub-chip--on", _erasing);
        }

        private void RefreshPieces()
        {
            _piece = Math.Clamp(_piece, 0, _working.Parts.Count - 1);
            _pieces.Clear();
            for (var i = 0; i < _working.Parts.Count; i++)
            {
                var index = i;
                var part = _working.Parts[i];
                var chip = ShapeChip(part.Shape, index == _piece, () =>
                {
                    _piece = index;
                    SetErasing(false);
                    RefreshPieces();
                }, part.Rotation, part.Mirror);
                var color = _working.Colors[Math.Clamp(part.Color, 0, _working.Colors.Count - 1)];
                chip.style.borderBottomColor = new Color(color.R, color.G, color.B, 1f);
                _pieces.Add(chip);
            }

            _pieceAdd.SetEnabled(_working.Parts.Count < AvatarSkinRules.MaxParts);
            _pieceRemove.SetEnabled(_working.Parts.Count > 1);

            var selected = _working.Parts[_piece];
            _shapes.Clear();
            foreach (var name in CatalogueShapes)
                if (AvatarSkinShapes.TryGet(name, out var shape))
                    _shapes.Add(ShapeChip(shape, shape == selected.Shape, () => SetPieceShape(shape)));
            foreach (var mesh in _working.Meshes)
            {
                var id = mesh.Id;
                _shapes.Add(ShapeChip(id, id == selected.Shape, () => SetPieceShape(id)));
            }

            var own = _working.Meshes.Exists(mesh => mesh.Id == selected.Shape);
            _editMesh.text = _text.Get(own ? EditMeshKey : NewMeshKey);
            _editMesh.SetEnabled(own || _working.Meshes.Count < AvatarSkinRules.MaxMeshes);

            _pieceColors.Clear();
            for (var i = 0; i < _working.Colors.Count; i++)
            {
                var color = i;
                var chip = new Button { text = (i + 1).ToString() };
                chip.AddToClassList("btn1");
                chip.AddToClassList("avatar-hub-target");
                chip.EnableInClassList("avatar-hub-chip--on", selected.Color == i);
                var value = _working.Colors[i];
                chip.style.borderBottomColor = new Color(value.R, value.G, value.B, 1f);
                OnClick(chip, () => EditPiece(part => part.Color = color));
                _pieceColors.Add(chip);
            }

            for (var i = 0; i < _rotations.Length; i++)
                _rotations[i].EnableInClassList("avatar-hub-chip--on", Mathf.Approximately(selected.Rotation, Rotations[i]));
            _mirror.EnableInClassList("avatar-hub-chip--on", selected.Mirror);
            _scale.SetValueWithoutNotify(selected.Scale);
        }

        // A chip draws its shape with a canvas child: the button carries no text, so nothing measures it.
        private Button ShapeChip(ShapeId shape, bool selected, Action onClick, float rotation = 0f,
            bool mirror = false)
        {
            var chip = new Button();
            chip.AddToClassList("avatar-hub-shape-chip");
            chip.EnableInClassList("avatar-hub-chip--on", selected);

            var canvas = new ShapePreviewCanvas(_chipStyle);
            canvas.AddToClassList("avatar-hub-shape-canvas");
            var geometry = AvatarSkinShapes.Geometry(_working, shape);
            if (geometry != null)
            {
                // As the avatar draws the piece: mirrored, then turned counter-clockwise.
                var turn = Quaternion.Euler(0f, 0f, rotation);
                var triangles = new List<(Vector2, Vector2, Vector2)>();
                var vertices = geometry.Vertices;
                var indices = geometry.Indices;
                for (var t = 0; t + 2 < indices.Count; t += 3)
                {
                    Vector2 Corner(int k)
                    {
                        var vertex = vertices[indices[t + k]];
                        return turn * new Vector2(mirror ? -vertex.X : vertex.X, vertex.Y);
                    }

                    triangles.Add((Corner(0), Corner(1), Corner(2)));
                }

                canvas.SetTriangles(triangles);
            }

            chip.Add(canvas);
            OnClick(chip, onClick);
            return chip;
        }

        // Saving

        private void QueueSave()
        {
            _saveDelay?.Cancel();
            _saveDelay?.Dispose();
            _saveDelay = new CancellationTokenSource();
            SaveLaterAsync(_saveDelay.Token).Forget();
        }

        private async UniTaskVoid SaveLaterAsync(CancellationToken token)
        {
            if (await UniTask.Delay(SaveDelayMs, cancellationToken: token).SuppressCancellationThrow()) return;
            FlushSave();
        }

        private void FlushSave()
        {
            if (_saveDelay == null) return;
            _saveDelay.Dispose();
            _saveDelay = null;
            if (AvatarSkinEditing.FirstError(_working) == null) _skins.SaveActive(_working.Copy()).Forget();
        }
    }
}
