using System;
using BH.Core;
using BH.Core.Services;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.SettingGroups;
using LightSide;
using UnityEngine;

namespace Test
{
    public class TestResourceLoading : MonoBehaviour
    {
        public string uri = "TestResources/Spear of Justice.mp3";
        public ResourceUriType uriType = ResourceUriType.LevelPath;
        public ResourceType type = ResourceType.Audio;
        
        public ResourceSettings resourceSettings;
        public AudioSource source;
        public SpriteRenderer spriteRenderer;
        public UniTextWorld text;
        
        private ResourceManager _resourceManager;

        private async void OnEnable()
        {
            // A scratch scene has no UserSettings behind it, so the defaults stand in for the
            // player's own timeout - this is a manual harness, not a composed app.
            _resourceManager = new ResourceManager(resourceSettings, new GeneralSettings());
            
            var resourceId = await _resourceManager.Load(uri, uriType, type);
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
                    spriteRenderer.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.zero);
                    break;
                case ResourceType.Audio:
                    source.clip = _resourceManager.GetAudio(resourceId);
                    source.Play();
                    break;
                case ResourceType.Font:
                    var font = _resourceManager.GetFont(resourceId);
                    text.Font = font;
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