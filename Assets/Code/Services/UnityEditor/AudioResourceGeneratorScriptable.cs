#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Primitives.Resources;
using NaughtyAttributes;
using UnityEditor;
using UnityEngine;

namespace Services.UnityEditor
{
    [CreateAssetMenu(menuName = "Game/Generators/" + nameof(AudioResourceGeneratorScriptable),
        fileName = nameof(AudioResourceGeneratorScriptable))]
    public class AudioResourceGeneratorScriptable : ScriptableObject
    {
        [Header("Settings")]
        public DefaultAsset targetFolder;

        [Header("Content")]
        public List<AudioGroupEntry> groups = new();

        [Button]
        public void Generate()
        {
            var folderPath = AssetDatabase.GetAssetPath(targetFolder);
            if (string.IsNullOrEmpty(folderPath) || !AssetDatabase.IsValidFolder(folderPath))
            {
                Debug.LogError($"{nameof(AudioResourceGeneratorScriptable)}: target folder is not set or invalid.");
                return;
            }

            ClearFolder(folderPath);

            var nextId = AudioResourceId.MinGameDefinedValue;
            foreach (var entry in groups)
            {
                if (entry.group == null)
                {
                    Debug.LogWarning($"{nameof(AudioResourceGeneratorScriptable)}: skipped an entry with no group assigned.");
                    continue;
                }

                foreach (var clip in entry.clips)
                {
                    if (clip == null) continue;

                    var asset = CreateInstance<AudioResourceScriptable>();
                    asset.EditorSetData(new AudioResourceId(nextId), clip, entry.group);

                    var assetPath = $"{folderPath}/{nextId}_{clip.name}.asset";
                    AssetDatabase.CreateAsset(asset, assetPath);

                    nextId++;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ClearFolder(string folderPath)
        {
            var fullPath = Path.GetFullPath(folderPath);
            if (!Directory.Exists(fullPath)) return;

            foreach (var file in Directory.GetFiles(fullPath, "*", SearchOption.TopDirectoryOnly))
            {
                if (file.EndsWith(".meta")) continue;
                AssetDatabase.DeleteAsset($"{folderPath}/{Path.GetFileName(file)}");
            }
        }

        [System.Serializable]
        public class AudioGroupEntry
        {
            public AudioResourceGroupScriptable group;
            public List<AudioClip> clips = new();
        }
    }
}
#endif
