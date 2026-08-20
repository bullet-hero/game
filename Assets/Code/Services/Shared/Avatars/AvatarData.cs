using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Extensions;
using BH.Shared.Primitives;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Avatars
{
    public struct AvatarData
    {
        [Header("Core")]
        public ObjectId ObjectId;
        public ObjectId BackgroundShadowId;
        public ObjectId BackgroundId;
        
        [Header("Effects")]
        public ObjectId MoveId;
        public ObjectId DashId;
        public ObjectId DamageId;
        public EffectId MoveEffectId;
        public EffectId DashEffectId;
        public EffectId DamageEffectId;
        
        [Header("Eyes")]
        public ObjectId EyesContainerId;
        
        public ObjectId LeftEyeContainerId;
        public ObjectId LeftEyeId;
        public ObjectId LeftUpperEyelidId;
        public ObjectId LeftLowerEyelidId;
        public ObjectId LeftEyeTextId;
        
        public ObjectId RightEyeContainerId;
        public ObjectId RightEyeId;
        public ObjectId RightUpperEyelidId;
        public ObjectId RightLowerEyelidId;
        public ObjectId RightEyeTextId;
        
        [Header("Texts")]
        public ObjectId TextsContainerId;
        public ObjectId TextLeftTopId;
        public ObjectId TextRightTopId;
        public ObjectId TextLeftBottomId;
        public ObjectId TextRightBottomId;
        
        [Header("Hands")]
        public ObjectId HandsContainerId;
        public ObjectId LeftHandId;
        public ObjectId RightHandId;
        
        public void TakeIds(InframeObjectIdPool inframeObjectIdPool, InframeEffectIdPool inframeEffectIdPool)
        {
            ObjectId = inframeObjectIdPool.Get();
            BackgroundShadowId = inframeObjectIdPool.Get();
            BackgroundId = inframeObjectIdPool.Get();
            
            MoveId = inframeObjectIdPool.Get();
            DashId = inframeObjectIdPool.Get();
            DamageId = inframeObjectIdPool.Get();
            MoveEffectId = inframeEffectIdPool.Get();
            DashEffectId = inframeEffectIdPool.Get();
            DamageEffectId = inframeEffectIdPool.Get();
            
            EyesContainerId = inframeObjectIdPool.Get();
            
            LeftEyeContainerId = inframeObjectIdPool.Get();
            LeftEyeId = inframeObjectIdPool.Get();
            LeftUpperEyelidId = inframeObjectIdPool.Get();
            LeftLowerEyelidId = inframeObjectIdPool.Get();
            LeftEyeTextId = inframeObjectIdPool.Get();
            
            RightEyeContainerId = inframeObjectIdPool.Get();
            RightEyeId = inframeObjectIdPool.Get();
            RightUpperEyelidId = inframeObjectIdPool.Get();
            RightLowerEyelidId = inframeObjectIdPool.Get();
            RightEyeTextId = inframeObjectIdPool.Get();
            
            TextsContainerId = inframeObjectIdPool.Get();
            TextLeftTopId = inframeObjectIdPool.Get();
            TextRightTopId = inframeObjectIdPool.Get();
            TextLeftBottomId = inframeObjectIdPool.Get();
            TextRightBottomId = inframeObjectIdPool.Get();
            
            HandsContainerId = inframeObjectIdPool.Get();
            LeftHandId = inframeObjectIdPool.Get();
            RightHandId = inframeObjectIdPool.Get();
        }
        
        public void ReturnIds(InframeObjectIdPool inframeObjectIdPool, InframeEffectIdPool inframeEffectIdPool)
        {
            inframeObjectIdPool.Return(RightHandId);
            inframeObjectIdPool.Return(LeftHandId);
            inframeObjectIdPool.Return(HandsContainerId);
            
            inframeObjectIdPool.Return(TextRightBottomId);
            inframeObjectIdPool.Return(TextLeftBottomId);
            inframeObjectIdPool.Return(TextRightTopId);
            inframeObjectIdPool.Return(TextLeftTopId);
            inframeObjectIdPool.Return(TextsContainerId);
            
            inframeObjectIdPool.Return(RightEyeTextId);
            inframeObjectIdPool.Return(RightLowerEyelidId);
            inframeObjectIdPool.Return(RightUpperEyelidId);
            inframeObjectIdPool.Return(RightEyeId);
            inframeObjectIdPool.Return(RightEyeContainerId);
            
            inframeObjectIdPool.Return(LeftEyeTextId);
            inframeObjectIdPool.Return(LeftLowerEyelidId);
            inframeObjectIdPool.Return(LeftUpperEyelidId);
            inframeObjectIdPool.Return(LeftEyeId);
            inframeObjectIdPool.Return(LeftEyeContainerId);
            
            inframeObjectIdPool.Return(EyesContainerId);
            
            inframeEffectIdPool.Return(DamageEffectId);
            inframeEffectIdPool.Return(DashEffectId);
            inframeEffectIdPool.Return(MoveEffectId);
            inframeObjectIdPool.Return(DamageId);
            inframeObjectIdPool.Return(DashId);
            inframeObjectIdPool.Return(MoveId);
            
            inframeObjectIdPool.Return(BackgroundId);
            inframeObjectIdPool.Return(BackgroundShadowId);
            inframeObjectIdPool.Return(ObjectId);
        }

        // Captured here rather than passed to SetRun every frame: an avatar's texts are written per
        // frame but the registry that holds them never changes, and SetRun's callers reach the avatar
        // through InframeAvatarService without a LevelStateBuilder of their own. The field survives
        // the struct copies AvatarData is passed around as, since it is a reference.
        private TextRegistry _texts;

        // Same arrangement, same reason: an effect's curves and gradient live in a registry outside
        // LevelState (see EffectCurveRegistry) and SetSkin/SetRun have no LevelStateBuilder of their
        // own.
        private EffectCurveRegistry _curves;

        // What the scale curves were last WRITTEN with. The curve is a function of the avatar's
        // scale alone, so comparing against this is what turns a per-frame rewrite into a write on
        // change - and it has to be a write, not a per-frame one: a curve is baked into GPU memory
        // on assignment, so re-pushing it every frame is what exhausted the device (see
        // docs/fixed-issues/EFFECTS_FIXES.md). Between the guard and the version bump, changing the
        // avatar's scale reaches the particles again, which it had stopped doing when GPU resources
        // left the per-frame dirty path.
        private float2 _moveCurveScales;
        private float2 _dashCurveScales;

        public void Add(AvatarInitData initData, LevelStateBuilder stateBuilder, TimeData timeData, ref LevelState levelState)
        {
            _texts = stateBuilder.Texts;
            _curves = stateBuilder.Curves;

            var textInstance = new TextInstance(FontResourceId.Default);
            var textFontSize = new FloatKeyState(50f);
            var eyesTextFontSize = new FloatKeyState(20f);
            
            stateBuilder.AddInframe(ObjectId, ObjectId.Null, true,
                initData.objectTransform, ref levelState);
            stateBuilder.AddInframeShape(BackgroundShadowId, ObjectId, true,
                ShapeId.Square.Fill, initData.backgroundShadowTransform, color.white, ref levelState);
            stateBuilder.AddInframeShape(BackgroundId, ObjectId, true,
                ShapeId.Square.Fill, initData.backgroundTransform, color.white, ref levelState);
            
            // Render is deliberately absent from both masks: it is no longer a graph property, so
            // marking it dirty would push a bool nothing consumes. EffectsProvider.SyncRender reads
            // the flag straight off the frame's properties instead, every frame, for every effect.
            var effectDirtyMask1 = new FixedBitArray64();
            effectDirtyMask1.Set(EffectGameStatic.Index_StartVelocityMin, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_StartVelocityMax, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_ScaleCurveX, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_ScaleCurveY, true);
            
            var effectDirtyMask2 = new FixedBitArray64();
            
            // The avatar's curve content is entirely derived - the fade envelope is fixed and the
            // colour comes from the skin, the scale curve from the avatar's own scale - so it is
            // built here rather than authored in AvatarSettings. That is also why nothing was lost
            // when the unmanaged mirrors went: the asset's copies were these same values.
            _moveCurveScales = DefaultCurveScales;
            _dashCurveScales = DefaultCurveScales;
            RegisterCurves(MoveEffectId, _moveCurveScales);
            RegisterCurves(DashEffectId, _dashCurveScales);
            RegisterCurves(DamageEffectId, DefaultCurveScales);

            stateBuilder.AddInframeEffect(MoveId, ObjectId, MoveEffectId, true, effectDirtyMask1,
                Idle(initData.moveEffectState, _curves, MoveEffectId), initData.moveEffectTransform, timeData, ref levelState);
            stateBuilder.AddInframeEffect(DashId, ObjectId, DashEffectId, true, effectDirtyMask1,
                Idle(initData.dashEffectState, _curves, DashEffectId), initData.dashEffectTransform, timeData, ref levelState);
            stateBuilder.AddInframeEffect(DamageId, ObjectId.Null, DamageEffectId, true, effectDirtyMask2,
                Idle(initData.damageEffectState, _curves, DamageEffectId), initData.damageEffectTransform, timeData, ref levelState);
            
            stateBuilder.AddInframe(EyesContainerId, ObjectId, true,
                initData.eyesContainerTransform, ref levelState);
            
            stateBuilder.AddInframe(LeftEyeContainerId, EyesContainerId, true,
                initData.leftEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeShape(LeftEyeId, LeftEyeContainerId, true,
                ShapeId.Circle.Fill, initData.leftEyeTransform, color.white, ref levelState);
            stateBuilder.AddInframeShape(LeftUpperEyelidId, LeftEyeId, true,
                ShapeId.Square.Fill, initData.leftUpperEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeShape(LeftLowerEyelidId, LeftEyeId, true,
                ShapeId.Square.Fill, initData.leftLowerEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeText(LeftEyeTextId, LeftEyeContainerId, true,
                textInstance, initData.leftEyeTextTransform, string.Empty, color.white, eyesTextFontSize, ref levelState);
            
            stateBuilder.AddInframe(RightEyeContainerId, EyesContainerId, true,
                initData.rightEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeShape(RightEyeId, RightEyeContainerId, true,
                ShapeId.Circle.Fill, initData.rightEyeTransform, color.white, ref levelState);
            stateBuilder.AddInframeShape(RightUpperEyelidId, RightEyeId, true,
                ShapeId.Square.Fill, initData.rightUpperEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeShape(RightLowerEyelidId, RightEyeId, true,
                ShapeId.Square.Fill, initData.rightLowerEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeText(RightEyeTextId, RightEyeContainerId, true,
                textInstance, initData.rightEyeTextTransform, string.Empty, color.white, eyesTextFontSize, ref levelState);
            
            stateBuilder.AddInframe(TextsContainerId, ObjectId, true,
                initData.textsContainerTransform, ref levelState);
            stateBuilder.AddInframeText(TextLeftTopId, TextsContainerId, true,
                textInstance, initData.textLeftTopTransform, string.Empty, color.white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(TextRightTopId, TextsContainerId, true,
                textInstance, initData.textRightTopTransform, string.Empty, color.white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(TextLeftBottomId, TextsContainerId, true,
                textInstance, initData.textLeftBottomTransform, string.Empty, color.white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(TextRightBottomId, TextsContainerId, true,
                textInstance, initData.textRightBottomTransform, string.Empty, color.white, textFontSize, ref levelState);
            
            stateBuilder.AddInframe(HandsContainerId, ObjectId, true,
                initData.handsContainerTransform, ref levelState);
            stateBuilder.AddInframeShape(LeftHandId, HandsContainerId, true,
                ShapeId.Square.Fill, initData.leftHandTransform, color.white, ref levelState);
            stateBuilder.AddInframeShape(RightHandId, HandsContainerId, true,
                ShapeId.Square.Fill, initData.rightHandTransform, color.white, ref levelState);
        }
        public void Remove(LevelStateBuilder stateBuilder, ref LevelState levelState)
        {
            stateBuilder.RemoveInframeShape(RightHandId, ref levelState);
            stateBuilder.RemoveInframeShape(LeftHandId, ref levelState);
            stateBuilder.RemoveInframe(HandsContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(TextRightBottomId, ref levelState);
            stateBuilder.RemoveInframeText(TextLeftBottomId, ref levelState);
            stateBuilder.RemoveInframeText(TextRightTopId, ref levelState);
            stateBuilder.RemoveInframeText(TextLeftTopId, ref levelState);
            stateBuilder.RemoveInframe(TextsContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(RightEyeTextId, ref levelState);
            stateBuilder.RemoveInframeShape(RightLowerEyelidId, ref levelState);
            stateBuilder.RemoveInframeShape(RightUpperEyelidId, ref levelState);
            stateBuilder.RemoveInframeShape(RightEyeId, ref levelState);
            stateBuilder.RemoveInframe(RightEyeContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(LeftEyeTextId, ref levelState);
            stateBuilder.RemoveInframeShape(LeftLowerEyelidId, ref levelState);
            stateBuilder.RemoveInframeShape(LeftUpperEyelidId, ref levelState);
            stateBuilder.RemoveInframeShape(LeftEyeId, ref levelState);
            stateBuilder.RemoveInframe(LeftEyeContainerId, ref levelState);
            
            stateBuilder.RemoveInframe(EyesContainerId, ref levelState);
            
            stateBuilder.RemoveInframeEffect(DamageId, DamageEffectId, ref levelState);
            stateBuilder.RemoveInframeEffect(DashId, DashEffectId, ref levelState);
            stateBuilder.RemoveInframeEffect(MoveId, MoveEffectId, ref levelState);
            
            stateBuilder.RemoveInframeShape(BackgroundId, ref levelState);
            stateBuilder.RemoveInframeShape(BackgroundShadowId, ref levelState);
            stateBuilder.RemoveInframe(ObjectId, ref levelState);
        }

        public void SetInitData(AvatarInitData data, ref LevelState levelState)
        {
            levelState.Instances.SetInframe(ObjectId, data.objectTransform);
            levelState.Instances.SetInframe(BackgroundShadowId, data.backgroundShadowTransform);
            levelState.Instances.SetInframe(BackgroundId, data.backgroundTransform);
            
            levelState.Instances.SetInframe(MoveId, data.moveEffectTransform);
            levelState.EffectInstances.SetState(MoveEffectId, Idle(data.moveEffectState, _curves, MoveEffectId));
            levelState.Instances.SetInframe(DashId, data.dashEffectTransform);
            levelState.EffectInstances.SetState(DashEffectId, Idle(data.dashEffectState, _curves, DashEffectId));
            levelState.Instances.SetInframe(DamageId, data.damageEffectTransform);
            levelState.EffectInstances.SetState(DamageEffectId, Idle(data.damageEffectState, _curves, DamageEffectId));
            
            levelState.Instances.SetInframe(EyesContainerId, data.eyesContainerTransform);
            
            levelState.Instances.SetInframe(LeftEyeContainerId, data.leftEyeContainerTransform);
            levelState.Instances.SetInframe(LeftEyeId, data.leftEyeTransform);
            levelState.Instances.SetInframe(LeftUpperEyelidId, data.leftUpperEyelidTransform);
            levelState.Instances.SetInframe(LeftLowerEyelidId, data.leftLowerEyelidTransform);
            levelState.Instances.SetInframe(LeftEyeTextId, data.leftEyeTextTransform);
            
            levelState.Instances.SetInframe(RightEyeContainerId, data.rightEyeContainerTransform);
            levelState.Instances.SetInframe(RightEyeId, data.rightEyeTransform);
            levelState.Instances.SetInframe(RightUpperEyelidId, data.rightUpperEyelidTransform);
            levelState.Instances.SetInframe(RightLowerEyelidId, data.rightLowerEyelidTransform);
            levelState.Instances.SetInframe(RightEyeTextId, data.rightEyeTextTransform);
            
            levelState.Instances.SetInframe(TextsContainerId, data.textsContainerTransform);
            levelState.Instances.SetInframe(TextLeftTopId, data.textLeftTopTransform);
            levelState.Instances.SetInframe(TextRightTopId, data.textRightTopTransform);
            levelState.Instances.SetInframe(TextLeftBottomId, data.textLeftBottomTransform);
            levelState.Instances.SetInframe(TextRightBottomId, data.textRightBottomTransform);
            
            levelState.Instances.SetInframe(HandsContainerId, data.handsContainerTransform);
            levelState.Instances.SetInframe(LeftHandId, data.leftHandTransform);
            levelState.Instances.SetInframe(RightHandId, data.rightHandTransform);
        }
        public void SetSkin(AvatarSkinState skin, ref LevelState levelState)
        {
            var colorBackgroundState = Color4X4KeyState.GetDefault(skin.colorBackground);
            var colorEyesState = Color4X4KeyState.GetDefault(skin.colorEyes);
            var colorHandsState = Color4X4KeyState.GetDefault(skin.colorHands);
            var colorShadowState = Color4X4KeyState.GetDefault(skin.colorShadow);
            
            levelState.ShapeInstances.ColorStates.SetElement(BackgroundId, 0, colorBackgroundState);
            levelState.ShapeInstances.Shapes[BackgroundId] = skin.BackgroundShapeId;
            levelState.ShapeInstances.ColorStates.SetElement(LeftUpperEyelidId, 0, colorBackgroundState);
            levelState.ShapeInstances.ColorStates.SetElement(LeftLowerEyelidId, 0, colorBackgroundState);
            levelState.ShapeInstances.ColorStates.SetElement(RightUpperEyelidId, 0, colorBackgroundState);
            levelState.ShapeInstances.ColorStates.SetElement(RightLowerEyelidId, 0, colorBackgroundState);
            
            levelState.ShapeInstances.ColorStates.SetElement(LeftEyeId, 0, colorEyesState);
            levelState.ShapeInstances.ColorStates.SetElement(RightEyeId, 0, colorEyesState);
            
            levelState.ShapeInstances.ColorStates.SetElement(LeftHandId, 0, colorHandsState);
            levelState.ShapeInstances.ColorStates.SetElement(RightHandId, 0, colorHandsState);
            
            levelState.ShapeInstances.ColorStates.SetElement(BackgroundShadowId, 0, colorShadowState);
            
            var moveState = levelState.EffectInstances.States[MoveEffectId];
            var dashState = levelState.EffectInstances.States[DashEffectId];
            var damageState = levelState.EffectInstances.States[DamageEffectId];
            
            moveState.core.textureResourceId = skin.backgroundTextureId;
            dashState.core.textureResourceId = skin.backgroundTextureId;
            damageState.core.textureResourceId = skin.backgroundTextureId;
            _curves.SetColorGradient(MoveEffectId, BuildEffectGradient(skin.colorMoveEffect));
            _curves.SetColorGradient(DashEffectId, BuildEffectGradient(skin.colorDashEffect));
            _curves.SetColorGradient(DamageEffectId, BuildEffectGradient(skin.colorDamageEffect));

            moveState.curvesHash = _curves.GetContentHash(MoveEffectId);
            dashState.curvesHash = _curves.GetContentHash(DashEffectId);
            damageState.curvesHash = _curves.GetContentHash(DamageEffectId);

            levelState.EffectInstances.SetState(MoveEffectId, moveState);
            levelState.EffectInstances.SetState(DashEffectId, dashState);
            levelState.EffectInstances.SetState(DamageEffectId, damageState);
        }
        public void SetRun(AvatarRunData runData, ref LevelState levelState)
        {
            // Show mask (a & b) == b
            var showBackground = (runData.showMask & AvatarShowMask.Background) == AvatarShowMask.Background;
            var showEyes = (runData.showMask & AvatarShowMask.Eyes) == AvatarShowMask.Eyes;
            var showEyelids = (runData.showMask & AvatarShowMask.Eyelids) == AvatarShowMask.Eyelids;
            var showEyeTexts = (runData.showMask & AvatarShowMask.EyeTexts) == AvatarShowMask.EyeTexts;
            var showHands = (runData.showMask & AvatarShowMask.Hands) == AvatarShowMask.Hands;
            var showCornerTexts = (runData.showMask & AvatarShowMask.CornerTexts) == AvatarShowMask.CornerTexts;
            var showShadows = (runData.showMask & AvatarShowMask.Shadows) == AvatarShowMask.Shadows;

            levelState.Instances.Actives[BackgroundId] = showBackground;
            levelState.Instances.Actives[BackgroundShadowId] = showShadows;
            levelState.Instances.Actives[EyesContainerId] = showEyes;
            
            levelState.Instances.Actives[LeftUpperEyelidId] = showEyelids;
            levelState.Instances.Actives[LeftLowerEyelidId] = showEyelids;
            levelState.Instances.Actives[RightUpperEyelidId] = showEyelids;
            levelState.Instances.Actives[RightLowerEyelidId] = showEyelids;
            
            levelState.Instances.Actives[LeftEyeTextId] = showEyeTexts;
            levelState.Instances.Actives[RightEyeTextId] = showEyeTexts;
            
            levelState.Instances.Actives[HandsContainerId] = showHands;
            levelState.Instances.Actives[TextsContainerId] = showCornerTexts;
            
            // Core
            levelState.Instances.Positions[ObjectId, 0] = new Float2KeyState(runData.avatarPosition);
            levelState.Instances.Scales[ObjectId, 0] = new Float2KeyState(runData.avatarScale);
            
            levelState.Instances.Rotations[BackgroundId, 0] = new FloatKeyState(runData.avatarAngle);
            var scale = new float2(1f + runData.backgroundSquish, 1f - runData.backgroundSquish);
            levelState.Instances.Scales[BackgroundId, 0] = new Float2KeyState(scale);

            levelState.Instances.Positions[BackgroundShadowId, 0] = new Float2KeyState(runData.backgroundShadowOffset);
            levelState.Instances.Rotations[BackgroundShadowId, 0] = new FloatKeyState(runData.avatarAngle);
            levelState.Instances.Scales[BackgroundShadowId, 0] = new Float2KeyState(scale);

            // Effects
            levelState.Instances.Positions[DamageId, 0] = new Float2KeyState(runData.damageEffectPosition);
            
            var moveState = levelState.EffectInstances.States[MoveEffectId];
            var dashState = levelState.EffectInstances.States[DashEffectId];
            var damageState = levelState.EffectInstances.States[DamageEffectId];
            
            moveState.core.render = runData.renderMoveEffect;
            dashState.core.render = runData.renderDashEffect;
            damageState.core.render = runData.renderDamageEffect;
            moveState.forces.startVelocityMin = new Vector2State(runData.moveEffectStartVelocityMin);
            moveState.forces.startVelocityMax = new Vector2State(runData.moveEffectStartVelocityMax);
            dashState.forces.startVelocityMin = new Vector2State(runData.dashEffectStartVelocityMin);
            dashState.forces.startVelocityMax = new Vector2State(runData.dashEffectStartVelocityMax);
            
            var moveScales = runData.moveEffectScales * runData.avatarScale;
            var dashScales = runData.dashEffectScales * runData.avatarScale;

            // Per-frame path deliberately: these three are rewritten every single frame from the
            // avatar's pose, and bumping the state version here would make EffectsProvider replay
            // the graph from zero on every frame. They already reach the VisualEffect through the
            // inframe EffectInstance.UpdateMask.
            levelState.EffectInstances.SetStatePerFrame(MoveEffectId, moveState);
            levelState.EffectInstances.SetStatePerFrame(DashEffectId, dashState);
            levelState.EffectInstances.SetStatePerFrame(DamageEffectId, damageState);

            // After the per-frame writes on purpose: this one moves the version, so it must not be
            // undone by a SetStatePerFrame landing on top of it with a stale hash.
            SyncScaleCurves(MoveEffectId, moveScales, ref _moveCurveScales, ref levelState);
            SyncScaleCurves(DashEffectId, dashScales, ref _dashCurveScales, ref levelState);

            // Eyes
            levelState.Instances.Positions[EyesContainerId, 0] = new Float2KeyState(runData.eyesPosition);
            levelState.Instances.Rotations[EyesContainerId, 0] = new FloatKeyState(runData.eyesAngle);
            levelState.Instances.Scales[EyesContainerId, 0] = new Float2KeyState(runData.eyesScale);
            
            _texts.SetText(LeftEyeTextId, runData.leftEyeText);
            _texts.SetText(RightEyeTextId, runData.rightEyeText);

            // Eyelids
            levelState.Instances.Scales[LeftUpperEyelidId, 0] = new Float2KeyState(new float2(1f, runData.leftUpperEyelid));
            levelState.Instances.Scales[LeftLowerEyelidId, 0] = new Float2KeyState(new float2(1f, runData.leftLowerEyelid));
            levelState.Instances.Scales[RightUpperEyelidId, 0] = new Float2KeyState(new float2(1f, runData.rightUpperEyelid));
            levelState.Instances.Scales[RightLowerEyelidId, 0] = new Float2KeyState(new float2(1f, runData.rightLowerEyelid));
            
            // Hands
            levelState.Instances.Rotations[HandsContainerId, 0] = new FloatKeyState(runData.handsAngle);
            
            levelState.Instances.Positions[LeftHandId, 0] = new Float2KeyState(runData.leftHandPosition);
            levelState.Instances.Rotations[LeftHandId, 0] = new FloatKeyState(runData.leftHandAngle);
            var leftHandScale = runData.leftHandScale + new float2(runData.leftHandSquish, -runData.leftHandSquish);
            levelState.Instances.Scales[LeftHandId, 0] = new Float2KeyState(leftHandScale);
            
            levelState.Instances.Positions[RightHandId, 0] = new Float2KeyState(runData.rightHandPosition);
            levelState.Instances.Rotations[RightHandId, 0] = new FloatKeyState(runData.rightHandAngle);
            var rightHandScale = runData.rightHandScale + new float2(runData.rightHandSquish, -runData.rightHandSquish);
            levelState.Instances.Scales[RightHandId, 0] = new Float2KeyState(rightHandScale);
            
            // Texts
            levelState.Instances.Positions[TextsContainerId, 0] = new Float2KeyState(runData.textsPosition);
            levelState.Instances.Rotations[TextsContainerId, 0] = new FloatKeyState(runData.textsAngle);
            levelState.Instances.Scales[TextsContainerId, 0] = new Float2KeyState(runData.textsScale);
            
            _texts.SetText(TextLeftTopId, runData.textLeftTop);
            _texts.SetText(TextRightTopId, runData.textRightTop);
            _texts.SetText(TextLeftBottomId, runData.textLeftBottom);
            _texts.SetText(TextRightBottomId, runData.textRightBottom);
        }

        // core.render is a per-frame runtime flag owned by AvatarRunData (renderMoveEffect/
        // renderDashEffect/renderDamageEffect), NOT part of the authored layout - but EffectState
        // serializes it alongside the rest of the effect config, so AvatarSettings.InitData carries
        // whatever value the asset was last saved with (dash/move ship as true). Taking it at face
        // value makes the effect emit from the moment the avatar spawns until the first SetRun
        // overwrites it, which reads as a full dash burst fired on spawn. SetRun is the only writer
        // of this flag; every other path into LevelState must strip it.
        //
        // core.particleShapeId is the opposite problem: it is [NonSerialized] (a ShapeId is a Guid,
        // which cannot ride in a struct jobs read - see EffectCoreState), so an EffectState loaded
        // out of AvatarSettings always arrives as Guid.Empty, i.e. ShapeId.Null. Null now means
        // "draw no particles" rather than "fall back to the graph's quad", so taking it at face
        // value would silently delete all three avatar effects. The authored default is restored
        // here - if an avatar ever needs a real shape, it belongs on AvatarInitData beside the
        // state, exactly like EffectDataPresetScriptable stores it beside its own.

        /// <summary> Effect state as spawned: authored config, emission off, the default particle
        /// shape, curve hash matching whatever this avatar registered for that effect. </summary>
        private static EffectState Idle(EffectState state, EffectCurveRegistry curves, EffectId effectId)
        {
            state.core.render = false;
            state.core.particleShapeId = EffectRules.Core.ParticleShapeId_Default;
            state.curvesHash = curves.GetContentHash(effectId);
            return state;
        }

        // Avatar curve content

        /// <summary> Scale curve endpoints an effect starts with, matching what AvatarSettings used
        /// to carry: three times size at birth, one at death. SetRun replaces them as soon as it
        /// knows the avatar's real scale. </summary>
        private static readonly float2 DefaultCurveScales = new(3f, 1f);

        private void RegisterCurves(EffectId effectId, float2 scales)
            => _curves.Set(effectId, BuildScaleCurve(scales), BuildScaleCurve(scales),
                null, BuildEffectGradient(new float4(1f, 1f, 1f, 1f)));

        private void SyncScaleCurves(EffectId effectId, float2 scales, ref float2 written,
            ref LevelState levelState)
        {
            if (scales.Equals(written)) return;
            written = scales;

            // Both axes get their own CurveValue rather than one shared instance: the registry
            // converts each into its own AnimationCurve, and sharing would only save an allocation
            // on a path that runs when the avatar's scale changes.
            _curves.SetScaleCurves(effectId, BuildScaleCurve(scales), BuildScaleCurve(scales));

            var state = levelState.EffectInstances.States[effectId];
            state.curvesHash = _curves.GetContentHash(effectId);
            levelState.EffectInstances.SetState(effectId, state);
        }

        /// <summary> A particle's size over its life: from x at birth to y at death. </summary>
        private static CurveValue BuildScaleCurve(float2 scales) => new(new List<CurveKeyframeValue>
        {
            new(0f, scales.x),
            new(1f, scales.y),
        }, CurveWrapMode.Default, CurveWrapMode.Default);

        // The alpha envelope is fixed (full until half-life, then out) and the colour is the skin's,
        // which is exactly what AvatarSettings stored - so the whole gradient is derivable and none
        // of it needs authoring.

        /// <summary> The avatar's particle ramp: one colour stop from the skin, a fixed fade. </summary>
        private static GradientValue BuildEffectGradient(float4 color) => new(
            new List<GradientColorKeyValue> { new(new Color4Value(color.x, color.y, color.z, color.w), 0f) },
            new List<GradientAlphaKeyValue>
            {
                new(1f, 0f),
                new(1f, 0.5f),
                new(0f, 1f),
            },
            GradientInterpolationMode.Blend, GradientColorSpace.Linear);
    }
}