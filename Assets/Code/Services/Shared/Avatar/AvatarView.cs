using System;
using LightSide;
using NaughtyAttributes;
using UnityEngine;

namespace BH.Services.Shared.Avatar
{
    public class AvatarView : MonoBehaviour
    {
        [SerializeField] public Transform root;
        [SerializeField] public Background background;
        [SerializeField] public Eye leftEye;
        [SerializeField] public Eye rightEye;

        [Button]
        public void ResetAvatar()
        {
            UpdateAvatar(default);
        }
        public void UpdateAvatar(AvatarData data)
        {
            background.SetTransforms(data.backgroundAngle, data.backgroundMaskAngle, data.backgroundSquish);
            leftEye.SetEyelids(data.leftUpperEyelid, data.leftLowerEyelid);
            rightEye.SetEyelids(data.rightUpperEyelid, data.rightLowerEyelid);
            leftEye.SetText(data.leftEyeText);
            rightEye.SetText(data.rightEyeText);
        }
        [Button]
        private void OnValidate()
        {
            background.OnValidate();
            leftEye.OnValidate();
            rightEye.OnValidate();
        }

        /// <summary> Runtime data for avatar (not skin) </summary>
        [Serializable]
        public struct AvatarData
        {
            [SerializeField] public float backgroundAngle;
            [SerializeField] public float backgroundMaskAngle;
            [SerializeField] public float backgroundSquish;
            
            [SerializeField] public float leftUpperEyelid;
            [SerializeField] public float leftLowerEyelid;
            [SerializeField] public float rightUpperEyelid;
            [SerializeField] public float rightLowerEyelid;
            
            [SerializeField] public string leftEyeText;
            [SerializeField] public string rightEyeText;
        }
        
        [Serializable]
        public struct Background
        {
            [SerializeField] public Transform background;
            [SerializeField] public ComponentBinding<SpriteMask> backgroundMask;
            [SerializeField] public ComponentBinding<SpriteRenderer> background1;
            [SerializeField] public ComponentBinding<SpriteRenderer> background2;
            [SerializeField] public ComponentBinding<SpriteRenderer> background3;
            [SerializeField] public ComponentBinding<SpriteRenderer> background4;
            
            public void OnValidate()
            {
                backgroundMask.OnValidate();
                background1.OnValidate();
                background2.OnValidate();
                background3.OnValidate();
                background4.OnValidate();
            }

            public void SetTransforms(float backgroundAngle, float backgroundMaskAngle, float backgroundSquish)
            {
                background.localRotation = Quaternion.Euler(0, 0, backgroundAngle);
                backgroundMask.transform.localRotation = Quaternion.Euler(0, 0, backgroundMaskAngle);
                backgroundMask.transform.localScale = new Vector3(1f + backgroundSquish, 1f - backgroundSquish, 1f);
            }
        }
        
        [Serializable]
        public struct Eye
        {
            [SerializeField] public Transform root;
            [SerializeField] public ComponentBinding<SpriteRenderer> background;
            [SerializeField] public ComponentBinding<UniTextWorld> text;
            [SerializeField] public ComponentBinding<SpriteRenderer> upperEyelid;
            [SerializeField] public ComponentBinding<SpriteRenderer> lowerEyelid;
            
            public void OnValidate()
            {
                background.OnValidate();
                text.OnValidate();
                upperEyelid.OnValidate();
                lowerEyelid.OnValidate();
            }

            public void SetEyelids(float upperProgress, float lowerProgress)
            {
                upperEyelid.transform.localScale = new Vector3(1f, upperProgress, 1f);
                upperEyelid.transform.localPosition = new Vector3(0f, 0.5f - upperProgress / 2f, 0f);
                lowerEyelid.transform.localScale = new Vector3(1f, lowerProgress, 1f);
                lowerEyelid.transform.localPosition = new Vector3(0f, -0.5f + lowerProgress / 2f, 0f);
            }

            public void SetText(string eyeText)
            {
                text.component.SetText(eyeText);
            }
        }
        
        [Serializable]
        public struct ComponentBinding<TComponent> where TComponent : Component
        {
            [SerializeField] public TComponent component;
            [SerializeField, ReadOnly, AllowNesting] public Transform transform;

            public void OnValidate()
            {
                if (component)
                    transform = component.transform;
            }
        }
    }
}