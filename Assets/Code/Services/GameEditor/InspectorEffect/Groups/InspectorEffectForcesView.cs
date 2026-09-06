using BH.GameEditor.Base;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.GameEditor;
using BH.SDK.Models.Data;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using System.Collections.Generic;
using System;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorEffect.Groups
{
    /// <summary>
    /// EffectData.Forces group - one row per field, each an existing IFloat/IVector2/IVector3
    /// "Value" composite (same FloatValueView/Vector2ValueView/Vector3ValueView used for
    /// Position/Scale/etc. keyframes) since every Forces field is already a plain polymorphic
    /// Value on the SDK side - no bespoke widget needed. Bound by EffectId (resolved to
    /// EffectData via Level.Resources.Effects) rather than EffectObject. See InspectorEffectView
    /// (tab root) for the Bind/Unbind lifecycle this is driven by.
    /// </summary>
    public class InspectorEffectForcesView : IDisposable
    {
        // Rebuilt per view rather than shared: CreateDefaults hands out a fresh instance and
        // this one is only ever read from, but a shared default is one edit away from a bug.
        private readonly EffectObjectForces _defaults = EffectObjectForces.CreateDefaults();

        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;

        private readonly Foldout _foldout;
        private readonly List<IDisposable> _disposables = new(16);
        private readonly List<Action<GroupBuilder>> _resetAppliers = new();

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

        // The representative preset - what every READ shows. _effectIds is what edits fan out
        // over; the two agree whenever the selection holds a single preset, which is the
        // common case since one preset is usually shared by the whole group of objects using it.
        private EffectId _effectId = EffectId.Null;
        private readonly List<EffectId> _effectIds = new();
        private EffectData _draft;
        public bool IsBind { get; private set; }

        private readonly ILocalizedText _text;

        public InspectorEffectForcesView(VisualElement root, EditorSettings settings,
            LevelEditor editor, OperationPool operationPool, GameData gameData, ILocalizedText text)
        {
            _text = text;
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;

            _foldout = root.Q<Foldout>("effect-forces-foldout");

            _startGravityMin = CreateFloat(root, "effect-forces-start-gravity-min", settings, typeof(OpLevelObjectEffectStartGravityMin),
                "hint_editor_inspector-effect_forces-start-gravity-min", () => new FloatValue(EffectRules.Forces.StartGravityMin_Default));
            _startGravityMax = CreateFloat(root, "effect-forces-start-gravity-max", settings, typeof(OpLevelObjectEffectStartGravityMax),
                "hint_editor_inspector-effect_forces-start-gravity-max", () => new FloatValue(EffectRules.Forces.StartGravityMax_Default));
            _startVelocityMin = CreateVector2(root, "effect-forces-start-velocity-min", settings, typeof(OpLevelObjectEffectStartVelocityMin),
                "hint_editor_inspector-effect_forces-start-velocity-min",
                () => new Vector2Value(EffectRules.Forces.StartVelocityMin_X_Default, EffectRules.Forces.StartVelocityMin_Y_Default));
            _startVelocityMax = CreateVector2(root, "effect-forces-start-velocity-max", settings, typeof(OpLevelObjectEffectStartVelocityMax),
                "hint_editor_inspector-effect_forces-start-velocity-max",
                () => new Vector2Value(EffectRules.Forces.StartVelocityMax_X_Default, EffectRules.Forces.StartVelocityMax_Y_Default));
            _startAngularVelocityMin = CreateFloat(root, "effect-forces-start-angular-velocity-min", settings, typeof(OpLevelObjectEffectStartAngularVelocityMin),
                "hint_editor_inspector-effect_forces-start-angular-velocity-min", () => new FloatValue(EffectRules.Forces.StartAngularVelocityMin_Default));
            _startAngularVelocityMax = CreateFloat(root, "effect-forces-start-angular-velocity-max", settings, typeof(OpLevelObjectEffectStartAngularVelocityMax),
                "hint_editor_inspector-effect_forces-start-angular-velocity-max", () => new FloatValue(EffectRules.Forces.StartAngularVelocityMax_Default));
            _linearVelocity = CreateVector2(root, "effect-forces-linear-velocity", settings, typeof(OpLevelObjectEffectLinearVelocity),
                "hint_editor_inspector-effect_forces-linear-velocity",
                () => new Vector2Value(EffectRules.Forces.LinearVelocity_X_Default, EffectRules.Forces.LinearVelocity_Y_Default));
            _linearForce = CreateVector2(root, "effect-forces-linear-force", settings, typeof(OpLevelObjectEffectLinearForce),
                "hint_editor_inspector-effect_forces-linear-force",
                () => new Vector2Value(EffectRules.Forces.LinearForce_X_Default, EffectRules.Forces.LinearForce_Y_Default));
            _orbitalVelocity = CreateVector3(root, "effect-forces-orbital-velocity", settings, typeof(OpLevelObjectEffectOrbitalVelocity),
                "hint_editor_inspector-effect_forces-orbital-velocity",
                () => new Vector3Value(EffectRules.Forces.OrbitalVelocity_X_Default, EffectRules.Forces.OrbitalVelocity_Y_Default, EffectRules.Forces.OrbitalVelocity_Z_Default));
            _orbitalCenterOffset = CreateVector3(root, "effect-forces-orbital-center-offset", settings, typeof(OpLevelObjectEffectOrbitalCenterOffset),
                "hint_editor_inspector-effect_forces-orbital-center-offset",
                () => new Vector3Value(EffectRules.Forces.OrbitalCenterOffset_X_Default, EffectRules.Forces.OrbitalCenterOffset_Y_Default, EffectRules.Forces.OrbitalCenterOffset_Z_Default));
            _velocitySpeed = CreateFloat(root, "effect-forces-velocity-speed", settings, typeof(OpLevelObjectEffectVelocitySpeed),
                "hint_editor_inspector-effect_forces-velocity-speed", () => new FloatValue(EffectRules.Forces.VelocitySpeed_Default));

            // The group's `?` is authored in BOTH screens' markup and needs no wiring - a
            // HintWindowButton raises its own bubbling event. Only the reset beside it is resolved,
            // and tolerantly: a screen that forgot the row leaves the group working without it.
            var actions = InspectorRowActions.MoveActionsIntoHeader(_foldout, "effect-forces-actions");
            var groupReset = actions?.Q<Button>("effect-forces-reset");
            if (groupReset != null)
                groupReset.SubscribeCallback<ClickEvent>(_ => ResetGroup()).AddTo(_disposables);

            _foldout.style.display = DisplayStyle.None;
        }

        // Every field is declared once, with its operation, its hint and its default beside each
        // other - the same shape the audio inspector's FieldSpec has, spelled as arguments because
        // here the three value kinds are three different generic types.
        //
        // The default arrives as a FACTORY rather than as a value: these are polymorphic Values and
        // the model keeps whichever instance it is handed, so one shared object would put the same
        // reference into every preset the reset reaches.
        //
        // The hint key is a whole literal at the call site and never composed out of containerName,
        // even though it would be one line: LocalizationKeyAudit scans source for whole literals, so
        // a composed key can go missing from the string table with nothing failing.

        private FloatValueView CreateFloat(VisualElement root, string containerName, EditorSettings settings,
            Type operationType, string hintKey, Func<IFloat> defaultValue)
        {
            var view = new FloatValueView(settings.Templates.FloatValueView, _gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _text, ValueRange.Unbounded, "Effect.Forces") { style = { flexGrow = 1 } };
            root.Q<VisualElement>(containerName).Add(view);
            _disposables.Add(view.ValueChanged.Subscribe(value => Execute(operationType, value)));
            InspectorRowActions.WrapField(view, hintKey, () => ResetField(operationType, defaultValue()), _disposables);
            _resetAppliers.Add(group => Apply(group, operationType, defaultValue()));
            return view;
        }
        private Vector2ValueView CreateVector2(VisualElement root, string containerName, EditorSettings settings,
            Type operationType, string hintKey, Func<IVector2> defaultValue)
        {
            var view = new Vector2ValueView(settings.Templates.Vector2ValueView, _gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _text, ValueRange.Unbounded, "Effect.Forces") { style = { flexGrow = 1 } };
            root.Q<VisualElement>(containerName).Add(view);
            _disposables.Add(view.ValueChanged.Subscribe(value => Execute(operationType, value)));
            InspectorRowActions.WrapField(view, hintKey, () => ResetField(operationType, defaultValue()), _disposables);
            _resetAppliers.Add(group => Apply(group, operationType, defaultValue()));
            return view;
        }
        private Vector3ValueView CreateVector3(VisualElement root, string containerName, EditorSettings settings,
            Type operationType, string hintKey, Func<IVector3> defaultValue)
        {
            var view = new Vector3ValueView(settings.Templates.Vector3ValueView, _gameData.Settings.GameEditor.Interface.DirtyFieldDelay, _text, ValueRange.Unbounded, "Effect.Forces") { style = { flexGrow = 1 } };
            root.Q<VisualElement>(containerName).Add(view);
            _disposables.Add(view.ValueChanged.Subscribe(value => Execute(operationType, value)));
            InspectorRowActions.WrapField(view, hintKey, () => ResetField(operationType, defaultValue()), _disposables);
            _resetAppliers.Add(group => Apply(group, operationType, defaultValue()));
            return view;
        }

        private void ResetField<TValue>(Type operationType, TValue value)
        {
            if (!IsBind) return;
            Execute(operationType, value);
            Refresh();
        }

        // Eleven fields as ONE undo step. A group reset is one decision, and eleven steps would make
        // undoing it eleven presses the author was never told about. The appliers were collected as
        // the rows were built, so this cannot fall out of step with what the panel shows.
        private void ResetGroup()
        {
            if (!IsBind) return;

            if (_draft != null)
            {
                for (var i = 0; i < _resetAppliers.Count; i++) _resetAppliers[i](null);
                Refresh();
                return;
            }

            using (var group = _editor.BeginGroup(_operationPool, _gameData))
            {
                for (var i = 0; i < _resetAppliers.Count; i++) _resetAppliers[i](group);
                group.Commit();
            }

            Refresh();
        }

        // One operation per DISTINCT EffectId, as a single undo step. The targets are presets, not
        // objects: OpLevelObjectEffectXxx is keyed by EffectId and already reaches every
        // EffectObject pointing at it, so five selected objects sharing one preset must produce ONE
        // operation rather than five identical writes.
        //
        // Draft mode is unchanged and deliberately single-target: the resource editor edits one copy
        // before Save, and there is no selection behind it at all.
        private void Execute<TValue>(Type operationType, TValue value)
        {
            if (!IsBind) return;

            if (_draft != null)
            {
                var operation = (EditEffectResourceOperation<TValue>)_operationPool.Get(operationType);
                operation.Init(_effectId, value);
                operation.ApplyTo(_draft);
                _operationPool.Release(operation);
                return;
            }

            using var group = _editor.BeginGroup(_operationPool, _gameData);
            Apply(group, operationType, value);
            group.Commit();
        }

        // The one write, factored out so a single-field edit and a whole-group reset put the SAME
        // operations into the buffer - the only difference being which builder they land in. A null
        // builder means draft mode, where nothing is executed at all.
        //
        // Rented by Type, not by generic parameter: OperationPool keys its pools on the CONCRETE
        // type, and LevelEditorOperation itself has none - asking for one would throw at runtime.
        private void Apply<TValue>(GroupBuilder group, Type operationType, TValue value)
        {
            if (group == null)
            {
                var operation = (EditEffectResourceOperation<TValue>)_operationPool.Get(operationType);
                operation.Init(_effectId, value);
                operation.ApplyTo(_draft);
                _operationPool.Release(operation);
                return;
            }

            for (var i = 0; i < _effectIds.Count; i++)
                ((EditEffectResourceOperation<TValue>)group.Add(operationType)).Init(_effectIds[i], value);
        }

        private bool TryGetEffectData(out EffectData effectData)
        {
            if (_draft != null)
            {
                effectData = _draft;
                return true;
            }
            effectData = null;
            return _gameData.ValidLevel && _gameData.Level.Resources.Effects.TryGetValue(_effectId, out effectData);
        }

        public void Bind(IReadOnlyList<EffectId> effectIds, EffectData draft = null)
        {
            _effectIds.Clear();
            if (effectIds != null) _effectIds.AddRange(effectIds);
            _effectId = _effectIds.Count > 0 ? _effectIds[0] : EffectId.Null;
            _draft = draft;
            IsBind = true;
            _foldout.style.display = DisplayStyle.Flex;
            Refresh();
        }
        public void Refresh()
        {
            if (!IsBind) return;
            if (!TryGetEffectData(out var effectData))
            {
                _foldout.SetEnabled(false);
                return;
            }
            _foldout.SetEnabled(true);

            // A FORCE THE AUTHOR NEVER SET IS NULL and shows as its neutral - the same thing the
            // runtime reads it as. _defaults is this view's own instance, so a field the author
            // then edits cannot write through into anything else's idea of the default.
            var forces = effectData.Forces;
            _startGravityMin.Bind(forces.StartGravityMin ?? _defaults.StartGravityMin);
            _startGravityMax.Bind(forces.StartGravityMax ?? _defaults.StartGravityMax);
            _startVelocityMin.Bind(forces.StartVelocityMin ?? _defaults.StartVelocityMin);
            _startVelocityMax.Bind(forces.StartVelocityMax ?? _defaults.StartVelocityMax);
            _startAngularVelocityMin.Bind(forces.StartAngularVelocityMin ?? _defaults.StartAngularVelocityMin);
            _startAngularVelocityMax.Bind(forces.StartAngularVelocityMax ?? _defaults.StartAngularVelocityMax);
            _linearVelocity.Bind(forces.LinearVelocity ?? _defaults.LinearVelocity);
            _linearForce.Bind(forces.LinearForce ?? _defaults.LinearForce);
            _orbitalVelocity.Bind(forces.OrbitalVelocity ?? _defaults.OrbitalVelocity);
            _orbitalCenterOffset.Bind(forces.OrbitalCenterOffset ?? _defaults.OrbitalCenterOffset);
            _velocitySpeed.Bind(forces.VelocitySpeed ?? _defaults.VelocitySpeed);
        }
        public void Unbind()
        {
            if (!IsBind) return;
            IsBind = false;
            _effectId = EffectId.Null;
            _effectIds.Clear();
            _draft = null;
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
