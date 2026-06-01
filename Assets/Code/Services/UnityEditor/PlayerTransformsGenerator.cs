#if UNITY_EDITOR
using BH.Services.Game.Models;
using BH.Shared.Transforms;
using NaughtyAttributes;
using UnityEngine;

namespace Services.UnityEditor
{
    public class PlayerTransformsGenerator : MonoBehaviour
    {
        public AvatarTransformData transformData;
        
        [Header("Core")]
        public Transform objectTransform;
        public Transform backgroundTransform;
        
        [Header("Eyes")]
        public Transform eyesContainerTransform;
        [Space]
        public Transform leftEyeContainerTransform;
        public Transform leftEyeTransform;
        public Transform leftUpperEyelidTransform;
        public Transform leftLowerEyelidTransform;
        public Transform leftEyeTextTransform;
        [Space]
        public Transform rightEyeContainerTransform;
        public Transform rightEyeTransform;
        public Transform rightUpperEyelidTransform;
        public Transform rightLowerEyelidTransform;
        public Transform rightEyeTextTransform;
        
        [Header("Texts")]
        public Transform textsContainerTransform;
        public Transform textLeftTopTransform;
        public Transform textRightTopTransform;
        public Transform textLeftBottomTransform;
        public Transform textRightBottomTransform;
        
        [Header("Hands")]
        public Transform handsContainerTransform;
        public Transform leftHandTransform;
        public Transform rightHandTransform;

        [Button]
        public void Generate()
        {
            transformData.objectTransform = new RectTransform2D(objectTransform);
            transformData.backgroundTransform = new RectTransform2D(backgroundTransform);
            
            transformData.eyesContainerTransform = new RectTransform2D(eyesContainerTransform);
            
            transformData.leftEyeContainerTransform = new RectTransform2D(leftEyeContainerTransform);
            transformData.leftEyeTransform = new RectTransform2D(leftEyeTransform);
            transformData.leftUpperEyelidTransform = new RectTransform2D(leftUpperEyelidTransform);
            transformData.leftLowerEyelidTransform = new RectTransform2D(leftLowerEyelidTransform);
            transformData.leftEyeTextTransform = new RectTransform2D(leftEyeTextTransform);
            
            transformData.rightEyeContainerTransform = new RectTransform2D(rightEyeContainerTransform);
            transformData.rightEyeTransform = new RectTransform2D(rightEyeTransform);
            transformData.rightUpperEyelidTransform = new RectTransform2D(rightUpperEyelidTransform);
            transformData.rightLowerEyelidTransform = new RectTransform2D(rightLowerEyelidTransform);
            transformData.rightEyeTextTransform = new RectTransform2D(rightEyeTextTransform);
            
            transformData.textsContainerTransform = new RectTransform2D(textsContainerTransform);
            transformData.textLeftTopTransform = new RectTransform2D(textLeftTopTransform);
            transformData.textRightTopTransform = new RectTransform2D(textRightTopTransform);
            transformData.textLeftBottomTransform = new RectTransform2D(textLeftBottomTransform);
            transformData.textRightBottomTransform = new RectTransform2D(textRightBottomTransform);
            
            transformData.handsContainerTransform = new RectTransform2D(handsContainerTransform);
            transformData.leftHandTransform = new RectTransform2D(leftHandTransform);
            transformData.rightHandTransform = new RectTransform2D(rightHandTransform);
        }
    }
}
#endif