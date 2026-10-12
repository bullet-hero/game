using System;
using System.IO;
using System.Linq;
using BH.Services.Editor.Build;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    /// <summary> The environment a build step hands the tools it runs. </summary>
    public class BuildToolRunTests
    {
        // vcvarsall finds the linker with `where`, from System32: a prefix that replaced PATH broke it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void APathPrefix_KeepsTheWholePathBehindIt()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) Assert.Pass("cmd.exe is Windows only");

            var prefix = Path.Combine(Path.GetTempPath(), "BuildToolRunTests_" + Guid.NewGuid().ToString("N"));
            var run = AgentServerBuildStep.Run(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                "/c where where & echo %PATH%", Path.GetTempPath(), prefix);

            var output = string.Join("\n", run.Output);
            Assert.AreEqual(0, run.ExitCode, output);
            Assert.IsTrue(run.Output.Any(line => line.EndsWith("where.exe", StringComparison.OrdinalIgnoreCase)),
                output);
            Assert.IsTrue(run.Output.Any(line => line.StartsWith(prefix + Path.PathSeparator)), output);
        }
    }
}
