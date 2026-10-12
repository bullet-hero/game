using UnityEditor.Build;

namespace BH.Services.Editor.Build
{
    /// <summary> Hands <see cref="BuildSpecSceneProcessor"/> the scenes a build was asked for, so a scene the
    /// build cache reused unprocessed can still be told apart from one missing from the build. </summary>
    public class BuildSpecScenesCollector : BuildPlayerProcessor
    {
        public override int callbackOrder => 0;

        public override void PrepareForBuild(BuildPlayerContext buildPlayerContext)
            => BuildSpecSceneProcessor.ScenesInBuild = buildPlayerContext.BuildPlayerOptions.scenes;
    }
}
