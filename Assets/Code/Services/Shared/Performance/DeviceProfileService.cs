using System;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK;
using BH.SDK.Models;
using BH.SDK.Models.Device;
using BH.SDK.Models.Meta;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Utils.Performance;
using BH.SDK.Versions;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace BH.Services.Shared.Performance
{
    // The measured profile is the device's own file; it is bound to the device it was measured on and left
    // behind by profile transfer and cloud sync (ProfileLayout's whitelist never names it).

    /// <summary> The profile a score is computed with: this device's own measurement when it is usable,
    /// otherwise the reference device of its platform. </summary>
    public sealed class DeviceProfileService : IDisposable
    {
        // The Editor and a desktop build share the persistent folder and the device, and the Editor runs
        // many times slower: its measurement in the build's file would score every level too heavy there.
        private const string EditorFileName = "device_profile_editor.json";

        private readonly FileLoaderService _fileLoader;
        private readonly Subject<DeviceProfile> _changed = new();

        private DeviceProfile _measured;

        public DeviceProfileService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
            Reference = DefaultReference(Application.isMobilePlatform);
            Active = ReferenceDeviceProfiles.For(Reference);
        }

        /// <summary> Raised with <see cref="Active"/> whenever it changes. </summary>
        public IObservable<DeviceProfile> Changed => _changed;

        /// <summary> The profile scores use; null when nothing usable exists, which scores as unknown. </summary>
        public DeviceProfile Active { get; private set; }

        /// <summary> The last measurement read or written, usable or not - what the settings screen shows. </summary>
        public DeviceProfile Measured => _measured;

        /// <summary> Whether <see cref="Active"/> is this device's own measurement. </summary>
        public bool IsMeasured => Active != null && ReferenceEquals(Active, _measured);

        /// <summary> The reference device standing in for this one. </summary>
        public ReferenceDevice Reference { get; }

        /// <summary> Reads the device's own file. A missing, foreign, stale or newer one leaves the reference
        /// standing. </summary>
        public async UniTask Load(CancellationToken token = default)
        {
            DeviceProfile profile = null;
            var path = PathUtils.GetPath(BasePathType.PersistentData, FileName);
            if (File.Exists(path))
            {
                try
                {
                    profile = await _fileLoader.Load<DeviceProfile>(BasePathType.PersistentData, FileName, token);
                }
                catch (NewerGenerationException e)
                {
                    BHLogger.LogWarning<DeviceProfileService>($"{FileName} is from a newer build ({e.Message})");
                }
            }

            Use(profile);
        }

        /// <summary> Writes a fresh measurement and uses it if it is usable. The caller holds the busy slot. </summary>
        public async UniTask Save(DeviceProfile profile, CancellationToken token = default)
        {
            await _fileLoader.Save(BasePathType.PersistentData, FileName, profile, token);
            Use(profile);
        }

        /// <summary> The file this process reads and writes; the Editor keeps its own. </summary>
        public static string FileName => Application.isEditor ? EditorFileName : FileNames.DeviceProfileFileName;

        /// <summary> Scores a level's demand on this device under its current settings. </summary>
        public ScoreResult Score(LevelDemand demand, UserSettings settings)
            => PerformanceScore.Evaluate(demand, Active, ScoreSettingsOf(settings));

        /// <summary> The band a level's stored demand reads in on this device. </summary>
        public PerformanceBand BandOf(LevelMeta meta, UserSettings settings)
            => meta == null ? PerformanceBand.Unknown : Score(meta.LevelDemand, settings).Band;

        /// <summary> Scores a level's demand on a reference device under the current settings. </summary>
        public static ScoreResult ScoreOn(ReferenceDevice device, LevelDemand demand, UserSettings settings)
            => PerformanceScore.Evaluate(demand, ReferenceDeviceProfiles.For(device), ScoreSettingsOf(settings));

        /// <summary> The measured profile when it was taken on this very device and is usable, the reference
        /// otherwise. </summary>
        public static DeviceProfile Choose(DeviceProfile measured, string deviceModel, string gpuName,
            DeviceProfile reference)
        {
            if (!DeviceProfile.IsUsable(measured)) return reference;
            if (!string.Equals(measured.DeviceModel, deviceModel, StringComparison.Ordinal)) return reference;
            if (!string.Equals(measured.GpuName, gpuName, StringComparison.Ordinal)) return reference;
            return measured;
        }

        /// <summary> The reference a platform reads until it measures itself. </summary>
        public static ReferenceDevice DefaultReference(bool mobile) => mobile ? ReferenceDevice.MidAndroid : ReferenceDevice.Pc;

        /// <summary> The graphics settings, resolved to the numbers the score multiplies by. </summary>
        public static ScoreSettings ScoreSettingsOf(UserSettings settings)
        {
            var graphics = settings?.Graphics;
            if (graphics == null) return ScoreSettings.Default;

            var target = Math.Max(1, graphics.GetFramerate());
            return new ScoreSettings
            {
                TargetFps = target,
                RenderScale = graphics.Display?.RenderScale ?? 1f,
                AntiAliasing = graphics.AntiAliasing?.Type ?? ScoreSettings.Default.AntiAliasing,
                Msaa = graphics.AntiAliasing?.MSAA ?? ScoreSettings.Default.Msaa,
                Effects = graphics.Effects?.Render ?? true,
                EffectsFps = graphics.Effects == null ? 0 : graphics.Effects.GetFramerate(graphics),
                PostProcessing = graphics.PostProcessing?.Render ?? true,
            };
        }

        public void Dispose() => _changed.Dispose();

        private void Use(DeviceProfile profile)
        {
            _measured = profile;
            var chosen = Choose(profile, SystemInfo.deviceModel, SystemInfo.graphicsDeviceName,
                ReferenceDeviceProfiles.For(Reference));
            if (ReferenceEquals(chosen, Active)) return;

            Active = chosen;
            _changed.OnNext(Active);
        }
    }
}
