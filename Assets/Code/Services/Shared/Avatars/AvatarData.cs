using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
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

        public void Add(AvatarInitData initData, LevelStateBuilder stateBuilder, TimeData timeData, ref LevelState levelState)
        {
            _texts = stateBuilder.Texts;

            var textInstance = new TextInstance(FontResourceId.Default);
            var textFontSize = new FloatKeyState(50f);
            var eyesTextFontSize = new FloatKeyState(20f);
            
            stateBuilder.AddInframe(ObjectId, ObjectId.Null, true,
                initData.objectTransform, ref levelState);
            stateBuilder.AddInframeTexture(BackgroundShadowId, ObjectId, true,
                TextureResourceId.Square, initData.backgroundShadowTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(BackgroundId, ObjectId, true,
                TextureResourceId.Square, initData.backgroundTransform, color.white, ref levelState);
            
            var effectDirtyMask1 = new FixedBitArray64();
            effectDirtyMask1.Set(EffectGameStatic.Index_Render, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_StartVelocityMin, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_StartVelocityMax, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_ScaleCurveX, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_ScaleCurveY, true);
            
            var effectDirtyMask2 = new FixedBitArray64();
            effectDirtyMask2.Set(EffectGameStatic.Index_Render, true);
            
            stateBuilder.AddInframeEffect(MoveId, ObjectId, MoveEffectId, true, effectDirtyMask1,
                Idle(initData.moveEffectState), initData.moveEffectTransform, timeData, ref levelState);
            stateBuilder.AddInframeEffect(DashId, ObjectId, DashEffectId, true, effectDirtyMask1,
                Idle(initData.dashEffectState), initData.dashEffectTransform, timeData, ref levelState);
            stateBuilder.AddInframeEffect(DamageId, ObjectId.Null, DamageEffectId, true, effectDirtyMask2,
                Idle(initData.damageEffectState), initData.damageEffectTransform, timeData, ref levelState);
            
            stateBuilder.AddInframe(EyesContainerId, ObjectId, true,
                initData.eyesContainerTransform, ref levelState);
            
            stateBuilder.AddInframe(LeftEyeContainerId, EyesContainerId, true,
                initData.leftEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeTexture(LeftEyeId, LeftEyeContainerId, true,
                TextureResourceId.Circle, initData.leftEyeTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(LeftUpperEyelidId, LeftEyeId, true,
                TextureResourceId.Square, initData.leftUpperEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(LeftLowerEyelidId, LeftEyeId, true,
                TextureResourceId.Square, initData.leftLowerEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeText(LeftEyeTextId, LeftEyeContainerId, true,
                textInstance, initData.leftEyeTextTransform, string.Empty, color.white, eyesTextFontSize, ref levelState);
            
            stateBuilder.AddInframe(RightEyeContainerId, EyesContainerId, true,
                initData.rightEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeTexture(RightEyeId, RightEyeContainerId, true,
                TextureResourceId.Circle, initData.rightEyeTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(RightUpperEyelidId, RightEyeId, true,
                TextureResourceId.Square, initData.rightUpperEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(RightLowerEyelidId, RightEyeId, true,
                TextureResourceId.Square, initData.rightLowerEyelidTransform, color.white, ref levelState);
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
            stateBuilder.AddInframeTexture(LeftHandId, HandsContainerId, true,
                TextureResourceId.Square, initData.leftHandTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(RightHandId, HandsContainerId, true,
                TextureResourceId.Square, initData.rightHandTransform, color.white, ref levelState);
        }
        public void Remove(LevelStateBuilder stateBuilder, ref LevelState levelState)
        {
            stateBuilder.RemoveInframeTexture(RightHandId, ref levelState);
            stateBuilder.RemoveInframeTexture(LeftHandId, ref levelState);
            stateBuilder.RemoveInframe(HandsContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(TextRightBottomId, ref levelState);
            stateBuilder.RemoveInframeText(TextLeftBottomId, ref levelState);
            stateBuilder.RemoveInframeText(TextRightTopId, ref levelState);
            stateBuilder.RemoveInframeText(TextLeftTopId, ref levelState);
            stateBuilder.RemoveInframe(TextsContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(RightEyeTextId, ref levelState);
            stateBuilder.RemoveInframeTexture(RightLowerEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(RightUpperEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(RightEyeId, ref levelState);
            stateBuilder.RemoveInframe(RightEyeContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(LeftEyeTextId, ref levelState);
            stateBuilder.RemoveInframeTexture(LeftLowerEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(LeftUpperEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(LeftEyeId, ref levelState);
            stateBuilder.RemoveInframe(LeftEyeContainerId, ref levelState);
            
            stateBuilder.RemoveInframe(EyesContainerId, ref levelState);
            
            stateBuilder.RemoveInframeEffect(DamageId, DamageEffectId, ref levelState);
            stateBuilder.RemoveInframeEffect(DashId, DashEffectId, ref levelState);
            stateBuilder.RemoveInframeEffect(MoveId, MoveEffectId, ref levelState);
            
            stateBuilder.RemoveInframeTexture(BackgroundId, ref levelState);
            stateBuilder.RemoveInframeTexture(BackgroundShadowId, ref levelState);
            stateBuilder.RemoveInframe(ObjectId, ref levelState);
        }

        public void SetInitData(AvatarInitData data, ref LevelState levelState)
        {
            levelState.Instances.SetInframe(ObjectId, data.objectTransform);
            levelState.Instances.SetInframe(BackgroundShadowId, data.backgroundShadowTransform);
            levelState.Instances.SetInframe(BackgroundId, data.backgroundTransform);
            
            levelState.Instances.SetInframe(MoveId, data.moveEffectTransform);
            levelState.EffectInstances.SetState(MoveEffectId, Idle(data.moveEffectState));
            levelState.Instances.SetInframe(DashId, data.dashEffectTransform);
            levelState.EffectInstances.SetState(DashEffectId, Idle(data.dashEffectState));
            levelState.Instances.SetInframe(DamageId, data.damageEffectTransform);
            levelState.EffectInstances.SetState(DamageEffectId, Idle(data.damageEffectState));
            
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
            
            levelState.TextureInstances.ColorStates.SetElement(BackgroundId, 0, colorBackgroundState);
            levelState.TextureInstances.Textures[BackgroundId] = skin.backgroundTextureId;
            levelState.TextureInstances.ColorStates.SetElement(LeftUpperEyelidId, 0, colorBackgroundState);
            levelState.TextureInstances.ColorStates.SetElement(LeftLowerEyelidId, 0, colorBackgroundState);
            levelState.TextureInstances.ColorStates.SetElement(RightUpperEyelidId, 0, colorBackgroundState);
            levelState.TextureInstances.ColorStates.SetElement(RightLowerEyelidId, 0, colorBackgroundState);
            
            levelState.TextureInstances.ColorStates.SetElement(LeftEyeId, 0, colorEyesState);
            levelState.TextureInstances.ColorStates.SetElement(RightEyeId, 0, colorEyesState);
            
            levelState.TextureInstances.ColorStates.SetElement(LeftHandId, 0, colorHandsState);
            levelState.TextureInstances.ColorStates.SetElement(RightHandId, 0, colorHandsState);
            
            levelState.TextureInstances.ColorStates.SetElement(BackgroundShadowId, 0, colorShadowState);
            
            var moveState = levelState.EffectInstances.States[MoveEffectId];
            var dashState = levelState.EffectInstances.States[DashEffectId];
            var damageState = levelState.EffectInstances.States[DamageEffectId];
            
            moveState.core.textureResourceId = skin.backgroundTextureId;
            dashState.core.textureResourceId = skin.backgroundTextureId;
            damageState.core.textureResourceId = skin.backgroundTextureId;
            moveState.color.gradient.SetColor(0, new GradientColorKeyState(0f, skin.colorMoveEffect));
            dashState.color.gradient.SetColor(0, new GradientColorKeyState(0f, skin.colorDashEffect));
            damageState.color.gradient.SetColor(0, new GradientColorKeyState(0f, skin.colorDamageEffect));
            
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

            levelState.Instances.Visibles[BackgroundId] = showBackground;
            levelState.Instances.Visibles[BackgroundShadowId] = showShadows;
            levelState.Instances.Visibles[EyesContainerId] = showEyes;
            
            levelState.Instances.Visibles[LeftUpperEyelidId] = showEyelids;
            levelState.Instances.Visibles[LeftLowerEyelidId] = showEyelids;
            levelState.Instances.Visibles[RightUpperEyelidId] = showEyelids;
            levelState.Instances.Visibles[RightLowerEyelidId] = showEyelids;
            
            levelState.Instances.Visibles[LeftEyeTextId] = showEyeTexts;
            levelState.Instances.Visibles[RightEyeTextId] = showEyeTexts;
            
            levelState.Instances.Visibles[HandsContainerId] = showHands;
            levelState.Instances.Visibles[TextsContainerId] = showCornerTexts;
            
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
            
            Span<CurveKeyState> keys = stackalloc CurveKeyState[2];
            keys[0] = new CurveKeyState(runData.moveEffectScales.x * runData.avatarScale, 0f);
            keys[1] = new CurveKeyState(runData.moveEffectScales.y * runData.avatarScale, 1f);
            moveState.scale.curveX = new CurveState(keys);
            moveState.scale.curveY = new CurveState(keys);
            keys[0] = new CurveKeyState(runData.dashEffectScales.x * runData.avatarScale, 0f);
            keys[1] = new CurveKeyState(runData.dashEffectScales.y * runData.avatarScale, 1f);
            dashState.scale.curveX = new CurveState(keys);
            dashState.scale.curveY = new CurveState(keys);
            
            // Per-frame path deliberately: these three are rewritten every single frame from the
            // avatar's pose, and bumping the state version here would make EffectsProvider replay
            // the graph from zero on every frame. They already reach the VisualEffect through the
            // inframe EffectInstance.UpdateMask.
            levelState.EffectInstances.SetStatePerFrame(MoveEffectId, moveState);
            levelState.EffectInstances.SetStatePerFrame(DashEffectId, dashState);
            levelState.EffectInstances.SetStatePerFrame(DamageEffectId, damageState);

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

        /// <summary> Effect state as spawned: authored config, emission off </summary>
        private static EffectState Idle(EffectState state)
        {
            state.core.render = false;
            return state;
        }
    }
}