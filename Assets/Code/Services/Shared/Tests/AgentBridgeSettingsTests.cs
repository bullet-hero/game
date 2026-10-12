using System.IO;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Audio;
using BH.Services.Shared.Storage;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> AgentBridgeService: the stored settings are known before Start, which runs after the
    /// settings view first reads them. </summary>
    public class AgentBridgeSettingsTests
    {
        private string _folder;
        private string _file;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "bh-agent-bridge-tests", Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
            _file = Path.Combine(_folder, LocalSettingsService.FileName);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Settings_BeforeStart_AreTheStoredOnes()
        {
            new LocalSettingsService(_file).Set(AgentLocalSettings.Section,
                new AgentLocalSettings { Enabled = true, Port = 4321 });

            var bridge = new AgentBridgeService(new LocalSettingsService(_file), new AgentHandlerRegistry(),
                new UiSoundSilence());

            try
            {
                Assert.IsTrue(bridge.Settings.Enabled);
                Assert.AreEqual(4321, bridge.Settings.Port);
                Assert.AreEqual(AgentBridgeState.Off, bridge.State);
            }
            finally
            {
                bridge.Dispose();
            }
        }
    }
}
