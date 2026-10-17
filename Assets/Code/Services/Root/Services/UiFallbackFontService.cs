using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using BH.Core.Services;
using BH.Services.Root.Utils;
using BH.Shared.Localization;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace BH.Services.Root.Services
{
    // A face only some text needs is loaded when it is needed: the panel's CJK fallbacks live in the
    // "UI Fonts CJK" Addressables group, not in the scene. Docs/Architecture/CJK_FONTS.md

    /// <summary> Loads the panel's CJK fallback faces and owns the panel's fallback list, in the order
    /// the reader's Han script asks for. </summary>
    public class UiFallbackFontService : IDisposable
    {
        private readonly PanelSettings _panelSettings;
        private readonly LocalizationService _localization;
        private readonly CancellationTokenSource _lifetime = new();
        private readonly List<AsyncOperationHandle<FontAsset>> _handles = new();
        private readonly List<FontAsset> _fonts = new();

        // A completion source, not Preserve(): a preserved task memoizes only after it completes, so a
        // second awaiter joining a load in flight throws "Already continuation registered".

        private UniTaskCompletionSource _load;

        /// <summary> The panel's list as the asset authored it, captured on the first write so
        /// <see cref="Dispose"/> can hand the shared asset back unchanged. </summary>
        private List<FontAsset> _authored;

        /// <summary> True once the load has run, whatever number of faces it got. </summary>
        public bool Loaded { get; private set; }

        public UiFallbackFontService(PanelSettings panelSettings, LocalizationService localization)
        {
            _panelSettings = panelSettings;
            _localization = localization;
        }

        /// <summary> Starts the load on the first call; every later call waits for that same load.
        /// Never throws for a face that fails - it is logged and left out. </summary>
        public UniTask LoadAsync(CancellationToken cancellation)
        {
            if (_load == null)
            {
                _load = new UniTaskCompletionSource();
                RunLoadAsync(_load, cancellation).Forget();
            }

            return _load.Task.AttachExternalCancellation(cancellation);
        }

        private async UniTaskVoid RunLoadAsync(UniTaskCompletionSource load, CancellationToken cancellation)
        {
            try
            {
                await LoadAllAsync(cancellation);
                load.TrySetResult();
            }
            catch (Exception exception)
            {
                load.TrySetException(exception);
            }
        }

        private async UniTask LoadAllAsync(CancellationToken cancellation)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token, cancellation);
            var stopwatch = Stopwatch.StartNew();
            try
            {
                foreach (var face in UiFallbackFonts.Authored)
                {
                    var handle = Addressables.LoadAssetAsync<FontAsset>(face.Address);
                    try
                    {
                        var font = await handle.ToUniTask(cancellationToken: linked.Token,
                            autoReleaseWhenCanceled: true);
                        if (handle.Status != AsyncOperationStatus.Succeeded || font == null)
                            throw new InvalidOperationException($"status {handle.Status}");

                        _handles.Add(handle);
                        _fonts.Add(font);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception exception)
                    {
                        BHLogger.LogError<UiFallbackFontService>(
                            $"CJK fallback '{face.Address}' did not load: {exception.Message}");
                        if (handle.IsValid()) Addressables.Release(handle);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }

            BHLogger.Log<UiFallbackFontService>(
                $"CJK fallbacks loaded: {_fonts.Count}/{UiFallbackFonts.Authored.Length} in {stopwatch.ElapsedMilliseconds} ms");
            Loaded = true;
            ApplyOrder();
        }

        /// <summary> Writes the loaded faces into the panel's list, the reader's own Han face first.
        /// Writes nothing before the load, and only when the order changes. </summary>
        public void ApplyOrder()
        {
            if (_fonts.Count == 0) return;

            var textSettings = _panelSettings == null ? null : _panelSettings.textSettings;
            if (textSettings == null) return;

            _authored ??= textSettings.fallbackFontAssets == null
                ? new List<FontAsset>()
                : new List<FontAsset>(textSettings.fallbackFontAssets);

            var families = _fonts.Select(font => font.faceInfo.familyName).ToArray();
            var order = UiFallbackFonts.Arrange(families, HanScript.Tag(_localization.Current))
                .Select(index => _fonts[index])
                .ToList();

            if (textSettings.fallbackFontAssets != null && order.SequenceEqual(textSettings.fallbackFontAssets))
                return;

            textSettings.fallbackFontAssets = order;
            BHLogger.Log<UiFallbackFontService>(
                $"Set Han fallback order: {string.Join(", ", order.Select(font => font.name))}");
        }

        public void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();

            var textSettings = _panelSettings == null ? null : _panelSettings.textSettings;
            if (textSettings != null && _authored != null)
                textSettings.fallbackFontAssets = _authored;
            _authored = null;

            foreach (var handle in _handles)
            {
                if (handle.IsValid()) Addressables.Release(handle);
            }

            _handles.Clear();
            _fonts.Clear();
        }
    }
}