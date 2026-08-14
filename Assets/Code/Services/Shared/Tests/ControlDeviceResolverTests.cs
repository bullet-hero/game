using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.SettingGroups.Controls;
using BH.SDK.Services.Controls;
using BH.Services.Shared.Controls;
using NUnit.Framework;
using UniRx;

namespace BH.Services.Shared.Tests
{
    // The resolver is the one piece of the control core that decides something a player will argue with
    // ("why did it switch to the pad", "why is my gyro not working here"), and it is pure C# with the
    // clock and the presence check passed in - so every one of those questions is a test rather than a
    // device plugged in by hand.

    /// <summary>
    /// ControlDeviceResolver: manual pin, auto by recency, priority tie-breaks, the switch cooldown, and
    /// the fallback that keeps a badly configured file playable.
    /// </summary>
    public class ControlDeviceResolverTests
    {
        private static ControlsSettings Desktop()
            => InputPlatformRules.BuildDefaultControls(PlatformKind.Desktop);

        private static ControlDeviceResolver Resolver(PlatformKind kind = PlatformKind.Desktop)
            => new(kind);

        private static System.Func<ControlDevice, bool> Present(params ControlDevice[] devices)
        {
            var set = new HashSet<ControlDevice>(devices);
            return device => set.Contains(device);
        }

        private static readonly System.Func<ControlDevice, bool> AllPresent = _ => true;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Auto_StartsWithTheFirstPriorityCandidate()
        {
            var settings = Desktop();
            var resolver = Resolver();

            var device = resolver.Resolve(settings, AllPresent);

            Assert.AreEqual(ControlDevice.KeyboardMouse, device);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Auto_SwitchesToTheMostRecentlyUsed()
        {
            var settings = Desktop();
            var resolver = Resolver();

            resolver.Resolve(settings, AllPresent);

            resolver.ReportUsed(ControlDevice.Gamepad, 1f);
            var device = resolver.Resolve(settings, AllPresent);

            Assert.AreEqual(ControlDevice.Gamepad, device);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Auto_IgnoresAnInactiveDevice()
        {
            var settings = Desktop();
            settings.Gamepad.Active = false;

            var resolver = Resolver();
            resolver.ReportUsed(ControlDevice.Gamepad, 1f);

            Assert.AreEqual(ControlDevice.KeyboardMouse,
                resolver.Resolve(settings, AllPresent));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Auto_IgnoresAnAbsentDevice()
        {
            var settings = Desktop();
            var resolver = Resolver();

            resolver.ReportUsed(ControlDevice.Gamepad, 1f);

            var device = resolver.Resolve(settings, Present(ControlDevice.KeyboardMouse));

            Assert.AreEqual(ControlDevice.KeyboardMouse, device);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Manual_PinsTheChosenDevice()
        {
            var settings = Desktop();
            settings.Common.Selection = DeviceSelection.Manual;
            settings.Common.ManualDevice = ControlDevice.Gamepad;

            var resolver = Resolver();
            resolver.ReportUsed(ControlDevice.KeyboardMouse, 1f);

            Assert.AreEqual(ControlDevice.Gamepad,
                resolver.Resolve(settings, AllPresent));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Manual_FallsBackWhenThePinnedDeviceIsGone()
        {
            var settings = Desktop();
            settings.Common.Selection = DeviceSelection.Manual;
            settings.Common.ManualDevice = ControlDevice.Gamepad;

            var resolver = Resolver();

            var device = resolver.Resolve(settings, Present(ControlDevice.KeyboardMouse));

            Assert.AreEqual(ControlDevice.KeyboardMouse, device);
        }

        // The invariant's last line of defence: every device inactive is a file a player can produce by
        // hand, and it must not leave the game uncontrollable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void NoActiveDevice_FallsBackToPlatformPriority()
        {
            var settings = Desktop();
            foreach (var device in ControlDeviceCatalog.Devices)
                settings.GetDevice(device).Active = false;

            var resolver = Resolver();
            var resolved = resolver.Resolve(settings, AllPresent);

            Assert.AreEqual(ControlDevice.KeyboardMouse, resolved);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void NothingPresent_ResolvesToNothing()
        {
            var settings = Desktop();
            var resolver = Resolver();

            Assert.IsNull(resolver.Resolve(settings, _ => false));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Fallback_IsReportedOnce()
        {
            var settings = Desktop();
            settings.Common.Selection = DeviceSelection.Manual;
            settings.Common.ManualDevice = ControlDevice.Gamepad;

            var resolver = Resolver();
            var reports = 0;
            using var subscription = resolver.Fallbacks.Subscribe(_ => reports++);

            for (var i = 0; i < 5; i++)
                resolver.Resolve(settings, Present(ControlDevice.KeyboardMouse));

            Assert.AreEqual(1, reports, "a per-frame resolve must not log a line per frame");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LeadChanged_FiresOncePerSwitch()
        {
            var settings = Desktop();
            var resolver = Resolver();

            var changes = new List<ControlLeadChange>();
            using var subscription = resolver.LeadChanged.Subscribe(changes.Add);

            resolver.Resolve(settings, AllPresent);
            resolver.Resolve(settings, AllPresent);

            resolver.ReportUsed(ControlDevice.Gamepad, 1f);
            resolver.Resolve(settings, AllPresent);

            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual(ControlDevice.KeyboardMouse, changes[0].Current);
            Assert.AreEqual(ControlDevice.Gamepad, changes[1].Current);
            Assert.AreEqual(ControlDevice.KeyboardMouse, changes[1].Previous);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Reset_ForgetsRecencyAndLead()
        {
            var settings = Desktop();
            var resolver = Resolver();

            resolver.ReportUsed(ControlDevice.Gamepad, 1f);
            Assert.AreEqual(ControlDevice.Gamepad,
                resolver.Resolve(settings, AllPresent));

            resolver.Reset();

            Assert.AreEqual(ControlDevice.KeyboardMouse,
                resolver.Resolve(settings, AllPresent));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Eligibility_MatchesAllFourGates()
        {
            var settings = Desktop();
            var resolver = Resolver();

            Assert.IsTrue(resolver.IsEligible(settings, ControlDevice.KeyboardMouse, AllPresent));

            // Permitted: a desktop does not offer the phone's own gyro at all.
            Assert.IsFalse(resolver.IsEligible(settings, ControlDevice.DeviceGyro, AllPresent));

            // Present.
            Assert.IsFalse(resolver.IsEligible(settings, ControlDevice.KeyboardMouse, _ => false));

            // Active.
            settings.KeyboardMouse.Active = false;
            Assert.IsFalse(resolver.IsEligible(settings, ControlDevice.KeyboardMouse, AllPresent));
        }
    }
}