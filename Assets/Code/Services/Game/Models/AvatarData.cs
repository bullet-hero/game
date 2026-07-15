using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Game.Models
{
    [Serializable]
    public struct AvatarData
    {
        [Header("Core")]
        public ObjectId objectId;
        public ObjectId backgroundShadowId;
        public ObjectId backgroundId;
        
        [Header("Effects")]
        public ObjectId moveEffectId;
        public ObjectId dashEffectId;
        public ObjectId damageEffectId;
        
        [Header("Eyes")]
        public ObjectId eyesContainerId;
        
        public ObjectId leftEyeContainerId;
        public ObjectId leftEyeId;
        public ObjectId leftUpperEyelidId;
        public ObjectId leftLowerEyelidId;
        public ObjectId leftEyeTextId;
        
        public ObjectId rightEyeContainerId;
        public ObjectId rightEyeId;
        public ObjectId rightUpperEyelidId;
        public ObjectId rightLowerEyelidId;
        public ObjectId rightEyeTextId;
        
        [Header("Texts")]
        public ObjectId textsContainerId;
        public ObjectId textLeftTopId;
        public ObjectId textRightTopId;
        public ObjectId textLeftBottomId;
        public ObjectId textRightBottomId;
        
        [Header("Hands")]
        public ObjectId handsContainerId;
        public ObjectId leftHandId;
        public ObjectId rightHandId;
        
        public void TakeIds(LevelStateInframePool inframePool)
        {
            objectId = inframePool.Get();
            backgroundShadowId = inframePool.Get();
            backgroundId = inframePool.Get();
            
            moveEffectId = inframePool.Get();
            dashEffectId = inframePool.Get();
            damageEffectId = inframePool.Get();
            
            eyesContainerId = inframePool.Get();
            
            leftEyeContainerId = inframePool.Get();
            leftEyeId = inframePool.Get();
            leftUpperEyelidId = inframePool.Get();
            leftLowerEyelidId = inframePool.Get();
            leftEyeTextId = inframePool.Get();
            
            rightEyeContainerId = inframePool.Get();
            rightEyeId = inframePool.Get();
            rightUpperEyelidId = inframePool.Get();
            rightLowerEyelidId = inframePool.Get();
            rightEyeTextId = inframePool.Get();
            
            textsContainerId = inframePool.Get();
            textLeftTopId = inframePool.Get();
            textRightTopId = inframePool.Get();
            textLeftBottomId = inframePool.Get();
            textRightBottomId = inframePool.Get();
            
            handsContainerId = inframePool.Get();
            leftHandId = inframePool.Get();
            rightHandId = inframePool.Get();
        }
        
        public void ReturnIds(LevelStateInframePool inframePool)
        {
            inframePool.Return(rightHandId);
            inframePool.Return(leftHandId);
            inframePool.Return(handsContainerId);
            
            inframePool.Return(textRightBottomId);
            inframePool.Return(textLeftBottomId);
            inframePool.Return(textRightTopId);
            inframePool.Return(textLeftTopId);
            inframePool.Return(textsContainerId);
            
            inframePool.Return(rightEyeTextId);
            inframePool.Return(rightLowerEyelidId);
            inframePool.Return(rightUpperEyelidId);
            inframePool.Return(rightEyeId);
            inframePool.Return(rightEyeContainerId);
            
            inframePool.Return(leftEyeTextId);
            inframePool.Return(leftLowerEyelidId);
            inframePool.Return(leftUpperEyelidId);
            inframePool.Return(leftEyeId);
            inframePool.Return(leftEyeContainerId);
            
            inframePool.Return(eyesContainerId);
            
            inframePool.Return(damageEffectId);
            inframePool.Return(dashEffectId);
            inframePool.Return(moveEffectId);
            
            inframePool.Return(backgroundId);
            inframePool.Return(backgroundShadowId);
            inframePool.Return(objectId);
        }

        public void Add(AvatarInitData initData, LevelStateBuilder stateBuilder, TimeData timeData, ref LevelState levelState)
        {
            var textInstance = new TextInstance(FontResourceId.Default);
            var textFontSize = new FloatKeyState(50f);
            var eyesTextFontSize = new FloatKeyState(20f);
            
            stateBuilder.AddInframe(objectId, ObjectId.Null, true,
                initData.objectTransform, ref levelState);
            stateBuilder.AddInframeTexture(backgroundShadowId, objectId, true,
                TextureResourceId.Square, initData.backgroundShadowTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(backgroundId, objectId, true,
                TextureResourceId.Square, initData.backgroundTransform, color.white, ref levelState);
            
            var effectDirtyMask1 = new FixedBitArray64();
            effectDirtyMask1.Set(EffectGameStatic.Index_Render, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_StartVelocityMin, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_StartVelocityMax, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_ScaleCurveX, true);
            effectDirtyMask1.Set(EffectGameStatic.Index_ScaleCurveY, true);
            
            var effectDirtyMask2 = new FixedBitArray64();
            effectDirtyMask2.Set(EffectGameStatic.Index_Render, true);
            
            stateBuilder.AddInframeEffect(moveEffectId, objectId, true, effectDirtyMask1,
                initData.moveEffectState, initData.moveEffectTransform, timeData, ref levelState);
            stateBuilder.AddInframeEffect(dashEffectId, objectId, true, effectDirtyMask1,
                initData.dashEffectState, initData.dashEffectTransform, timeData, ref levelState);
            stateBuilder.AddInframeEffect(damageEffectId, ObjectId.Null, true, effectDirtyMask2,
                initData.damageEffectState, initData.damageEffectTransform, timeData, ref levelState);
            
            stateBuilder.AddInframe(eyesContainerId, objectId, true,
                initData.eyesContainerTransform, ref levelState);
            
            stateBuilder.AddInframe(leftEyeContainerId, eyesContainerId, true,
                initData.leftEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeTexture(leftEyeId, leftEyeContainerId, true,
                TextureResourceId.Circle, initData.leftEyeTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(leftUpperEyelidId, leftEyeId, true,
                TextureResourceId.Square, initData.leftUpperEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(leftLowerEyelidId, leftEyeId, true,
                TextureResourceId.Square, initData.leftLowerEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeText(leftEyeTextId, leftEyeContainerId, true,
                textInstance, initData.leftEyeTextTransform, string.Empty, color.white, eyesTextFontSize, ref levelState);
            
            stateBuilder.AddInframe(rightEyeContainerId, eyesContainerId, true,
                initData.rightEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeTexture(rightEyeId, rightEyeContainerId, true,
                TextureResourceId.Circle, initData.rightEyeTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(rightUpperEyelidId, rightEyeId, true,
                TextureResourceId.Square, initData.rightUpperEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(rightLowerEyelidId, rightEyeId, true,
                TextureResourceId.Square, initData.rightLowerEyelidTransform, color.white, ref levelState);
            stateBuilder.AddInframeText(rightEyeTextId, rightEyeContainerId, true,
                textInstance, initData.rightEyeTextTransform, string.Empty, color.white, eyesTextFontSize, ref levelState);
            
            stateBuilder.AddInframe(textsContainerId, objectId, true,
                initData.textsContainerTransform, ref levelState);
            stateBuilder.AddInframeText(textLeftTopId, textsContainerId, true,
                textInstance, initData.textLeftTopTransform, string.Empty, color.white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(textRightTopId, textsContainerId, true,
                textInstance, initData.textRightTopTransform, string.Empty, color.white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(textLeftBottomId, textsContainerId, true,
                textInstance, initData.textLeftBottomTransform, string.Empty, color.white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(textRightBottomId, textsContainerId, true,
                textInstance, initData.textRightBottomTransform, string.Empty, color.white, textFontSize, ref levelState);
            
            stateBuilder.AddInframe(handsContainerId, objectId, true,
                initData.handsContainerTransform, ref levelState);
            stateBuilder.AddInframeTexture(leftHandId, handsContainerId, true,
                TextureResourceId.Square, initData.leftHandTransform, color.white, ref levelState);
            stateBuilder.AddInframeTexture(rightHandId, handsContainerId, true,
                TextureResourceId.Square, initData.rightHandTransform, color.white, ref levelState);
        }
        public void Remove(LevelStateBuilder stateBuilder, ref LevelState levelState)
        {
            stateBuilder.RemoveInframeTexture(rightHandId, ref levelState);
            stateBuilder.RemoveInframeTexture(leftHandId, ref levelState);
            stateBuilder.RemoveInframe(handsContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(textRightBottomId, ref levelState);
            stateBuilder.RemoveInframeText(textLeftBottomId, ref levelState);
            stateBuilder.RemoveInframeText(textRightTopId, ref levelState);
            stateBuilder.RemoveInframeText(textLeftTopId, ref levelState);
            stateBuilder.RemoveInframe(textsContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(rightEyeTextId, ref levelState);
            stateBuilder.RemoveInframeTexture(rightLowerEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(rightUpperEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(rightEyeId, ref levelState);
            stateBuilder.RemoveInframe(rightEyeContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(leftEyeTextId, ref levelState);
            stateBuilder.RemoveInframeTexture(leftLowerEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(leftUpperEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(leftEyeId, ref levelState);
            stateBuilder.RemoveInframe(leftEyeContainerId, ref levelState);
            
            stateBuilder.RemoveInframe(eyesContainerId, ref levelState);
            
            stateBuilder.RemoveInframeEffect(damageEffectId, ref levelState);
            stateBuilder.RemoveInframeEffect(dashEffectId, ref levelState);
            stateBuilder.RemoveInframeEffect(moveEffectId, ref levelState);
            
            stateBuilder.RemoveInframeTexture(backgroundId, ref levelState);
            stateBuilder.RemoveInframeTexture(backgroundShadowId, ref levelState);
            stateBuilder.RemoveInframe(objectId, ref levelState);
        }

        public void SetInitData(AvatarInitData data, ref LevelState levelState)
        {
            levelState.Instances.SetInframe(objectId, data.objectTransform);
            levelState.Instances.SetInframe(backgroundShadowId, data.backgroundShadowTransform);
            levelState.Instances.SetInframe(backgroundId, data.backgroundTransform);
            
            levelState.Instances.SetInframe(moveEffectId, data.moveEffectTransform);
            levelState.EffectInstances.SetInframe(moveEffectId, data.moveEffectState);
            levelState.Instances.SetInframe(dashEffectId, data.dashEffectTransform);
            levelState.EffectInstances.SetInframe(dashEffectId, data.dashEffectState);
            levelState.Instances.SetInframe(damageEffectId, data.dashEffectTransform);
            levelState.EffectInstances.SetInframe(damageEffectId, data.dashEffectState);
            
            levelState.Instances.SetInframe(eyesContainerId, data.eyesContainerTransform);
            
            levelState.Instances.SetInframe(leftEyeContainerId, data.leftEyeContainerTransform);
            levelState.Instances.SetInframe(leftEyeId, data.leftEyeTransform);
            levelState.Instances.SetInframe(leftUpperEyelidId, data.leftUpperEyelidTransform);
            levelState.Instances.SetInframe(leftLowerEyelidId, data.leftLowerEyelidTransform);
            levelState.Instances.SetInframe(leftEyeTextId, data.leftEyeTextTransform);
            
            levelState.Instances.SetInframe(rightEyeContainerId, data.rightEyeContainerTransform);
            levelState.Instances.SetInframe(rightEyeId, data.rightEyeTransform);
            levelState.Instances.SetInframe(rightUpperEyelidId, data.rightUpperEyelidTransform);
            levelState.Instances.SetInframe(rightLowerEyelidId, data.rightLowerEyelidTransform);
            levelState.Instances.SetInframe(rightEyeTextId, data.rightEyeTextTransform);
            
            levelState.Instances.SetInframe(textsContainerId, data.textsContainerTransform);
            levelState.Instances.SetInframe(textLeftTopId, data.textLeftTopTransform);
            levelState.Instances.SetInframe(textRightTopId, data.textRightTopTransform);
            levelState.Instances.SetInframe(textLeftBottomId, data.textLeftBottomTransform);
            levelState.Instances.SetInframe(textRightBottomId, data.textRightBottomTransform);
            
            levelState.Instances.SetInframe(handsContainerId, data.handsContainerTransform);
            levelState.Instances.SetInframe(leftHandId, data.leftHandTransform);
            levelState.Instances.SetInframe(rightHandId, data.rightHandTransform);
        }
        public void SetSkin(AvatarSkinState skin, ref LevelState levelState)
        {
            var colorBackgroundState = Color4X4KeyState.GetDefault(skin.colorBackground);
            var colorEyesState = Color4X4KeyState.GetDefault(skin.colorEyes);
            var colorHandsState = Color4X4KeyState.GetDefault(skin.colorHands);
            var colorShadowState = Color4X4KeyState.GetDefault(skin.colorShadow);
            
            levelState.TextureInstances.ColorStates.SetElement(backgroundId, 0, colorBackgroundState);
            levelState.TextureInstances.Textures[backgroundId] = skin.backgroundTextureId;
            levelState.TextureInstances.ColorStates.SetElement(leftUpperEyelidId, 0, colorBackgroundState);
            levelState.TextureInstances.ColorStates.SetElement(leftLowerEyelidId, 0, colorBackgroundState);
            levelState.TextureInstances.ColorStates.SetElement(rightUpperEyelidId, 0, colorBackgroundState);
            levelState.TextureInstances.ColorStates.SetElement(rightLowerEyelidId, 0, colorBackgroundState);
            
            levelState.TextureInstances.ColorStates.SetElement(leftEyeId, 0, colorEyesState);
            levelState.TextureInstances.ColorStates.SetElement(rightEyeId, 0, colorEyesState);
            
            levelState.TextureInstances.ColorStates.SetElement(leftHandId, 0, colorHandsState);
            levelState.TextureInstances.ColorStates.SetElement(rightHandId, 0, colorHandsState);
            
            levelState.TextureInstances.ColorStates.SetElement(backgroundShadowId, 0, colorShadowState);
            
            var moveCoreState = levelState.EffectInstances.EffectCoreStates[moveEffectId];
            var moveColorState = levelState.EffectInstances.EffectColorStates[moveEffectId];
            var dashCoreState = levelState.EffectInstances.EffectCoreStates[dashEffectId];
            var dashColorState = levelState.EffectInstances.EffectColorStates[dashEffectId];
            var damageCoreState = levelState.EffectInstances.EffectCoreStates[damageEffectId];
            var damageColorState = levelState.EffectInstances.EffectColorStates[damageEffectId];
            
            moveCoreState.textureResourceId = skin.backgroundTextureId;
            dashCoreState.textureResourceId = skin.backgroundTextureId;
            damageCoreState.textureResourceId = skin.backgroundTextureId;
            moveColorState.gradient.SetColor(0, new GradientColorKeyState(0f, skin.colorMoveEffect));
            dashColorState.gradient.SetColor(0, new GradientColorKeyState(0f, skin.colorDashEffect));
            damageColorState.gradient.SetColor(0, new GradientColorKeyState(0f, skin.colorDamageEffect));
            
            levelState.EffectInstances.EffectCoreStates[moveEffectId] = moveCoreState;
            levelState.EffectInstances.EffectColorStates[moveEffectId] = moveColorState;
            levelState.EffectInstances.EffectCoreStates[dashEffectId] = dashCoreState;
            levelState.EffectInstances.EffectColorStates[dashEffectId] = dashColorState;
            levelState.EffectInstances.EffectCoreStates[damageEffectId] = damageCoreState;
            levelState.EffectInstances.EffectColorStates[damageEffectId] = damageColorState;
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

            levelState.Instances.Visibles[backgroundId] = showBackground;
            levelState.Instances.Visibles[backgroundShadowId] = showShadows;
            levelState.Instances.Visibles[eyesContainerId] = showEyes;
            
            levelState.Instances.Visibles[leftUpperEyelidId] = showEyelids;
            levelState.Instances.Visibles[leftLowerEyelidId] = showEyelids;
            levelState.Instances.Visibles[rightUpperEyelidId] = showEyelids;
            levelState.Instances.Visibles[rightLowerEyelidId] = showEyelids;
            
            levelState.Instances.Visibles[leftEyeTextId] = showEyeTexts;
            levelState.Instances.Visibles[rightEyeTextId] = showEyeTexts;
            
            levelState.Instances.Visibles[handsContainerId] = showHands;
            levelState.Instances.Visibles[textsContainerId] = showCornerTexts;
            
            // Core
            levelState.Instances.Positions[objectId, 0] = new Float2KeyState(runData.avatarPosition);
            levelState.Instances.Scales[objectId, 0] = new Float2KeyState(runData.avatarScale);
            
            levelState.Instances.Rotations[backgroundId, 0] = new FloatKeyState(runData.avatarAngle);
            var scale = new float2(1f + runData.backgroundSquish, 1f - runData.backgroundSquish);
            levelState.Instances.Scales[backgroundId, 0] = new Float2KeyState(scale);

            levelState.Instances.Positions[backgroundShadowId, 0] = new Float2KeyState(runData.backgroundShadowOffset);
            levelState.Instances.Rotations[backgroundShadowId, 0] = new FloatKeyState(runData.avatarAngle);
            levelState.Instances.Scales[backgroundShadowId, 0] = new Float2KeyState(scale);

            // Effects
            levelState.Instances.Positions[damageEffectId, 0] = new Float2KeyState(runData.damageEffectPosition);
            
            var moveCore = levelState.EffectInstances.EffectCoreStates[moveEffectId];
            var moveForces = levelState.EffectInstances.EffectForcesStates[moveEffectId];
            var moveScale = levelState.EffectInstances.EffectScaleStates[moveEffectId];
            var dashCore = levelState.EffectInstances.EffectCoreStates[dashEffectId];
            var dashForces = levelState.EffectInstances.EffectForcesStates[dashEffectId];
            var dashScale = levelState.EffectInstances.EffectScaleStates[dashEffectId];
            var damageCore = levelState.EffectInstances.EffectCoreStates[damageEffectId];
            
            moveCore.render = runData.renderMoveEffect;
            dashCore.render = runData.renderDashEffect;
            damageCore.render = runData.renderDamageEffect;
            moveForces.startVelocityMin = new Vector2State(runData.moveEffectStartVelocityMin);
            moveForces.startVelocityMax = new Vector2State(runData.moveEffectStartVelocityMax);
            dashForces.startVelocityMin = new Vector2State(runData.dashEffectStartVelocityMin);
            dashForces.startVelocityMax = new Vector2State(runData.dashEffectStartVelocityMax);
            
            Span<CurveKeyState> keys = stackalloc CurveKeyState[2];
            keys[0] = new CurveKeyState(runData.moveEffectScales.x * runData.avatarScale, 0f);
            keys[1] = new CurveKeyState(runData.moveEffectScales.y * runData.avatarScale, 1f);
            moveScale.curveX = new CurveState(keys);
            moveScale.curveY = new CurveState(keys);
            keys[0] = new CurveKeyState(runData.dashEffectScales.x * runData.avatarScale, 0f);
            keys[1] = new CurveKeyState(runData.dashEffectScales.y * runData.avatarScale, 1f);
            dashScale.curveX = new CurveState(keys);
            dashScale.curveY = new CurveState(keys);
            
            levelState.EffectInstances.EffectCoreStates[moveEffectId] = moveCore;
            levelState.EffectInstances.EffectForcesStates[moveEffectId] = moveForces;
            levelState.EffectInstances.EffectScaleStates[moveEffectId] = moveScale;
            levelState.EffectInstances.EffectCoreStates[dashEffectId] = dashCore;
            levelState.EffectInstances.EffectForcesStates[dashEffectId] = dashForces;
            levelState.EffectInstances.EffectScaleStates[dashEffectId] = dashScale;
            levelState.EffectInstances.EffectCoreStates[damageEffectId] = damageCore;
            
            // Eyes
            levelState.Instances.Positions[eyesContainerId, 0] = new Float2KeyState(runData.eyesPosition);
            levelState.Instances.Rotations[eyesContainerId, 0] = new FloatKeyState(runData.eyesAngle);
            levelState.Instances.Scales[eyesContainerId, 0] = new Float2KeyState(runData.eyesScale);
            
            levelState.TextInstances.Texts[leftEyeTextId] = runData.leftEyeText.TruncateToFixedString<FixedString512Bytes>();
            levelState.TextInstances.Texts[rightEyeTextId] = runData.rightEyeText.TruncateToFixedString<FixedString512Bytes>();

            // Eyelids
            levelState.Instances.Scales[leftUpperEyelidId, 0] = new Float2KeyState(new float2(1f, runData.leftUpperEyelid));
            levelState.Instances.Scales[leftLowerEyelidId, 0] = new Float2KeyState(new float2(1f, runData.leftLowerEyelid));
            levelState.Instances.Scales[rightUpperEyelidId, 0] = new Float2KeyState(new float2(1f, runData.rightUpperEyelid));
            levelState.Instances.Scales[rightLowerEyelidId, 0] = new Float2KeyState(new float2(1f, runData.rightLowerEyelid));
            
            // Hands
            levelState.Instances.Rotations[handsContainerId, 0] = new FloatKeyState(runData.handsAngle);
            
            levelState.Instances.Positions[leftHandId, 0] = new Float2KeyState(runData.leftHandPosition);
            levelState.Instances.Rotations[leftHandId, 0] = new FloatKeyState(runData.leftHandAngle);
            var leftHandScale = runData.leftHandScale + new float2(runData.leftHandSquish, -runData.leftHandSquish);
            levelState.Instances.Scales[leftHandId, 0] = new Float2KeyState(leftHandScale);
            
            levelState.Instances.Positions[rightHandId, 0] = new Float2KeyState(runData.rightHandPosition);
            levelState.Instances.Rotations[rightHandId, 0] = new FloatKeyState(runData.rightHandAngle);
            var rightHandScale = runData.rightHandScale + new float2(runData.rightHandSquish, -runData.rightHandSquish);
            levelState.Instances.Scales[rightHandId, 0] = new Float2KeyState(rightHandScale);
            
            // Texts
            levelState.Instances.Positions[textsContainerId, 0] = new Float2KeyState(runData.textsPosition);
            levelState.Instances.Rotations[textsContainerId, 0] = new FloatKeyState(runData.textsAngle);
            levelState.Instances.Scales[textsContainerId, 0] = new Float2KeyState(runData.textsScale);
            
            levelState.TextInstances.Texts[textLeftTopId] = runData.textLeftTop.TruncateToFixedString<FixedString512Bytes>();
            levelState.TextInstances.Texts[textRightTopId] = runData.textRightTop.TruncateToFixedString<FixedString512Bytes>();
            levelState.TextInstances.Texts[textLeftBottomId] = runData.textLeftBottom.TruncateToFixedString<FixedString512Bytes>();
            levelState.TextInstances.Texts[textRightBottomId] = runData.textRightBottom.TruncateToFixedString<FixedString512Bytes>();
        }
    }
}