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
    // Who is driving. Every active driver is sampled every frame - that is what makes
    // "switch on the first press" possible without a menu - but exactly ONE of them steers the avatar
    // at a time, because two devices in two different modes would be two cursors fighting over one
    // avatar, and because Absolute and Direction are not values that can be meaningfully summed.
    //
    // Priority and recency answer two different questions, and keeping them apart is what stops the
    // priority list from being decorative: PRIORITY decides the first frame and every tie (nothing has
    // been used yet, or two devices were used equally recently), RECENCY decides every hot switch after
    // that. A switch takes effect on the very frame a device reports real input - recency is measured on
    // ControlSample.HasInput, so an untouched pad reporting zeroes never counts as used and there is
    // nothing left for a debounce to protect against.
    //
    // Three conditions gate a candidate, and all three are needed: Active (the player's own checkbox),
    // Permitted (this platform) and Present (the hardware, right now). A device failing any of them is not
    // a candidate - and if
    // NOTHING is a candidate, the resolver deliberately falls back to the first permitted and present
    // device rather than reporting "no control at all", since a player who cannot move also cannot open
    // the menu that would fix it.

    /// <summary>
    /// Picks the leading <see cref="ControlDevice"/> for a scene: manual pin, then most recently used
    /// among the eligible, with the platform priority order breaking ties and deciding startup.
    /// </summary>
    public class ControlDeviceResolver : IDisposable
    {
        private readonly Dictionary<ControlDevice, float> _lastUsedTime = new();

        private ControlDevice? _leading;

        private readonly Subject<ControlFallbackReport> _fallbacks = new();
        private readonly Subject<ControlLeadChange> _leadChanged = new();

        private PlatformKind _platform;

        /// <summary> Raised when the resolver could not honour the settings as written - a manual device
        /// that cannot drive this scene, or no eligible device at all. Reported once per change, not per
        /// frame; a consumer surfaces it to the player. </summary>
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
            if (settings.Common.Selection == DeviceSelection.Manual)
            {
                var manual = settings.Common.ManualDevice;
                if (IsEligible(settings, manual, isPresent)) return manual;

                Report(ControlFallbackReason.ManualDeviceUnavailable, manual);
                // Falls through to Auto rather than leaving the player with nothing: a pinned pad that
                // was unplugged should hand control back, not take it away.
            }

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
            var priority = ResolvePriority(settings);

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

        private ControlDevice[] ResolvePriority(ControlsSettings settings)
        {
            var priority = settings.Priority;
            if (priority == null || priority.Length == 0) return InputPlatformRules.GetDefaultPriority(_platform);
            return priority;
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
        /// <summary>The manually pinned device cannot drive the avatar right now.</summary>
        ManualDeviceUnavailable = 0,

        /// <summary>No device passed all four gates; the game fell back to a permitted, present
        /// one.</summary>
        NoEligibleDevice = 1,

        /// <summary>Not even the fallback found anything - there is no usable input at all.</summary>
        NoUsableDevice = 2,
    }

    public readonly struct ControlFallbackReport
    {
        public readonly ControlFallbackReason Reason;

        /// <summary>The device involved: the unavailable manual one, or the one fallen back to.</summary>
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
