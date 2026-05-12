using System;
using BHSDK.Models.Enum.Resources;
using BHSDK.Models.Resources;
using Core.Services;
using LightSide;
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
        public UniTextWorld text;
        
        private ResourceManager _resourceManager;

        private async void OnEnable()
        {
            _resourceManager = new ResourceManager(5);
            
            var context = new ResourceContext(Application.streamingAssetsPath);
            var resourceId = await _resourceManager.Load(uri, uriType, type, context);
            Debug.Log($"Resource ID: {resourceId}");

            switch (type)
            {
                case ResourceType.Bytes:
                    Debug.Log(_resourceManager.GetBytes(resourceId));
                    break;
                case ResourceType.Text:
                    Debug.Log(_resourceManager.GetText(resourceId));
                    break;
                case ResourceType.Texture:
                    var texture = _resourceManager.GetTexture(resourceId);

                    var data = texture.GetPixelData<Color32>(0);
                    Debug.Log($"{data.Length}, {data[0]}");
                    data.Dispose();
                    
                    spriteRenderer.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.zero);
                    break;
                case ResourceType.Audio:
                    source.clip = _resourceManager.GetAudio(resourceId);
                    source.Play();
                    break;
                case ResourceType.Font:
                    var font = _resourceManager.GetFont(resourceId);
                    var fontStack = ScriptableObject.CreateInstance<UniTextFontStack>();
                    fontStack.families = new FontFamily[] { new() { primary = font } };
                    text.FontStack = fontStack;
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
            text.FontStack = null;
            _resourceManager.Dispose();
        }
    }
}