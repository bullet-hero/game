using System.Collections.Generic;
using BH.SDK.Models.Primitives.Resources;
using UnityEngine;

namespace BH.Core.Services.Registries
{
    public class AudioRegistry
    {
        private readonly Dictionary<AudioClip, AudioResourceId> _clip2Id;
        private readonly Dictionary<AudioResourceId, AudioClip> _id2Clip;
        
        public AudioResourceId GetAudioResourceId(AudioClip font) => _clip2Id[font];
        public AudioClip GetClip(AudioResourceId audioResourceId) => _id2Clip[audioResourceId];
        public bool TryGetClip(AudioResourceId audioResourceId, out AudioClip clip) => _id2Clip.TryGetValue(audioResourceId, out clip);
        
        public IEnumerable<AudioClip> Clips => _clip2Id.Keys;
        public IEnumerable<AudioResourceId> AudioResourceId => _clip2Id.Values;
        public int Count => _clip2Id.Count;
        
        public AudioRegistry(int initialCapacity = 16)
        {
            _clip2Id = new Dictionary<AudioClip, AudioResourceId>(initialCapacity);
            _id2Clip = new Dictionary<AudioResourceId, AudioClip>(initialCapacity);
        }
        
        public void Register(AudioResourceId audioResourceId, AudioClip clip)
        {
            if (_clip2Id.TryAdd(clip, audioResourceId))
                _id2Clip[audioResourceId] = clip;
            // Debug.Log($"hashCode: {texture.GetHashCode()}, batchMaterialId: {batchMaterialId.value}");
        }
        public void Unregister(AudioResourceId audioResourceId)
        {
            if (_id2Clip.Remove(audioResourceId, out var audioClip))
                _clip2Id.Remove(audioClip);
        }
        public void Unregister(AudioClip clip)
        {
            if (_clip2Id.Remove(clip, out var index))
                _id2Clip.Remove(index);
        }
        public void Clear()
        {
            _clip2Id.Clear();
            _id2Clip.Clear();
        }
    }
}