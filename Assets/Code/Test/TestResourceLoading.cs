using System;
using BHSDK.Models.Base;
using BHSDK.Models.Enum.Resources;
using BHSDK.Models.Resources;
using Core.Services;
using UnityEngine;

namespace Test
{
    public class TestResourceLoading : MonoBehaviour
    {
        public string uri = "TestResources/Spear of Justice.mp3";
        public ResourceUriType uriType = ResourceUriType.RelativePath;
        public ResourceType type = ResourceType.Audio;
        
        public AudioSource source;
        public SpriteRenderer spriteRenderer;
        
        private ResourceManager _resourceManager;

        private async void OnEnable()
        {
            _resourceManager = new ResourceManager();
            
            var resource = ResourceKey.Construct(type, uriType, uri);
            var context = new ResourceContext(Application.streamingAssetsPath);
            var success = await _resourceManager.Load(resource, context);
            Debug.Log(success);

            switch (type)
            {
                case ResourceType.Bytes:
                    Debug.Log(_resourceManager.GetBytes(resource));
                    break;
                case ResourceType.Text:
                    Debug.Log(_resourceManager.GetText(resource));
                    break;
                case ResourceType.Texture:
                    var texture = _resourceManager.GetTexture(resource);
                    spriteRenderer.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.zero);
                    break;
                case ResourceType.Audio:
                    source.clip = _resourceManager.GetAudio(resource);
                    source.Play();
                    break;
                case ResourceType.Font:
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        private void OnDisable()
        {
            source.Stop();
            source.clip = null;
            spriteRenderer.sprite = null;
            _resourceManager.Dispose();
        }
    }
}