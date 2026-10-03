using System.Collections.Generic;
using System.IO;
using BH.Services.Editor.Build;
using BH.Services.Shared.Build;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The Steam plugin gate has one property no test can observe: whether Unity's build pipeline
    // actually honours `SetIncludeInBuildDelegate` for a native plugin. That answer lives in native
    // code and only a real build produces it, which is precisely why `SteamPluginBuildVerifier`
    // exists. What IS testable is everything the gate would silently get wrong on the way there, and
    // every case here is one of those.
    //
    // THE PROJECT-STATE CASES ARE THE POINT. Both halves of the gate address the SDK through one
    // folder constant, so a folder renamed or an SDK moved turns the whole thing into a no-op with no
    // error - the failure mode this design already accepts for the sake of not keeping a hand-written
    // list of ten binaries. Naming the constant in a test is what makes that rename loud.

    /// <summary> The Steam plugin gate still points at the SDK and still answers per channel. </summary>
    public class SteamPluginPolicyTests
    {
        private string _temp;

        [SetUp]
        public void SetUp() => _temp = null;

        [TearDown]
        public void TearDown()
        {
            if (_temp != null && Directory.Exists(_temp)) Directory.Delete(_temp, true);
        }

        [TestCase(GameDistributionChannel.Steam, ExpectedResult = true)]
        [TestCase(GameDistributionChannel.Independent, ExpectedResult = false)]
        [TestCase(GameDistributionChannel.GooglePlay, ExpectedResult = false)]
        [TestCase(GameDistributionChannel.AppStore, ExpectedResult = false)]
        [TestCase(GameDistributionChannel.RuStore, ExpectedResult = false)]
        [TestCase(GameDistributionChannel.VkPlay, ExpectedResult = false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public bool IncludeInBuild_OnlyTheSteamChannel(GameDistributionChannel channel)
            => SteamPluginPolicy.IncludeInBuild(channel);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsGated_MatchesOnAFolderBoundary()
        {
            foreach (var root in SteamPluginPolicy.PluginRoots)
            {
                Assert.That(SteamPluginPolicy.IsGated(root + "/x.dll"), Is.True, root);
                Assert.That(SteamPluginPolicy.IsGated(root + "\\a\\x.dll"), Is.True,
                    $"A Windows separator must resolve to the same asset path ({root}).");

                Assert.That(SteamPluginPolicy.IsGated(root + ".Extra/x.dll"), Is.False,
                    $"A sibling folder whose name merely starts with the root must not be stripped ({root}).");
            }

            Assert.That(SteamPluginPolicy.IsGated("Assets/Plugins/SimpleUITK/x.dll"), Is.False);
            Assert.That(SteamPluginPolicy.IsGated(null), Is.False);
        }

        // Discord ships in the Steam builds alone. Its importers also carry `BH_BUILD_STEAM` Define
        // Constraints, which `SteamPluginGate` does not trust on a native plugin - so dropping the
        // root from this list would put a Discord binary back into every other desktop build.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PluginRoots_CoverSteamworksAndDiscord()
        {
            Assert.That(SteamPluginPolicy.PluginRoots, Does.Contain(SteamPluginPolicy.SteamworksRoot));
            Assert.That(SteamPluginPolicy.PluginRoots, Does.Contain(SteamPluginPolicy.DiscordRoot));
        }

        // Not a tautology over the constant: it asserts the constant still names a folder that holds
        // plugins. Renaming the SDK folder, or dropping it in beside rather than under the root, is
        // otherwise indistinguishable from a project that never installed it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Catalog_FindsTheInstalledSdk()
        {
            foreach (var root in SteamPluginPolicy.PluginRoots)
            {
                Assert.That(SteamPluginCatalog.FindAll(root), Is.Not.Empty,
                    $"No plugin is imported under '{root}' - the gate covers nothing there. " +
                    "Either the SDK moved, or the constant is stale.");

                Assert.That(SteamPluginCatalog.NativeFileNames(root), Is.Not.Empty,
                    $"'{root}' is present but Unity treats none of it as a native plugin, so the build " +
                    "verifier has no file name to look for and will pass on any output.");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ContentRoot_PrefersTheDataFolderBesideTheExecutable()
        {
            _temp = NewTempDirectory();
            var executable = Path.Combine(_temp, "BulletHero.exe");
            File.WriteAllText(executable, string.Empty);

            Assert.That(SteamPluginPolicy.ResolveContentRoot(executable), Is.EqualTo(_temp),
                "With no data folder the executable's own directory is the widest safe root.");

            var data = Path.Combine(_temp, "BulletHero_Data");
            Directory.CreateDirectory(data);

            Assert.That(SteamPluginPolicy.ResolveContentRoot(executable), Is.EqualTo(data));
            Assert.That(SteamPluginPolicy.ResolveContentRoot(data), Is.EqualTo(data),
                "A macOS .app and an Android project are already directories.");
            Assert.That(SteamPluginPolicy.ResolveContentRoot(null), Is.Null);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Sweep_FindsAndRemovesNestedPluginsByName()
        {
            _temp = NewTempDirectory();
            var nested = Path.Combine(_temp, "Plugins", "x86_64");
            Directory.CreateDirectory(nested);

            var target = Path.Combine(nested, "steam_api64.dll");
            var bystander = Path.Combine(nested, "UnityPlayer.dll");
            File.WriteAllText(target, string.Empty);
            File.WriteAllText(bystander, string.Empty);

            var bundle = Path.Combine(nested, "steam.bundle");
            Directory.CreateDirectory(bundle);
            File.WriteAllText(Path.Combine(bundle, "inner"), string.Empty);

            var names = new HashSet<string> { "steam_api64.dll", "steam.bundle" };
            var found = SteamPluginBuildVerifier.Find(_temp, names);
            Assert.That(found, Is.EquivalentTo(new[] { target, bundle }));

            foreach (var path in found) SteamPluginBuildVerifier.Remove(path);

            Assert.That(SteamPluginBuildVerifier.Find(_temp, names), Is.Empty);
            Assert.That(File.Exists(bystander), Is.True, "Only exact plugin file names may be removed.");
        }

        private static string NewTempDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), "bh_steam_gate_" + Path.GetRandomFileName());
            Directory.CreateDirectory(path);
            return path;
        }
    }
}