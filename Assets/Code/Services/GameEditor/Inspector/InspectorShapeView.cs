using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged.Resources;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorShapeView : BaseInspectorObjectView<ShapeObject>
    {
        private readonly RegistryManager _registryManager;
        private readonly GameResources _gameResources;
        private readonly TextureSelectorView _textureSelector;

        // One picker instance serves both rows. A shape and a hitbox are the same kind of value and
        // resolve against the same two collections, so a second selector would only be able to show
        // the same grid twice.
        private readonly ShapeSelectorView _shapeSelector;

        private readonly Foldout _foldout;

        private readonly Button _textureId;
        private readonly Image _texturePreview;

        private readonly DropdownField _shaderType;
        private readonly TextField _shaderResolved;

        private readonly Button _shapeId;
        private readonly ShapePreviewCanvas _shapePreview;

        private readonly Button _collisionActive;
        private readonly Button _collisionId;
        private readonly ShapePreviewCanvas _collisionPreview;

        // Remembers the last enabled ShapeId while collision is toggled off, so re-enabling
        // restores it instead of always falling back to Null. Reset on every (re)bind since a
        // freshly bound object's disabled ShapeId doesn't carry any prior "was enabled" value.
        // Unlike the old int-based ShapeId, there's no compile-time-stable "default shape" id to
        // fall back to anymore (game-defined shapes each get their own author-assigned Guid) - an
        // object enabling collision with nothing cached still needs an explicit pick via the
        // collider selector.
        private ShapeId _cachedColliderId = ShapeId.Null;

        private readonly OverrideToggle _textureIdOverride;
        private readonly OverrideToggle _shapeIdOverride;
        private readonly OverrideToggle _colliderIdOverride;
        private readonly OverrideToggle _shaderTypeOverride;

        public InspectorShapeView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, RegistryManager registryManager, GameResources gameResources,
            TextureSelectorView textureSelector, ShapeSelectorView shapeSelector,
            VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _registryManager = registryManager;
            _gameResources = gameResources;
            _textureSelector = textureSelector;
            _shapeSelector = shapeSelector;

            _foldout = root.Q<Foldout>("inspector-shape-foldout");

            _textureId = root.Q<Button>("inspector-texture-id");
            _texturePreview = root.Q<Image>("inspector-texture-preview");

            _shaderType = root.Q<DropdownField>("inspector-shape-shader");
            _shaderResolved = root.Q<TextField>("inspector-shape-shader-resolved");

            _shapeId = root.Q<Button>("inspector-shape-id");
            _shapePreview = new ShapePreviewCanvas(editorSettings);
            _shapePreview.style.width = Length.Percent(100);
            _shapePreview.style.height = Length.Percent(100);
            root.Q<VisualElement>("inspector-shape-preview").Add(_shapePreview);

            _collisionActive = root.Q<Button>("inspector-collision");
            _collisionId = root.Q<Button>("inspector-collision-id");

            _collisionPreview = new ShapePreviewCanvas(editorSettings);
            _collisionPreview.style.width = Length.Percent(100);
            _collisionPreview.style.height = Length.Percent(100);
            root.Q<VisualElement>("inspector-collision-preview").Add(_collisionPreview);

            _textureIdOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-texture-id-override"), Names.TextureResourceId);
            _shapeIdOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-shape-id-override"), Names.ShapeId);
            _colliderIdOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-collision-id-override"), Names.ColliderId);
            _shaderTypeOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-shape-shader-override"), Names.Shader);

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
            _shapeId.SubscribeCallback<ClickEvent>(OnShapeIdClicked).AddTo(BindDisposables);
            _collisionActive.SubscribeCallback<ClickEvent>(OnCollisionActiveClicked).AddTo(BindDisposables);
            _collisionId.SubscribeCallback<ClickEvent>(OnCollisionIdClicked).AddTo(BindDisposables);
            _shaderType.SubscribeCallbackValue(OnShaderTypeChanged).AddTo(BindDisposables);
            Editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(BindDisposables);
        }
        protected override void UnbindImpl()
        {
        }

        private void OnOperationApplied(LevelEditorOperation operation) => RefreshFields();

        private void RefreshFields()
        {
            // "(none)" rather than TextureResourceId=0: no image is the DEFAULT state of a shape now,
            // so this row reads as an ordinary value, matching the shape/collider rows' own wording.
            _textureId.text = Object.TextureResourceId.IsValid()
                ? Object.TextureResourceId.ToString() : "(none)";

            if (_registryManager.Textures.Indexes.TryGetValue(Object.TextureResourceId, out var entry))
            {
                var uv = entry.UV; // (scale.x, scale.y, offset.z, offset.w) — see TextureRegistry.Register

                // Every game-defined texture preset shares the SAME atlas Texture (see
                // RegistryManager.RegisterGameDefined) and only differs by `uv` - re-assigning the
                // identical Texture reference doesn't reliably repaint the Image's UV-mapped mesh,
                // so force a real "changed" transition by clearing it first.
                _texturePreview.image = null;
                _texturePreview.image = entry.Texture;
                _texturePreview.uv = new Rect(uv.z, uv.w, uv.x, uv.y);
            }
            else
            {
                _texturePreview.image = null;
            }

            _shapeId.text = ShapePreviewUtils.GetDisplayName(_gameResources, GameData, Object.ShapeId);
            _shapePreview.SetTriangles(ShapePreviewUtils.GetTriangles(_gameResources, GameData, Object.ShapeId));

            _collisionActive.style.backgroundImage = Object.ColliderId.IsEnabled()
                ? EditorSettings.CollisionEnable : EditorSettings.CollisionDisable;
            _collisionId.text = ShapePreviewUtils.GetDisplayName(_gameResources, GameData, Object.ColliderId);
            _collisionPreview.SetTriangles(ShapePreviewUtils.GetTriangles(_gameResources, GameData, Object.ColliderId));

            _shaderType.SetValueWithoutNotify(_shaderType.choices[(int)Object.ShaderType]);
            _shaderResolved.SetValueWithoutNotify(DescribeResolvedShader());

            _textureIdOverride.Refresh(Object.ObjectId);
            _shapeIdOverride.Refresh(Object.ObjectId);
            _colliderIdOverride.Refresh(Object.ObjectId);
            _shaderTypeOverride.Refresh(Object.ObjectId);
        }

        // Read back from the SAME native map the render path reads (ShapeInstances.Shaders), never
        // re-derived here. This row exists to answer "what did Auto decide?", and a second copy of
        // that decision could disagree with the pixels - which is the exact confusion it is meant to
        // remove. An object with no entry is one Prefab Mode is showing from a template, which has
        // no LevelState of its own; there is nothing to report rather than something to guess.
        private string DescribeResolvedShader()
        {
            if (Object.ShaderType != ShaderType.Auto) return Object.ShaderType.ToString();

            ref var levelState = ref GameData.LevelState;
            if (!levelState.Initialized) return "Auto";
            if (!levelState.ShapeInstances.Shaders.TryGetValue(Object.ObjectId, out var isOpaque)) return "Auto";

            return isOpaque ? "Auto → Opaque" : "Auto → Transparent";
        }

        private void OnShaderTypeChanged(ChangeEvent<string> evt)
        {
            var shaderType = (ShaderType)_shaderType.index;
            if (shaderType == Object.ShaderType) return;

            var operation = OperationPool.Get<OpLevelObjectShaderType>();
            operation.Init(Object.ObjectId, shaderType);
            Editor.Execute(operation, GameData);
        }

        // Null is legal and is what a fresh object carries: the shape supplies the silhouette, the
        // texture only paints it, so "no image" has to be reachable back from the picker as well.
        private void OnTextureIdClicked(ClickEvent evt)
        {
            _textureSelector.Open(Object.TextureResourceId, OnTexturePicked, allowNone: true);
        }
        private void OnTexturePicked(TextureResourceId textureResourceId)
        {
            if (textureResourceId == Object.TextureResourceId) return;

            var operation = OperationPool.Get<OpLevelObjectTextureId>();
            operation.Init(Object.ObjectId, textureResourceId);
            Editor.Execute(operation, GameData);
        }

        private void OnCollisionActiveClicked(ClickEvent evt)
        {
            var operation = OperationPool.Get<OpLevelObjectColliderId>();

            ShapeId colliderId;
            if (Object.ColliderId.IsEnabled())
            {
                _cachedColliderId = Object.ColliderId; // remember before disabling
                colliderId = ShapeId.Null;
            }
            else
            {
                colliderId = _cachedColliderId; // restore whatever was active before disabling
            }

            operation.Init(Object.ObjectId, colliderId);
            Editor.Execute(operation, GameData);
        }

        // Null is offered in the picker as well as through the collision toggle next to it: the
        // toggle is the shortcut that remembers what to restore, picking None is the explicit
        // "this object is decoration" - both write the same ShapeId.Null.
        private void OnCollisionIdClicked(ClickEvent evt)
        {
            _shapeSelector.Open(Object.ColliderId, OnColliderPicked, allowNone: true,
                title: ShapeSelectorView.ColliderTitle);
        }
        private void OnColliderPicked(ShapeId colliderId)
        {
            if (colliderId == Object.ColliderId) return;

            _cachedColliderId = colliderId;

            var operation = OperationPool.Get<OpLevelObjectColliderId>();
            operation.Init(Object.ObjectId, colliderId);
            Editor.Execute(operation, GameData);
        }

        // None is legal here too, and means something different from the collision row's None: this
        // object is not drawn at all. Paired with a real ColliderId that is exactly how an invisible
        // hitbox is authored, so the picker must offer it rather than force a silhouette.
        private void OnShapeIdClicked(ClickEvent evt)
        {
            _shapeSelector.Open(Object.ShapeId, OnShapePicked, allowNone: true);
        }
        private void OnShapePicked(ShapeId shapeId)
        {
            if (shapeId == Object.ShapeId) return;

            var operation = OperationPool.Get<OpLevelObjectShapeId>();
            operation.Init(Object.ObjectId, shapeId);
            Editor.Execute(operation, GameData);
        }

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}
