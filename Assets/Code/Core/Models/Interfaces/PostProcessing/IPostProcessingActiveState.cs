namespace BH.Core.Models.Interfaces.PostProcessing
{
    /// <summary> Shared across every PostProcessing *KeyState - whether this keyframe's effect is
    /// toggled on starting at this frame (mirrors SDK's PostProcessingKeyframe.Active). Never blended
    /// between two keyframes (same "Floor" rule as FrameMath.GetBool) - the earlier keyframe's Active
    /// wins for the whole segment until the next keyframe is reached. </summary>
    public interface IPostProcessingActiveState
    {
        bool GetActive();
    }
}
