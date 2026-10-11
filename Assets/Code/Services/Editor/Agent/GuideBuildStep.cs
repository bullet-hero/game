using System;
using System.IO;
using BH.SDK.Agent;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BH.Services.Editor.Agent
{
    // Preprocess, because only preprocess can stop the player being written: a build whose guide failed to
    // render would answer every guide call with "not rendered". The folder is gitignored.

    /// <summary> Renders the MCP guide into StreamingAssets before every player build. </summary>
    public sealed class GuideBuildStep : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var output = Path.Combine(Application.streamingAssetsPath, AgentGuideManifest.Folder);
            try
            {
                var warnings = GuideRenderer.RenderAll(GuideRenderer.ProjectRoot(), output);
                foreach (var warning in warnings) Debug.LogWarning("[Build] MCP guide: " + warning);
                Debug.Log($"[Build] MCP guide rendered into {output}.");
            }
            catch (Exception exception)
            {
                throw new BuildFailedException(exception.Message + "\nFix the page, or run Tools/MCP/Render Guide " +
                                               "to see the same report without building.");
            }
        }
    }
}
