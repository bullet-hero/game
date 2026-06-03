using System;
using BH.Core;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Extensions;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Game.Models
{
    [Serializable]
    public struct AvatarData
    {
        [Header("Core")]
        public int objectId;
        public int backgroundShadowId;
        public int backgroundId;
        
        [Header("Eyes")]
        public int eyesContainerId;
        
        public int leftEyeContainerId;
        public int leftEyeId;
        public int leftUpperEyelidId;
        public int leftLowerEyelidId;
        public int leftEyeTextId;
        
        public int rightEyeContainerId;
        public int rightEyeId;
        public int rightUpperEyelidId;
        public int rightLowerEyelidId;
        public int rightEyeTextId;
        
        [Header("Texts")]
        public int textsContainerId;
        public int textLeftTopId;
        public int textRightTopId;
        public int textLeftBottomId;
        public int textRightBottomId;
        
        [Header("Hands")]
        public int handsContainerId;
        public int leftHandId;
        public int rightHandId;
        
        public void TakeIds(LevelStateInframePool inframePool)
        {
            objectId = inframePool.Get();
            backgroundShadowId = inframePool.Get();
            backgroundId = inframePool.Get();
            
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
            inframePool.Return(objectId);
            inframePool.Return(backgroundShadowId);
            inframePool.Return(backgroundId);
            
            inframePool.Return(eyesContainerId);
            
            inframePool.Return(leftEyeContainerId);
            inframePool.Return(leftEyeId);
            inframePool.Return(leftUpperEyelidId);
            inframePool.Return(leftLowerEyelidId);
            inframePool.Return(leftEyeTextId);
            
            inframePool.Return(rightEyeContainerId);
            inframePool.Return(rightEyeId);
            inframePool.Return(rightUpperEyelidId);
            inframePool.Return(rightLowerEyelidId);
            inframePool.Return(rightEyeTextId);
            
            inframePool.Return(textsContainerId);
            inframePool.Return(textLeftTopId);
            inframePool.Return(textRightTopId);
            inframePool.Return(textLeftBottomId);
            inframePool.Return(textRightBottomId);
            
            inframePool.Return(handsContainerId);
            inframePool.Return(leftHandId);
            inframePool.Return(rightHandId);
        }

        public void Add(AvatarTransformData data, LevelStateBuilder stateBuilder, ref LevelState levelState)
        {
            var white = new ColorKeyState(color.white);
            var textInstance = new TextInstance(0);
            var textFontSize = new FloatKeyState(50f);
            var eyesTextFontSize = new FloatKeyState(20f);
            
            stateBuilder.AddInframeRect(objectId, IdRules.NullObjectId, true,
                data.objectTransform, ref levelState);
            stateBuilder.AddInframeTexture(backgroundShadowId, objectId, true,
                TextureInstance.Square, data.backgroundShadowTransform, white, ref levelState);
            stateBuilder.AddInframeTexture(backgroundId, objectId, true,
                TextureInstance.Square, data.backgroundTransform, white, ref levelState);
            
            stateBuilder.AddInframeRect(eyesContainerId, objectId, true,
                data.eyesContainerTransform, ref levelState);
            
            stateBuilder.AddInframeRect(leftEyeContainerId, eyesContainerId, true,
                data.leftEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeTexture(leftEyeId, leftEyeContainerId, true,
                TextureInstance.Circle, data.leftEyeTransform, white, ref levelState);
            stateBuilder.AddInframeTexture(leftUpperEyelidId, leftEyeId, true,
                TextureInstance.Square, data.leftUpperEyelidTransform, white, ref levelState);
            stateBuilder.AddInframeTexture(leftLowerEyelidId, leftEyeId, true,
                TextureInstance.Square, data.leftLowerEyelidTransform, white, ref levelState);
            stateBuilder.AddInframeText(leftEyeTextId, leftEyeContainerId, true,
                textInstance, data.leftEyeTextTransform, string.Empty, white, eyesTextFontSize, ref levelState);
            
            stateBuilder.AddInframeRect(rightEyeContainerId, eyesContainerId, true,
                data.rightEyeContainerTransform, ref levelState);
            stateBuilder.AddInframeTexture(rightEyeId, rightEyeContainerId, true,
                TextureInstance.Circle, data.rightEyeTransform, white, ref levelState);
            stateBuilder.AddInframeTexture(rightUpperEyelidId, rightEyeId, true,
                TextureInstance.Square, data.rightUpperEyelidTransform, white, ref levelState);
            stateBuilder.AddInframeTexture(rightLowerEyelidId, rightEyeId, true,
                TextureInstance.Square, data.rightLowerEyelidTransform, white, ref levelState);
            stateBuilder.AddInframeText(rightEyeTextId, rightEyeContainerId, true,
                textInstance, data.rightEyeTextTransform, string.Empty, white, eyesTextFontSize, ref levelState);
            
            stateBuilder.AddInframeRect(textsContainerId, objectId, true,
                data.textsContainerTransform, ref levelState);
            stateBuilder.AddInframeText(textLeftTopId, textsContainerId, true,
                textInstance, data.textLeftTopTransform, string.Empty, white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(textRightTopId, textsContainerId, true,
                textInstance, data.textRightTopTransform, string.Empty, white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(textLeftBottomId, textsContainerId, true,
                textInstance, data.textLeftBottomTransform, string.Empty, white, textFontSize, ref levelState);
            stateBuilder.AddInframeText(textRightBottomId, textsContainerId, true,
                textInstance, data.textRightBottomTransform, string.Empty, white, textFontSize, ref levelState);
            
            stateBuilder.AddInframeRect(handsContainerId, objectId, true,
                data.handsContainerTransform, ref levelState);
            stateBuilder.AddInframeTexture(leftHandId, handsContainerId, true,
                TextureInstance.Square, data.leftHandTransform, white, ref levelState);
            stateBuilder.AddInframeTexture(rightHandId, handsContainerId, true,
                TextureInstance.Square, data.rightHandTransform, white, ref levelState);
        }
        public void Remove(LevelStateBuilder stateBuilder, ref LevelState levelState)
        {
            stateBuilder.RemoveInframeTexture(rightHandId, ref levelState);
            stateBuilder.RemoveInframeTexture(leftHandId, ref levelState);
            stateBuilder.RemoveInframeRect(handsContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(textRightBottomId, ref levelState);
            stateBuilder.RemoveInframeText(textLeftBottomId, ref levelState);
            stateBuilder.RemoveInframeText(textRightTopId, ref levelState);
            stateBuilder.RemoveInframeText(textLeftTopId, ref levelState);
            stateBuilder.RemoveInframeRect(textsContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(rightEyeTextId, ref levelState);
            stateBuilder.RemoveInframeTexture(rightLowerEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(rightUpperEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(rightEyeId, ref levelState);
            stateBuilder.RemoveInframeRect(rightEyeContainerId, ref levelState);
            
            stateBuilder.RemoveInframeText(leftEyeTextId, ref levelState);
            stateBuilder.RemoveInframeTexture(leftLowerEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(leftUpperEyelidId, ref levelState);
            stateBuilder.RemoveInframeTexture(leftEyeId, ref levelState);
            stateBuilder.RemoveInframeRect(leftEyeContainerId, ref levelState);
            
            stateBuilder.RemoveInframeRect(eyesContainerId, ref levelState);
            
            stateBuilder.RemoveInframeTexture(backgroundId, ref levelState);
            stateBuilder.RemoveInframeTexture(backgroundShadowId, ref levelState);
            stateBuilder.RemoveInframeRect(objectId, ref levelState);
        }

        public void SetTransforms(AvatarTransformData data, ref LevelState levelState)
        {
            levelState.Instances.SetInframe(objectId, data.objectTransform);
            levelState.Instances.SetInframe(backgroundShadowId, data.backgroundShadowTransform);
            levelState.Instances.SetInframe(backgroundId, data.backgroundTransform);
            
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
        public void SetSkin(AvatarSkin skin, ref LevelState levelState)
        {
            var colorBackground = new ColorKeyState(skin.colorBackground);
            var colorEyes = new ColorKeyState(skin.colorEyes);
            var colorHands = new ColorKeyState(skin.colorHands);
            var colorShadow = new ColorKeyState(skin.colorShadow);
            
            levelState.TextureInstances.ClrStates.SetElement(backgroundId, 0, colorBackground);
            levelState.TextureInstances.TextureInstances[backgroundId] = new TextureInstance(skin.backgroundTextureId);
            levelState.TextureInstances.ClrStates.SetElement(leftUpperEyelidId, 0, colorBackground);
            levelState.TextureInstances.ClrStates.SetElement(leftLowerEyelidId, 0, colorBackground);
            levelState.TextureInstances.ClrStates.SetElement(rightUpperEyelidId, 0, colorBackground);
            levelState.TextureInstances.ClrStates.SetElement(rightLowerEyelidId, 0, colorBackground);
            
            levelState.TextureInstances.ClrStates.SetElement(leftEyeId, 0, colorEyes);
            levelState.TextureInstances.ClrStates.SetElement(rightEyeId, 0, colorEyes);
            
            levelState.TextureInstances.ClrStates.SetElement(leftHandId, 0, colorHands);
            levelState.TextureInstances.ClrStates.SetElement(rightHandId, 0, colorHands);
            
            levelState.TextureInstances.ClrStates.SetElement(backgroundShadowId, 0, colorShadow);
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
            
            levelState.Instances.Instances[backgroundId] = Instance.GetTexture(showBackground);
            levelState.Instances.Instances[backgroundShadowId] = Instance.GetTexture(showShadows);
            levelState.Instances.Instances[eyesContainerId] = Instance.GetRect(showEyes);
            
            levelState.Instances.Instances[leftUpperEyelidId] = Instance.GetTexture(showEyelids);
            levelState.Instances.Instances[leftLowerEyelidId] = Instance.GetTexture(showEyelids);
            levelState.Instances.Instances[rightUpperEyelidId] = Instance.GetTexture(showEyelids);
            levelState.Instances.Instances[rightLowerEyelidId] = Instance.GetTexture(showEyelids);
            
            levelState.Instances.Instances[leftEyeTextId] = Instance.GetText(showEyeTexts);
            levelState.Instances.Instances[rightEyeTextId] = Instance.GetText(showEyeTexts);
            
            levelState.Instances.Instances[handsContainerId] = Instance.GetRect(showHands);
            levelState.Instances.Instances[textsContainerId] = Instance.GetRect(showCornerTexts);
            
            // Core
            levelState.Instances.Positions[objectId, 0] = new Float2KeyState(runData.avatarPosition);
            levelState.Instances.Scales[objectId, 0] = new Float2KeyState(runData.avatarScale);
            
            levelState.Instances.Rotations[backgroundId, 0] = new FloatKeyState(runData.avatarAngle);
            var scale = new float2(1f + runData.backgroundSquish, 1f - runData.backgroundSquish);
            levelState.Instances.Scales[backgroundId, 0] = new Float2KeyState(scale);

            levelState.Instances.Positions[backgroundShadowId, 0] = new Float2KeyState(runData.backgroundShadowOffset);
            levelState.Instances.Rotations[backgroundShadowId, 0] = new FloatKeyState(runData.avatarAngle);
            levelState.Instances.Scales[backgroundShadowId, 0] = new Float2KeyState(scale);
            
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