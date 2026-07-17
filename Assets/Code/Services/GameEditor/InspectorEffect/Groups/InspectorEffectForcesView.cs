using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.InspectorEffect.Groups
{
    /// <summary>
    /// EffectObject.Forces group - one row per field, each an existing IFloat/IVector2/IVector3
    /// "Value" composite (same FloatValueView/Vector2ValueView/Vector3ValueView used for
    /// Position/Scale/etc. keyframes) since every Forces field is already a plain polymorphic
    /// Value on the SDK side - no bespoke widget needed. See InspectorEffectView (tab root) for
    /// the Bind/Unbind lifecycle this is driven by.
    /// </summary>
    public class InspectorEffectForcesView : IDisposable
    {
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;

        private readonly Foldout _foldout;
        private readonly List<IDisposable> _disposables = new(16);

        private readonly FloatValueView _startGravityMin;
        private readonly FloatValueView _startGravityMax;
        private readonly Vector2ValueView _startVelocityMin;
        private readonly Vector2ValueView _startVelocityMax;
        private readonly FloatValueView _startAngularVelocityMin;
        private readonly FloatValueView _startAngularVelocityMax;
        private readonly Vector2ValueView _linearVelocity;
        private readonly Vector2ValueView _linearForce;
        private readonly Vector3ValueView _orbitalVelocity;
        private readonly Vector3ValueView _orbitalCenterOffset;
        private readonly FloatValueView _velocitySpeed;

        private EffectObject _object;
        public bool IsBind => _object != null;

        public InspectorEffectForcesView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData)
        {
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _foldout = root.Q<Foldout>("effect-forces-foldout");

            _startGravityMin = CreateFloat(root, "effect-forces-start-gravity-min", settings, typeof(OpLevelObjectEffectStartGravityMin));
            _startGravityMax = CreateFloat(root, "effect-forces-start-gravity-max", settings, typeof(OpLevelObjectEffectStartGravityMax));
            _startVelocityMin = CreateVector2(root, "effect-forces-start-velocity-min", settings, typeof(OpLevelObjectEffectStartVelocityMin));
            _startVelocityMax = CreateVector2(root, "effect-forces-start-velocity-max", settings, typeof(OpLevelObjectEffectStartVelocityMax));
            _startAngularVelocityMin = CreateFloat(root, "effect-forces-start-angular-velocity-min", settings, typeof(OpLevelObjectEffectStartAngularVelocityMin));
            _startAngularVelocityMax = CreateFloat(root, "effect-forces-start-angular-velocity-max", settings, typeof(OpLevelObjectEffectStartAngularVelocityMax));
            _linearVelocity = CreateVector2(root, "effect-forces-linear-velocity", settings, typeof(OpLevelObjectEffectLinearVelocity));
            _linearForce = CreateVector2(root, "effect-forces-linear-force", settings, typeof(OpLevelObjectEffectLinearForce));
            _orbitalVelocity = CreateVector3(root, "effect-forces-orbital-velocity", settings, typeof(OpLevelObjectEffectOrbitalVelocity));
            _orbitalCenterOffset = CreateVector3(root, "effect-forces-orbital-center-offset", settings, typeof(OpLevelObjectEffectOrbitalCenterOffset));
            _velocitySpeed = CreateFloat(root, "effect-forces-velocity-speed", settings, typeof(OpLevelObjectEffectVelocitySpeed));

            _foldout.style.display = DisplayStyle.None;
        }

        private FloatValueView CreateFloat(VisualElement root, string containerName, EditorSettings settings, Type operationType)
        {
            var view = new FloatValueView(settings.FloatValueViewTemplate, settings.DirtyFieldDelay) { style = { flexGrow = 1 } };
            root.Q<VisualElement>(containerName).Add(view);
            _disposables.Add(view.ValueChanged.Subscribe(value => Execute(operationType, value)));
            return view;
        }
        private Vector2ValueView CreateVector2(VisualElement root, string containerName, EditorSettings settings, Type operationType)
        {
            var view = new Vector2ValueView(settings.Vector2ValueViewTemplate, settings.DirtyFieldDelay) { style = { flexGrow = 1 } };
            root.Q<VisualElement>(containerName).Add(view);
            _disposables.Add(view.ValueChanged.Subscribe(value => Execute(operationType, value)));
            return view;
        }
        private Vector3ValueView CreateVector3(VisualElement root, string containerName, EditorSettings settings, Type operationType)
        {
            var view = new Vector3ValueView(settings.Vector3ValueViewTemplate, settings.DirtyFieldDelay) { style = { flexGrow = 1 } };
            root.Q<VisualElement>(containerName).Add(view);
            _disposables.Add(view.ValueChanged.Subscribe(value => Execute(operationType, value)));
            return view;
        }

        private void Execute<TValue>(Type operationType, TValue value)
        {
            if (!IsBind) return;
            var operation = (EditObjectOperation<TValue, EffectObject>)_operationPool.Get(operationType);
            operation.Init(_object.ObjectId, value);
            _editor.Execute(operation, _gameData);
        }

        public void Bind(EffectObject obj)
        {
            _object = obj;
            _foldout.style.display = DisplayStyle.Flex;
            Refresh();
        }
        public void Refresh()
        {
            if (!IsBind) return;
            _startGravityMin.Bind(_object.Forces.StartGravityMin);
            _startGravityMax.Bind(_object.Forces.StartGravityMax);
            _startVelocityMin.Bind(_object.Forces.StartVelocityMin);
            _startVelocityMax.Bind(_object.Forces.StartVelocityMax);
            _startAngularVelocityMin.Bind(_object.Forces.StartAngularVelocityMin);
            _startAngularVelocityMax.Bind(_object.Forces.StartAngularVelocityMax);
            _linearVelocity.Bind(_object.Forces.LinearVelocity);
            _linearForce.Bind(_object.Forces.LinearForce);
            _orbitalVelocity.Bind(_object.Forces.OrbitalVelocity);
            _orbitalCenterOffset.Bind(_object.Forces.OrbitalCenterOffset);
            _velocitySpeed.Bind(_object.Forces.VelocitySpeed);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            _object = null;
            _foldout.style.display = DisplayStyle.None;
            _startGravityMin.Unbind();
            _startGravityMax.Unbind();
            _startVelocityMin.Unbind();
            _startVelocityMax.Unbind();
            _startAngularVelocityMin.Unbind();
            _startAngularVelocityMax.Unbind();
            _linearVelocity.Unbind();
            _linearForce.Unbind();
            _orbitalVelocity.Unbind();
            _orbitalCenterOffset.Unbind();
            _velocitySpeed.Unbind();
        }

        public void Dispose()
        {
            foreach (var d in _disposables) d.Dispose();
            _startGravityMin.Dispose();
            _startGravityMax.Dispose();
            _startVelocityMin.Dispose();
            _startVelocityMax.Dispose();
            _startAngularVelocityMin.Dispose();
            _startAngularVelocityMax.Dispose();
            _linearVelocity.Dispose();
            _linearForce.Dispose();
            _orbitalVelocity.Dispose();
            _orbitalCenterOffset.Dispose();
            _velocitySpeed.Dispose();
        }
    }
}
