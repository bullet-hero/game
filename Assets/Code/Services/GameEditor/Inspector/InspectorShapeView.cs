using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.Core;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.GameEditor;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Primitives;
using BH.SDK.Models;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.ShapeMesh;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;
using UnityEngine;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorShapeView : BaseInspectorObjectView<ShapeObject>
    {
        private readonly RegistryManager _registryManager;
        private readonly GameResources _gameResources;
        // The shape picker answers two questions on two adjacent Inspector rows, so each names the
        // one it is asking - a collider row headed "Select Shape" reads as the wrong field being
        // edited. The constant lived on ShapeSelectorView before that view was replaced.
        private const string ColliderTitleKey = "editor_picker_select-collider";

        private readonly FileLoaderService _fileLoader;
        private readonly SearchPickerView _picker;
        private readonly LibraryPickStaging _libraryPicks;
        private readonly ReferenceNameService _names;

        // One picker instance serves both rows. A shape and a hitbox are the same kind of value and
        // resolve against the same two collections, so a second selector would only be able to show
        // the same grid twice.


        private readonly Foldout _foldout;

        private readonly Button _textureId;
        private readonly Image _texturePreview;

        private readonly DropdownField _shaderType;
        private readonly TextField _shaderResolved;

        private readonly Button _shapeLink;
        private readonly Button _shapeId;
        private readonly ShapePreviewCanvas _shapePreview;

        private readonly Button _collisionActive;
        private readonly Button _collisionId;
        private readonly ShapePreviewCanvas _collisionPreview;

        // The last enabled ShapeId while collision is off, reset on every bind. There is no stable default
        // shape id (game-defined shapes carry author-assigned guids), so enabling with nothing cached needs a
        // pick.
        private ShapeId _cachedColliderId = ShapeId.Null;

        // The auto-bind mode is a PREFERENCE rather than anything about the bound object, so
        // the write goes through the same DebounceSave + SettingsChanged pair every other
        // settings edit takes instead of touching settings.json on each click.
        private readonly AsyncRunner _settingsSaveRunner;

        private readonly OverrideToggle _textureIdOverride;
        private readonly OverrideToggle _shapeIdOverride;
        private readonly OverrideToggle _colliderIdOverride;
        private readonly OverrideToggle _shaderTypeOverride;

        public InspectorShapeView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, RegistryManager registryManager, GameResources gameResources,
            SearchPickerView picker, ReferenceNameService names, FileLoaderService fileLoader, ILocalizedText loc,
            LibraryPickStaging libraryPicks, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, loc, root)
        {
            _libraryPicks = libraryPicks;
            _registryManager = registryManager;
            _gameResources = gameResources;
            _picker = picker;
            _names = names;
            _fileLoader = fileLoader;
            _settingsSaveRunner = new AsyncRunner(SaveSettings);

            _foldout = root.Q<Foldout>("inspector-shape-foldout");

            _textureId = root.Q<Button>("inspector-texture-id");
            _texturePreview = root.Q<Image>("inspector-texture-preview");

            _shaderType = root.Q<DropdownField>("inspector-shape-shader");
            _shaderResolved = root.Q<TextField>("inspector-shape-shader-resolved");

            _shapeLink = root.Q<Button>("inspector-shape-link");
            _shapeId = root.Q<Button>("inspector-shape-id");
            _shapePreview = new ShapePreviewCanvas(editorSettings.ShapeEditor);
            _shapePreview.style.width = Length.Percent(100);
            _shapePreview.style.height = Length.Percent(100);
            root.Q<VisualElement>("inspector-shape-preview").Add(_shapePreview);

            _collisionActive = root.Q<Button>("inspector-collision");
            _collisionId = root.Q<Button>("inspector-collision-id");

            _collisionPreview = new ShapePreviewCanvas(editorSettings.ShapeEditor);
            _collisionPreview.style.width = Length.Percent(100);
            _collisionPreview.style.height = Length.Percent(100);
            root.Q<VisualElement>("inspector-collision-preview").Add(_collisionPreview);

            _textureIdOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-texture-id-override"), ModificationFields.TextureResourceId);
            _shapeIdOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-shape-id-override"), ModificationFields.ShapeId);
            _colliderIdOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-collision-id-override"), ModificationFields.ColliderId);
            _shaderTypeOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-shape-shader-override"), ModificationFields.Shader);

            Hide();
        }

        protected override void BindImpl()
        {
            // Seed from the bound object's own collider when it's already enabled; otherwise there's
            // nothing to fall back to (see field doc comment) - enabling collision on such an object
            // still requires picking a shape via the collider selector.
            _cachedColliderId = Object.ColliderId.IsEnabled() ? Object.ColliderId : ShapeId.Null;
            RefreshFields();
            _textureId.SubscribeCallback<ClickEvent>(OnTextureIdClicked).AddTo(BindDisposables);
            _shapeLink.SubscribeCallback<ClickEvent>(OnShapeLinkClicked).AddTo(BindDisposables);
            _shapeId.SubscribeCallback<ClickEvent>(OnShapeIdClicked).AddTo(BindDisposables);
            _collisionActive.SubscribeCallback<ClickEvent>(OnCollisionActiveClicked).AddTo(BindDisposables);
            _collisionId.SubscribeCallback<ClickEvent>(OnCollisionIdClicked).AddTo(BindDisposables);
            _shaderType.SubscribeCallbackValue(OnShaderTypeChanged).AddTo(BindDisposables);
            RefreshOnEveryEdit(RefreshFields);

            // The same preference is editable from the Settings screen, and that one is a plain
            // C# event rather than a Subject - so it is subscribed by hand and dropped here.
            GameData.OnSettingsChanged += OnSettingsChanged;
        }
        protected override void UnbindImpl()
        {
            GameData.OnSettingsChanged -= OnSettingsChanged;
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _settingsSaveRunner.Dispose();
        }

        private void RefreshFields()
        {
            // Pushed before the guard below: the link toggle is a MODE, not a value of the
            // bound objects, so it reads the same with one object bound, with ten, or with none.
            RefreshLinkToggle();

            var objects = Objects;
            if (objects.Count == 0) return;

            // Each of the three id rows is a Button standing in for a value, so a disagreement shows
            // as a dash in the button's own text - and the preview beside it clears, because a
            // preview of the representative would read as "this is what they all are".
            var textureAgrees = MixedValue.AllEqual(objects, o => o.TextureResourceId);
            var shapeAgrees = MixedValue.AllEqual(objects, o => o.ShapeId);
            var colliderAgrees = MixedValue.AllEqual(objects, o => o.ColliderId);

            // "None" rather than an id: no image is the DEFAULT state of a shape now, so this row
            // reads as an ordinary value - and all three rows share one format (ReferenceNameService).
            MixedValueUI.Write(_textureId, !textureAgrees, _names.Format(Loc.Get("field_common_texture"), Object.TextureResourceId));

            if (!textureAgrees)
            {
                _texturePreview.image = null;
            }
            else if (_registryManager.Textures.Indexes.TryGetValue(Object.TextureResourceId, out var entry))
            {
                var uv = entry.UV; // (scale.x, scale.y, offset.z, offset.w) - see TextureRegistry.Register

                // Game-defined textures share ONE atlas Texture and differ only by uv: re-assigning the same
                // reference does not repaint the Image, so it is cleared first.
                _texturePreview.image = null;
                _texturePreview.image = entry.Texture;
                _texturePreview.uv = new Rect(uv.z, uv.w, uv.x, uv.y);
            }
            else
            {
                _texturePreview.image = null;
            }

            MixedValueUI.Write(_shapeId, !shapeAgrees, _names.Format(Loc.Get("field_common_shape"), Object.ShapeId));
            _shapePreview.SetTriangles(shapeAgrees
                ? ShapePreviewUtils.GetTriangles(_gameResources, GameData, Object.ShapeId)
                : null);

            // Three readings with several objects: all on, all off, split. The split gets the disabled icon
            // plus the mixed class; a third icon would be a design decision this row does not own.
            var collisionOn = MixedValue.TryGetCommon(objects, o => o.ColliderId.IsEnabled(), out var anyCollision)
                ? anyCollision
                : false;
            _collisionActive.style.backgroundImage = new StyleBackground(Background.FromVectorImage(
                collisionOn ? EditorSettings.Icons.CollisionEnable : EditorSettings.Icons.CollisionDisable));
            MixedValueUI.Set(_collisionActive,
                !MixedValue.AllEqual(objects, o => o.ColliderId.IsEnabled()));

            MixedValueUI.Write(_collisionId, !colliderAgrees, _names.Format(Loc.Get("field_common_collision"), Object.ColliderId));
            _collisionPreview.SetTriangles(colliderAgrees
                ? ShapePreviewUtils.GetTriangles(_gameResources, GameData, Object.ColliderId)
                : null);

            var shaderAgrees = MixedValue.TryGetCommon(objects, o => o.ShaderType, out var commonShader);
            _shaderType.SetValueWithoutNotify(_shaderType.choices[(int)commonShader]);
            MixedValueUI.Set(_shaderType, !shaderAgrees);

            // The resolved row answers "what did Auto decide for THIS object" - a selection that
            // resolved differently has no single answer, and guessing one is the exact confusion
            // this row exists to remove.
            var resolved = DescribeResolvedShader();
            var resolvedAgrees = MixedValue.AllEqual(objects, DescribeResolvedShader);
            MixedValueUI.Write(_shaderResolved, !resolvedAgrees, resolved);

            _textureIdOverride.Refresh(ObjectIds);
            _shapeIdOverride.Refresh(ObjectIds);
            _colliderIdOverride.Refresh(ObjectIds);
            _shaderTypeOverride.Refresh(ObjectIds);
        }

        // Read back from the SAME native map the renderer reads (ShapeInstances.Shaders), never re-derived.
        // An object with no entry is shown from a template, which has no LevelState: nothing to report.
        private string DescribeResolvedShader() => DescribeResolvedShader(Object);

        private string DescribeResolvedShader(ShapeObject obj)
        {
            // The ARROW says "Auto resolved to this", so both halves are enum members and what
            // sits between them is punctuation - which is why this composes two localized names
            // rather than taking a phrase of its own.
            var auto = Localized(ShaderType.Auto);
            if (obj == null) return auto;
            if (obj.ShaderType != ShaderType.Auto) return Localized(obj.ShaderType);

            ref var levelState = ref GameData.LevelState;
            if (!levelState.Initialized) return auto;
            if (!levelState.ShapeInstances.Shaders.TryGetValue(obj.ObjectId, out var isOpaque))
                return auto;

            return auto + " → " + Localized(isOpaque ? ShaderType.Opaque : ShaderType.Transparent);
        }

        private void OnShaderTypeChanged(ChangeEvent<string> evt)
        {
            var shaderType = (ShaderType)_shaderType.index;
            ExecuteForAll<OpLevelObjectShaderType>((operation, obj) =>
            {
                if (obj.ShaderType == shaderType) return false;
                operation.Init(obj.ObjectId, shaderType);
                return true;
            });
        }

        // Null is legal and is what a fresh object carries: the shape supplies the silhouette, the
        // texture only paints it, so "no image" has to be reachable back from the picker as well.
        private void OnTextureIdClicked(ClickEvent evt)
        {
            _picker.Open(SearchPickerRequest.For(SearchDomain.Texture,
                SearchPayload.Of(Object.TextureResourceId),
                payload => OnTexturePicked(payload.AsTextureResourceId()),
                extraOptions: new[]
                {
                    new SearchFixedOption("editor_search-option_none", SearchPayload.Of(TextureResourceId.Null),
                        !Object.TextureResourceId.IsValid(), "editor_search-option_unpainted-shape"),
                }));
        }
        private void OnTexturePicked(TextureResourceId textureResourceId)
        {
            ExecuteForAll<OpLevelObjectTextureId>((operation, obj) =>
            {
                if (obj.TextureResourceId == textureResourceId) return false;
                operation.Init(obj.ObjectId, textureResourceId);
                return true;
            });
        }

        // With several objects the toggle follows the REPRESENTATIVE, so one click means one thing for the
        // whole selection and "off" also reaches the objects that were already off.
        private void OnCollisionActiveClicked(ClickEvent evt)
        {
            var disabling = Object.ColliderId.IsEnabled();
            if (disabling) _cachedColliderId = Object.ColliderId; // remember before disabling

            var target = disabling ? ShapeId.Null : _cachedColliderId;
            ExecuteForAll<OpLevelObjectColliderId>((operation, obj) =>
            {
                if (obj.ColliderId == target) return false;
                operation.Init(obj.ObjectId, target);
                return true;
            });
        }

        // Null is offered in the picker as well as through the collision toggle next to it: the
        // toggle is the shortcut that remembers what to restore, picking None is the explicit
        // "this object is decoration" - both write the same ShapeId.Null.
        private void OnCollisionIdClicked(ClickEvent evt)
        {
            _picker.Open(SearchPickerRequest.For(SearchDomain.Shape,
                SearchPayload.Of(Object.ColliderId),
                payload => OnColliderPicked(payload.AsShapeId()),
                Loc.Get(ColliderTitleKey),
                new[]
                {
                    new SearchFixedOption("editor_search-option_none", SearchPayload.Of(ShapeId.Null),
                        !Object.ColliderId.IsEnabled(), "editor_search-option_no-collider"),
                }));
        }
        private void OnColliderPicked(ShapeId colliderId)
        {
            if (_libraryPicks.NeedsImport(colliderId))
            {
                PickColliderFromLibrary(colliderId).Forget();
                return;
            }

            _cachedColliderId = colliderId;
            ExecuteForAll<OpLevelObjectColliderId>((operation, obj) =>
            {
                if (obj.ColliderId == colliderId) return false;
                operation.Init(obj.ObjectId, colliderId);
                return true;
            });
        }

        // A library shape is imported in the same undo step as the assignment - see LibraryPickStaging.
        private async UniTaskVoid PickColliderFromLibrary(ShapeId picked)
        {
            using var builder = Editor.BeginGroup(OperationPool, GameData);
            if (await _libraryPicks.Stage(picked, builder) is not { } colliderId) return;

            _cachedColliderId = colliderId;
            var objects = Objects;
            for (var i = 0; i < objects.Count; i++)
            {
                var obj = objects[i];
                if (obj.ColliderId == colliderId) continue;
                builder.Add<OpLevelObjectColliderId>().Init(obj.ObjectId, colliderId);
            }

            builder.Commit();
        }

        private bool LinkEnabled => GameData.Settings.GameEditor.Interface.LinkColliderToShape;

        private void RefreshLinkToggle() => _shapeLink.SetCheckedPseudoState(LinkEnabled);

        private void OnSettingsChanged(UserSettings settings) => RefreshLinkToggle();

        // The toggle is repainted here rather than only from the save's own SettingsChanged, since
        // that one lands a debounce later and a button that answers a click late reads as broken.
        private void OnShapeLinkClicked(ClickEvent evt)
        {
            var settings = GameData.Settings.GameEditor.Interface;
            settings.LinkColliderToShape = !settings.LinkColliderToShape;
            RefreshLinkToggle();
            _settingsSaveRunner.CallAsync();
        }

        private async UniTask SaveSettings(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                GameData.Settings, token: token);

            GameData.SettingsChanged();
        }

        // None is legal here too, and means something different from the collision row's None: this
        // object is not drawn at all. Paired with a real ColliderId that is exactly how an invisible
        // hitbox is authored, so the picker must offer it rather than force a silhouette.
        private void OnShapeIdClicked(ClickEvent evt)
        {
            _picker.Open(SearchPickerRequest.For(SearchDomain.Shape,
                SearchPayload.Of(Object.ShapeId),
                payload => OnShapePicked(payload.AsShapeId()),
                extraOptions: new[]
                {
                    new SearchFixedOption("editor_search-option_none", SearchPayload.Of(ShapeId.Null),
                        !Object.ShapeId.IsEnabled(), "editor_search-option_no-shape"),
                }));
        }
        // The one picker handler with its own group: with auto-bind a pick writes TWO operation types, one
        // undo step. The mode reads the picked value and the preference only, not the collision toggle.
        private void OnShapePicked(ShapeId shapeId)
        {
            if (_libraryPicks.NeedsImport(shapeId))
            {
                PickShapeFromLibrary(shapeId).Forget();
                return;
            }

            using var builder = Editor.BeginGroup(OperationPool, GameData);
            AddShapeEdits(builder, shapeId);
            builder.Commit();
        }

        // A library shape is imported in the same undo step as the assignment - see LibraryPickStaging.
        private async UniTaskVoid PickShapeFromLibrary(ShapeId picked)
        {
            using var builder = Editor.BeginGroup(OperationPool, GameData);
            if (await _libraryPicks.Stage(picked, builder) is not { } shapeId) return;

            AddShapeEdits(builder, shapeId);
            builder.Commit();
        }

        private void AddShapeEdits(GroupBuilder builder, ShapeId shapeId)
        {
            var bind = ColliderAutoBind.ShouldBind(LinkEnabled, shapeId);
            if (bind) _cachedColliderId = shapeId; // or the collision toggle restores a stale id

            var objects = Objects;
            for (var i = 0; i < objects.Count; i++)
            {
                var obj = objects[i];

                // The "already this value" check stays per target, exactly as ExecuteForEach
                // documents: hoisting it would suppress a legitimate "make them all this".
                var shape = builder.Add<OpLevelObjectShapeId>();
                if (obj.ShapeId == shapeId) builder.Discard(shape);
                else shape.Init(obj.ObjectId, shapeId);

                if (!bind) continue;

                var collider = builder.Add<OpLevelObjectColliderId>();
                if (obj.ColliderId == shapeId) builder.Discard(collider);
                else collider.Init(obj.ObjectId, shapeId);
            }
        }

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}
