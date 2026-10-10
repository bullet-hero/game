using System;
using BH.Core.Services;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Focus loss is the last moment a phone guarantees: flushes the pending debounced save synchronously
    // (also on quit). A desktop alt-tab flushes too - one early write beats a second rule.

    /// <summary> Writes a pending debounced save when the app loses focus or quits. </summary>
    public sealed class PendingSaveFlushService : IInitializable, IDisposable
    {
        private readonly FileLoaderService _fileLoader;

        public PendingSaveFlushService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        public void Initialize()
        {
            Application.focusChanged += OnFocusChanged;
            Application.quitting += OnQuitting;
        }

        public void Dispose()
        {
            Application.focusChanged -= OnFocusChanged;
            Application.quitting -= OnQuitting;
        }

        private void OnFocusChanged(bool focused)
        {
            if (!focused) _fileLoader.FlushPendingBlocking();
        }

        private void OnQuitting() => _fileLoader.FlushPendingBlocking();
    }
}
