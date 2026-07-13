using System;
using System.Collections.Generic;
using BH.Core;
using BH.Shared.Utils;
using UniRx;
using UnityEngine;
using UnityEngine.Pool;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Dynamic pool of AudioSources for previewing audio resources in the level editor UI
    /// (see LevelAudiosView) — exists only in GameEditor, has nothing to do with gameplay audio
    /// (that's GamePlayer/Providers/AudioProvider, a separate fixed-size pool). Built on
    /// ObjectPoolFactory.CreateComponentToggleGo, so it auto-expands (no fixed capacity besides
    /// its generous maxSize) via GameResources.TrackPrefab, the same AudioSource prefab
    /// AudioProvider uses for gameplay.
    ///
    /// A source is returned/disabled to the pool both when the caller explicitly Stops it and
    /// when playback finishes naturally — AudioSource has no completion callback, so Tick()
    /// detects that by checking isPlaying + time (an AudioSource that's merely paused keeps its
    /// last time position; one that ran to the end resets time to 0, which is the only signal
    /// available to tell the two apart from the outside).
    /// </summary>
    public class EditorAudioService : ITickable, IDisposable
    {
        private readonly Transform _root;
        private readonly ObjectPool<AudioSource> _pool;
        private readonly List<AudioSource> _active = new();

        private readonly Subject<AudioSource> _finished = new();
        /// <summary> Fires whenever a source is released back to the pool — both from an explicit Stop() and from playback finishing on its own. </summary>
        public IObservable<AudioSource> Finished => _finished;

        public EditorAudioService(GameResources gameResources)
        {
            _root = new GameObject("EditorAudioSources").transform;
            _pool = ObjectPoolFactory.CreateComponentToggleGo(gameResources.TrackPrefab);
        }

        public AudioSource Play(AudioClip clip)
        {
            var source = _pool.Get();
            source.transform.SetParent(_root, false);
            source.clip = clip;
            source.loop = false;
            source.Play();
            _active.Add(source);
            return source;
        }
        public void Pause(AudioSource source) => source.Pause();
        public void Resume(AudioSource source) => source.UnPause();

        public void Stop(AudioSource source)
        {
            if (!_active.Remove(source)) return;
            Release(source);
        }

        public void Tick()
        {
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var source = _active[i];
                if (source.isPlaying) continue;
                if (source.time > 0f) continue; // paused mid-clip (time retained) — leave it alone

                _active.RemoveAt(i);
                Release(source);
            }
        }

        private void Release(AudioSource source)
        {
            source.Stop();
            source.clip = null;
            _pool.Release(source);
            _finished.OnNext(source);
        }

        public void Dispose()
        {
            foreach (var source in _active)
            {
                source.Stop();
                source.clip = null;
            }
            _active.Clear();
            _finished.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }
    }
}
