using System;
using System.Linq;
using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Services.Controls;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The platform tables are pure data with no rule attached, and every mistake in them is invisible
    // until the game runs on that platform: a priority list missing a device makes it unreachable, a
    // default mode a device does not support is a mode nothing implements, and a platform whose every
    // permitted device defaults to inactive ships uncontrollable. All three are checked here for EVERY
    // PlatformKind, including the ones nothing ships on yet, so adding a platform means adding a table
    // rather than remembering to add a test.

    /// <summary>
    /// InputPlatformRules: permitted sets, priority permutations, default modes and default activity,
    /// per platform.
    /// </summary>
    public class InputPlatformRulesTests
    {
        private static PlatformKind[] AllPlatforms => (PlatformKind[])Enum.GetValues(typeof(PlatformKind));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FollowsTheMobileFlag()
        {
            Assert.AreEqual(PlatformKind.Mobile, InputPlatformRules.Resolve(true));
            Assert.AreEqual(PlatformKind.Desktop, InputPlatformRules.Resolve(false));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Permitted_IsNeverEmpty()
        {
            foreach (var kind in AllPlatforms)
                Assert.AreNotEqual(ControlDeviceMask.None, InputPlatformRules.GetPermitted(kind), $"{kind}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Permitted_DesktopHasNoDeviceGyro()
        {
            Assert.IsFalse(InputPlatformRules.IsPermitted(PlatformKind.Desktop, ControlDevice.DeviceGyro));
            Assert.IsTrue(InputPlatformRules.IsPermitted(PlatformKind.Desktop, ControlDevice.KeyboardMouse));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Permitted_MobileHasEveryDevice()
        {
            foreach (var device in ControlDeviceCatalog.Devices)
                Assert.IsTrue(InputPlatformRules.IsPermitted(PlatformKind.Mobile, device), $"{device}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Priority_IsAPermutationOnEveryPlatform()
        {
            foreach (var kind in AllPlatforms)
            {
                var priority = InputPlatformRules.GetDefaultPriority(kind);

                Assert.AreEqual(ControlDeviceCatalog.DeviceCount, priority.Length, $"{kind}");
                CollectionAssert.AllItemsAreUnique(priority, $"{kind}");
                CollectionAssert.AreEquivalent(ControlDeviceCatalog.Devices, priority, $"{kind}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Priority_LeadsWithAPermittedDevice()
        {
            foreach (var kind in AllPlatforms)
            {
                var first = InputPlatformRules.GetDefaultPriority(kind)[0];
                Assert.IsTrue(InputPlatformRules.IsPermitted(kind, first),
                    $"{kind} leads with {first}, which it does not permit");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DefaultMode_IsSupportedByTheDevice()
        {
            foreach (var kind in AllPlatforms)
            foreach (var device in ControlDeviceCatalog.Devices)
            {
                var mode = InputPlatformRules.GetDefaultMode(kind, device);
                Assert.IsTrue(ControlDeviceCatalog.Supports(device, mode),
                    $"{kind}/{device} defaults to {mode}, which the device does not support");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DefaultActive_NeverActivatesAnUnpermittedDevice()
        {
            foreach (var kind in AllPlatforms)
            foreach (var device in ControlDeviceCatalog.Devices)
            {
                if (InputPlatformRules.IsPermitted(kind, device)) continue;

                Assert.IsFalse(InputPlatformRules.GetDefaultActive(kind, device),
                    $"{kind} activates {device} without permitting it");
            }
        }

        // NOBODY GETS TILT STEERING THEY DID NOT ASK FOR - the same statement BotDefaultsTests makes
        // about bots, and for the same reason: a device that reports a direction every frame takes the
        // lead on recency from one a player only sometimes touches, so "permitted but inactive" is the
        // only honest default for it. See GetDefaultActive's own header for the three properties that
        // compound into it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DefaultActive_NeverActivatesTheGyro()
        {
            foreach (var kind in AllPlatforms)
                Assert.IsFalse(InputPlatformRules.GetDefaultActive(kind, ControlDevice.DeviceGyro),
                    $"{kind} steers by tilt without being asked");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DefaultActive_LeavesEveryPlatformControllable()
        {
            foreach (var kind in AllPlatforms)
            {
                var any = ControlDeviceCatalog.Devices.Any(device => InputPlatformRules.GetDefaultActive(kind, device));
                Assert.IsTrue(any, $"{kind} ships with no active device at all");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildDefaultControls_MatchesTheTables()
        {
            foreach (var kind in AllPlatforms)
            {
                var settings = InputPlatformRules.BuildDefaultControls(kind);

                CollectionAssert.AreEqual(InputPlatformRules.GetDefaultPriority(kind), settings.Priority, $"{kind}");
                Assert.IsTrue(settings.HasActiveDevice(), $"{kind}");

                foreach (var device in ControlDeviceCatalog.Devices)
                {
                    var group = settings.GetDevice(device);

                    Assert.AreEqual(InputPlatformRules.GetDefaultActive(kind, device), group.Active,
                        $"{kind}/{device} activity");
                    Assert.AreEqual(InputPlatformRules.GetDefaultMode(kind, device), group.GeneralMode,
                        $"{kind}/{device} mode");
                }
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ApplyDefaults_OverwritesOnlyPlatformFields()
        {
            var settings = InputPlatformRules.BuildDefaultControls(PlatformKind.Desktop);
            settings.KeyboardMouse.Sensitivity = 3.75f;
            settings.Common.CursorScale = 2.5f;

            InputPlatformRules.ApplyDefaults(settings, PlatformKind.Mobile);

            Assert.AreEqual(3.75f, settings.KeyboardMouse.Sensitivity, 0.0001f);
            Assert.AreEqual(2.5f, settings.Common.CursorScale, 0.0001f);
            Assert.AreEqual(ControlDevice.Touchscreen, settings.Priority[0]);
            Assert.AreEqual(ControlMode.Direction, settings.KeyboardMouse.GeneralMode);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Mask_RoundTripsEveryDevice()
        {
            foreach (var device in ControlDeviceCatalog.Devices)
            {
                Assert.IsTrue(ControlDeviceMask.All.Has(device), $"{device} missing from All");
                Assert.IsTrue(device.ToMask().Has(device), $"{device} does not contain itself");
                Assert.IsFalse(ControlDeviceMask.None.Has(device), $"{device} present in None");
            }
        }
    }
}