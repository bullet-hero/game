using System;
using BH.Core;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class CameraColorService : IInitializable, IDisposable
    {
        private readonly ScopeManager _scopeManager;
        private readonly GameResources _gameResources;
        private readonly Camera _camera;
        
        private readonly CompositeDisposable _disposables;

        public CameraColorService(ScopeManager scopeManager, GameResources gameResources, Camera camera)
        {
            _scopeManager = scopeManager;
            _gameResources = gameResources;
            _camera = camera;
            
            _disposables = new CompositeDisposable(2);
            _camera.backgroundColor = _gameResources.LoadingColor;
        }

        public void Initialize()
        {
            // _scopeManager.OnLoad.Subscribe(OnLoad).AddTo(_disposables);
            _scopeManager.OnUnloaded.Subscribe(OnUnloaded).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        private void OnLoad(string key)
        {
            SetDefault();
        }
        private void OnUnloaded(string key)
        {
            SetLoading();
        }
        
        public void SetDefault()
        {
            _camera.backgroundColor = _gameResources.DefaultColor;
        }
        public void SetLoading()
        {
            _camera.backgroundColor = _gameResources.LoadingColor;
        }
        public void Set(Color color)
        {
            _camera.backgroundColor = color;
        }
    }
}