using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.InspectorEffect.Groups;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Modal editor for a single Effect resource's full field set - unlike ThemeEditorView's
    /// hand-rolled grid-with-local-copy, this reuses the exact same
    /// InspectorEffectConfig/Core/Forces/Shape/Angle/Scale/ColorView classes the Object
    /// Inspector's "Effect" tab uses (InspectorEffectView), instantiated a second time against
    /// this modal's own UXML root. Every field commit still goes straight through
    /// OpLevelObjectEffectXxx (EffectId-keyed) with its own undo step, live, the same as the
    /// Inspector - so there is nothing to locally draft/discard here, unlike Theme's single
    /// atomic Save. Open() only ever binds an EffectId that already exists in
    /// Level.Resources.Effects - LevelEffectsView creates the resource via
    /// LevelEffectsService.AddEffect first, then opens this already bound to the new id.
    /// </summary>
    public class EffectEditorView : View
    {
        private readonly LevelEditor _editor;

        private readonly Label _effectIdLabel;
        private readonly Button _close;

        private readonly InspectorEffectConfigView _configView;
        private readonly InspectorEffectCoreView _coreView;
        private readonly InspectorEffectForcesView _forcesView;
        private readonly InspectorEffectShapeView _shapeView;
        private readonly InspectorEffectAngleView _angleView;
        private readonly InspectorEffectScaleView _scaleView;
        private readonly InspectorEffectColorView _colorView;

        private readonly CompositeDisposable _disposables = new(4);
        private EffectId _effectId = EffectId.Null;
        private bool IsBound => _effectId != EffectId.Null;

        public EffectEditorView(GameData gameData, LevelEditor editor, OperationPool operationPool, EditorSettings settings,
            RegistryManager registryManager, TextureSelectorView textureSelector, CurveEditorView curveEditor,
            GradientEditorView gradientEditor, ThemeRefSelectorView themeRefSelector, VisualElement root) : base(root)
        {
            _editor = editor;

            _effectIdLabel = Root.Q<Label>("effect-editor-effect-id");
            _close = Root.Q<Button>("close");

            _configView = new InspectorEffectConfigView(root, settings, editor, operationPool, gameData);
            _coreView = new InspectorEffectCoreView(root, settings, registryManager, textureSelector, editor, operationPool, gameData);
            _forcesView = new InspectorEffectForcesView(root, settings, editor, operationPool, gameData);
            _shapeView = new InspectorEffectShapeView(root, settings, editor, operationPool, gameData);
            _angleView = new InspectorEffectAngleView(root, settings, editor, operationPool, gameData, curveEditor);
            _scaleView = new InspectorEffectScaleView(root, settings, editor, operationPool, gameData, curveEditor);
            _colorView = new InspectorEffectColorView(root, settings, editor, operationPool, gameData, gradientEditor, themeRefSelector);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.SubscribeCallback<ClickEvent>(OnCloseClicked).AddTo(_disposables);
            _editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _configView.Dispose();
            _coreView.Dispose();
            _forcesView.Dispose();
            _shapeView.Dispose();
            _angleView.Dispose();
            _scaleView.Dispose();
            _colorView.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            UnbindCurrent();
        }

        /// <summary> Opens the modal bound to an already-existing effect resource. </summary>
        public void Open(EffectId effectId)
        {
            _effectId = effectId;
            _effectIdLabel.text = $"Effect Id: {effectId.value}";

            _configView.Bind(effectId);
            _coreView.Bind(effectId);
            _forcesView.Bind(effectId);
            _shapeView.Bind(effectId);
            _angleView.Bind(effectId);
            _scaleView.Bind(effectId);
            _colorView.Bind(effectId);

            Show();
        }

        private void UnbindCurrent()
        {
            if (!IsBound) return;
            _effectId = EffectId.Null;

            _configView.Unbind();
            _coreView.Unbind();
            _forcesView.Unbind();
            _shapeView.Unbind();
            _angleView.Unbind();
            _scaleView.Unbind();
            _colorView.Unbind();
        }

        private void OnOperationApplied(LevelEditorOperation operation)
        {
            if (!IsBound) return;
            _configView.Refresh();
            _coreView.Refresh();
            _forcesView.Refresh();
            _shapeView.Refresh();
            _angleView.Refresh();
            _scaleView.Refresh();
            _colorView.Refresh();
        }

        private void OnCloseClicked(ClickEvent evt) => Hide();
    }
}
