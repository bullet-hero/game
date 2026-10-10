using System;
using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.SettingGroups.Controls;
using BH.SDK.Services.Controls;
using UniRx;

namespace BH.Services.Shared.Controls
{
    // Every active driver is sampled, exactly ONE steers (Absolute and Direction cannot be summed). Recency
    // decides (ControlSample.HasInput); the platform order only the first frame and a tie. A candidate is
    // Active, Permitted and Present; with none, fall back to the first permitted and present device.

    /// <summary>
    /// Picks the leading <see cref="ControlDevice"/> for a scene: the most recently used among the
    /// eligible, with the platform's own order breaking ties and deciding startup.
    /// </summary>
    public class ControlDeviceResolver : IDisposable
    {
        private readonly Dictionary<ControlDevice, float> _lastUsedTime = new();

        private ControlDevice? _leading;

        private readonly Subject<ControlFallbackReport> _fallbacks = new();
        private readonly Subject<ControlLeadChange> _leadChanged = new();

        private PlatformKind _platform;

        /// <summary> Raised when the resolver could not honour the settings as written - no eligible
        /// device at all. Reported once per change, not per frame; a consumer surfaces it to the
        /// player. </summary>
        public IObservable<ControlFallbackReport> Fallbacks => _fallbacks;

        /// <summary> Raised when the leading device changes. </summary>
        public IObservable<ControlLeadChange> LeadChanged => _leadChanged;

        public PlatformKind Platform => _platform;

        public ControlDeviceResolver(PlatformKind platform)
        {
            _platform = platform;
        }
        public void Dispose()
        {
            _fallbacks.Dispose();
            _leadChanged.Dispose();
        }

        /// <summary> Overrides the platform. Only tests and the device simulator do this; the running
        /// game resolves it once at construction. </summary>
        public void SetPlatform(PlatformKind platform) => _platform = platform;

        /// <summary> Records that a device produced real player input. Time is the caller's clock, so a
        /// test can drive the cooldown without waiting. </summary>
        public void ReportUsed(ControlDevice device, float time) => _lastUsedTime[device] = time;

        /// <summary> Forgets recency and every scene's current lead - level start, or a settings
        /// change that could invalidate the current answer. </summary>
        public void Reset()
        {
            _lastUsedTime.Clear();
            _leading = null;
        }

        /// <summary> Whether a device may be sampled at all: what the player asked for, intersected with
        /// what the platform allows and what the hardware can do right now. </summary>
        public bool IsEligible(ControlsSettings settings, ControlDevice device,
            Func<ControlDevice, bool> isPresent)
        {
            if (settings == null) return false;
            if (!InputPlatformRules.IsPermitted(_platform, device)) return false;
            if (!settings.GetDevice(device).Active) return false;

            return isPresent == null || isPresent(device);
        }

        /// <summary>
        /// The leading device this frame, or null when nothing at all can drive the avatar.
        /// </summary>
        public ControlDevice? Resolve(ControlsSettings settings, Func<ControlDevice, bool> isPresent)
        {
            if (settings == null) return null;

            var resolved = ResolveImpl(settings, isPresent);
            ApplyLead(resolved);
            return resolved;
        }

        private ControlDevice? ResolveImpl(ControlsSettings settings, Func<ControlDevice, bool> isPresent)
        {
            var candidate = ResolveAuto(settings, isPresent);
            if (candidate.HasValue) return candidate;

            var fallback = ResolveEmergency(isPresent);
            Report(fallback.HasValue
                ? ControlFallbackReason.NoEligibleDevice
                : ControlFallbackReason.NoUsableDevice, fallback);

            return fallback;
        }

        private ControlDevice? ResolveAuto(ControlsSettings settings, Func<ControlDevice, bool> isPresent)
        {
            var priority = InputPlatformRules.GetDefaultPriority(_platform);

            ControlDevice? byPriority = null;
            ControlDevice? byRecency = null;
            var bestRecency = float.NegativeInfinity;

            foreach (var device in priority)
            {
                if (!IsEligible(settings, device, isPresent)) continue;

                byPriority ??= device;

                if (!_lastUsedTime.TryGetValue(device, out var used)) continue;
                if (used <= bestRecency) continue;

                bestRecency = used;
                byRecency = device;
            }

            if (byPriority == null) return null;
            return byRecency ?? byPriority;
        }

        // Deliberately ignores Active: this runs only when nothing is eligible, which is exactly the case
        // where the player's own settings are what made the game uncontrollable.
        private ControlDevice? ResolveEmergency(Func<ControlDevice, bool> isPresent)
        {
            foreach (var device in InputPlatformRules.GetDefaultPriority(_platform))
            {
                if (!InputPlatformRules.IsPermitted(_platform, device)) continue;
                if (isPresent != null && !isPresent(device)) continue;

                return device;
            }
            return null;
        }

        private void ApplyLead(ControlDevice? resolved)
        {
            if (_leading == resolved) return;

            var previous = _leading;
            _leading = resolved;

            _leadChanged.OnNext(new ControlLeadChange(previous, resolved));
        }

        // One report per (reason, device) change, not per frame: this runs inside the per-frame resolve,
        // and an unplugged pad would otherwise write a line to the player's log at frame rate.
        private (ControlFallbackReason reason, ControlDevice? device) _lastReport;

        private void Report(ControlFallbackReason reason, ControlDevice? device)
        {
            if (_lastReport.reason == reason && _lastReport.device == device) return;

            _lastReport = (reason, device);
            _fallbacks.OnNext(new ControlFallbackReport(reason, device));
        }
    }

    public enum ControlFallbackReason : byte
    {
        /// <summary>No device passed all three gates; the game fell back to a permitted, present
        /// one.</summary>
        NoEligibleDevice = 1,

        /// <summary>Not even the fallback found anything - there is no usable input at all.</summary>
        NoUsableDevice = 2,
    }

    public readonly struct ControlFallbackReport
    {
        public readonly ControlFallbackReason Reason;

        /// <summary>The device fallen back to, if any.</summary>
        public readonly ControlDevice? Device;

        public ControlFallbackReport(ControlFallbackReason reason, ControlDevice? device)
        {
            Reason = reason;
            Device = device;
        }
    }

    public readonly struct ControlLeadChange
    {
        public readonly ControlDevice? Previous;
        public readonly ControlDevice? Current;

        public ControlLeadChange(ControlDevice? previous, ControlDevice? current)
        {
            Previous = previous;
            Current = current;
        }
    }
}
