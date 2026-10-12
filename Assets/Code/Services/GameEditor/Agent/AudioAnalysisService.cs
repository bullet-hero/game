using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.SDK.Agent;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Services.AudioAnalysis;
using BH.SDK.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Agent;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> One analysed clip: the map, and whether it came from a cache. </summary>
    public sealed class AgentAudioAnalysis
    {
        public AudioResourceId Resource { get; }
        public AudioMap Map { get; }
        public bool Cached { get; }

        public AgentAudioAnalysis(AudioResourceId resource, AudioMap map, bool cached)
        {
            Resource = resource;
            Map = map;
            Cached = cached;
        }
    }

    // The PCM is read in chunks and downmixed as it goes, so only the mono array is held (the plan's S4).
    // A clip with no local file is analysed but cached in memory only, keyed by the clip object.

    /// <summary> Hears a level audio resource through <see cref="AudioAnalyzer"/>: its loaded clip read on
    /// the main thread, analysed on the thread pool, cached per session and on disk at
    /// <c>persistentDataPath/mcp/cache/audio/&lt;sha256&gt;.json</c>. </summary>
    public sealed class AudioAnalysisService : IDisposable
    {
        private const int ChunkFrames = 1 << 16;
        private const int ChunksPerYield = 16;

        private readonly GameData _gameData;
        private readonly RegistryManager _registries;
        private readonly Dictionary<string, AudioMap> _maps = new();
        private readonly Dictionary<AudioClip, AudioMap> _clipMaps = new();
        private readonly CancellationTokenSource _lifetime = new();

        private float[] _chunk = Array.Empty<float>();
        private string _cacheDirectory;

        public AudioAnalysisService(GameData gameData, RegistryManager registries)
        {
            _gameData = gameData;
            _registries = registries;
        }

        /// <summary> The map of <paramref name="resource"/>, computed only when no cache holds one made by
        /// this <see cref="AudioAnalysisRules.MapVersion"/>. Main thread in, main thread out. </summary>
        /// <exception cref="AgentException"> <c>no_level</c>, <c>not_found</c>, or <c>internal</c> when the
        /// clip's samples cannot be read. </exception>
        public async UniTask<AgentAudioAnalysis> AnalyzeAsync(AudioResourceId resource, CancellationToken token)
        {
            if (!_gameData.ValidLevel)
                throw new AgentException(AgentErrorCode.NoLevel, "The editor has no level open.");

            if (!_registries.Audios.TryGetClip(resource, out var clip) || clip == null)
                throw new AgentException(AgentErrorCode.NotFound,
                    $"Audio resource {resource.value} is not loaded (no such resource, or its file failed to " +
                    "load); resources_list kind audios names the ones there are.");

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, _lifetime.Token);
            var cancel = linked.Token;

            _cacheDirectory ??= Path.Combine(Application.persistentDataPath, "mcp", "cache", "audio");
            var directory = _cacheDirectory;
            _gameData.Level.Resources.Audios.TryGetValue(resource, out var model);
            var source = LocalPath(model);

            var hash = source == null
                ? null
                : await UniTask.RunOnThreadPool(() => Hash(source), cancellationToken: cancel);
            var cacheFile = hash == null ? null : Path.Combine(directory, hash + ".json");

            if (hash != null ? _maps.TryGetValue(hash, out var held) : _clipMaps.TryGetValue(clip, out held))
                return new AgentAudioAnalysis(resource, held, true);

            if (cacheFile != null)
            {
                var stored = await UniTask.RunOnThreadPool(() => ReadCache(cacheFile), cancellationToken: cancel);
                if (stored != null)
                {
                    _maps[hash] = stored;
                    return new AgentAudioAnalysis(resource, stored, true);
                }
            }

            var rate = clip.frequency;
            var mono = await ReadMono(clip, resource, cancel);

            AudioMap map;
            string failure = null;
            await UniTask.SwitchToThreadPool();
            try
            {
                map = AudioAnalyzer.Analyze(mono, rate, AudioAnalysisSettings.Default, cancel);
                if (cacheFile != null) failure = WriteCache(cacheFile, map);
            }
            finally
            {
                await UniTask.SwitchToMainThread();
            }

            if (failure != null) BHLogger.LogWarning<AudioAnalysisService>(failure);
            if (hash != null) _maps[hash] = map;
            else _clipMaps[clip] = map;
            return new AgentAudioAnalysis(resource, map, false);
        }

        public void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        private async UniTask<float[]> ReadMono(AudioClip clip, AudioResourceId resource, CancellationToken cancel)
        {
            // A game preset is loaded on demand: no track has played it yet.
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.loadState == AudioDataLoadState.Unloaded
                && clip.LoadAudioData())
                await UniTask.WaitUntil(() => clip.loadState != AudioDataLoadState.Loading, cancellationToken: cancel);

            if (clip.loadState != AudioDataLoadState.Loaded || clip.loadType != AudioClipLoadType.DecompressOnLoad)
                throw new AgentException(AgentErrorCode.Refused,
                    $"Audio resource {resource.value} cannot be read sample by sample (load type " +
                    $"{clip.loadType}, state {clip.loadState}); analyse a level audio (resources_list audios, " +
                    "marked level) instead.");

            var channels = Math.Max(1, clip.channels);
            var total = clip.samples;
            var mono = new float[total];
            if (_chunk.Length != ChunkFrames * channels) _chunk = new float[ChunkFrames * channels];

            for (int offset = 0, chunk = 1; offset < total; offset += ChunkFrames, chunk++)
            {
                if (clip == null || !clip.GetData(_chunk, offset))
                    throw new AgentException(AgentErrorCode.Internal,
                        $"Audio resource {resource.value} refused to give its samples at {offset}.");

                // Past the clip's end GetData wraps to its start; those samples are not used.
                var count = Math.Min(ChunkFrames, total - offset);
                Downmix(_chunk, channels, mono, offset, count);

                if (chunk % ChunksPerYield == 0) await UniTask.Yield(PlayerLoopTiming.Update, cancel);
            }

            return mono;
        }

        private static void Downmix(float[] interleaved, int channels, float[] mono, int offset, int count)
        {
            if (channels == 1)
            {
                Array.Copy(interleaved, 0, mono, offset, count);
                return;
            }

            var scale = 1f / channels;
            for (int frame = 0, sample = 0; frame < count; frame++)
            {
                var sum = 0f;
                for (var c = 0; c < channels; c++) sum += interleaved[sample++];
                mono[offset + frame] = sum * scale;
            }
        }

        private string LocalPath(AudioResource model)
        {
            if (model?.Sources == null) return null;

            foreach (var key in model.Sources)
            {
                if (key == null || string.IsNullOrEmpty(key.Uri)) continue;
                try
                {
                    switch (key.UriType)
                    {
                        case ResourceUriType.AbsolutePath when File.Exists(key.Uri):
                            return key.Uri;
                        case ResourceUriType.LevelPath:
                            var level = _gameData.ResourceContext.LevelBase;
                            if (string.IsNullOrEmpty(level)) continue;
                            var path = Path.Combine(level, key.Uri);
                            if (File.Exists(path)) return path;
                            break;
                    }
                }
                catch (ArgumentException)
                {
                    // A uri that is not a path (a content:// location) has no file to hash.
                }
            }

            return null;
        }

        private static string Hash(string path)
        {
            try
            {
                // The bare hex: the "sha256:" prefix is not a legal file name on Windows.
                using var stream = File.OpenRead(path);
                return ContentHashUtils.Sha256(stream).Substring(ContentHashUtils.Sha256Prefix.Length);
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static AudioMap ReadCache(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                var map = JsonConvert.DeserializeObject<AudioMap>(File.ReadAllText(file));
                return map != null && map.Version == AudioAnalysisRules.MapVersion ? map : null;
            }
            catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        // Runs off the main thread, so it returns the failure for the caller to log.
        private static string WriteCache(string file, AudioMap map)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                FileLoaderService.WriteTextAtomic(file, JsonConvert.SerializeObject(map));
                return null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                                  or InvalidOperationException)
            {
                return $"The audio analysis was not cached at '{file}': {exception.Message}";
            }
        }
    }
}
