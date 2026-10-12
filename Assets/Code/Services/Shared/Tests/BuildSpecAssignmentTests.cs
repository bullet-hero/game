using System.Collections.Generic;
using System.IO;
using BH.Services.Editor.Build;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace BH.Services.Shared.Tests
{
    // The scene's spec field is EMPTY on purpose (BuildSpecSceneProcessor fills it); read as text, not
    // opened.

    /// <summary> The build's only route to a <see cref="BH.Services.Shared.Build.BuildSpec"/> still exists. </summary>
    public class BuildSpecAssignmentTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ScenesInBuild_CarryTheSpecField()
        {
            var carriers = FindScenesCarryingTheField();

            Assert.That(carriers, Is.Not.Empty,
                $"No scene in the build settings contains a '{BuildSpecSceneProcessor.SpecFieldName}' field, " +
                "so a build would assign no BuildSpec and ship with no community links, store texts or build assets.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ScenesInBuild_LeaveTheSpecFieldEmpty()
        {
            foreach (var path in FindScenesCarryingTheField())
            {
                var text = File.ReadAllText(path);
                Assert.That(text, Does.Contain(BuildSpecSceneProcessor.SpecFieldName + ": {fileID: 0}"),
                    $"'{path}' has a BuildSpec assigned. The build writes that field itself and the Editor " +
                    "resolves its own answer, so a value saved here only travels through git as another " +
                    "channel's content - clear it in the scene.");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldReportMissingAssignment_OnlyForAnOtherwiseSuccessfulBuild()
        {
            Assert.IsTrue(BuildSpecSceneProcessor.ShouldReportMissingAssignment(BuildResult.Succeeded, false));
            Assert.IsTrue(BuildSpecSceneProcessor.ShouldReportMissingAssignment(BuildResult.Unknown, false));

            Assert.IsFalse(BuildSpecSceneProcessor.ShouldReportMissingAssignment(BuildResult.Succeeded, true));
            Assert.IsFalse(BuildSpecSceneProcessor.ShouldReportMissingAssignment(BuildResult.Failed, false),
                "A build that already failed reports its own error - this one would only bury it.");
            Assert.IsFalse(BuildSpecSceneProcessor.ShouldReportMissingAssignment(BuildResult.Cancelled, false));
            Assert.IsFalse(BuildSpecSceneProcessor.ShouldReportMissingAssignment(BuildResult.Succeeded, false, true),
                "A scene the build cache reused already carries the spec its last processing wrote.");
        }

        private static List<string> FindScenesCarryingTheField()
        {
            var carriers = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled || string.IsNullOrEmpty(scene.path)) continue;
                if (!File.Exists(scene.path)) continue;

                if (File.ReadAllText(scene.path).Contains(BuildSpecSceneProcessor.SpecFieldName + ":"))
                    carriers.Add(scene.path);
            }

            return carriers;
        }
    }
}
