using BH.Core.Models.States;

namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface IShadowsMidtonesHighlightsState
    {
        bool GetShadows();
        Color3State GetShadowsColor();
        bool GetMidtones();
        Color3State GetMidtonesColor();
        bool GetHighlights();
        Color3State GetHighlightsColor();
        Vector2State GetShadowLimits();
        Vector2State GetHighlightLimits();
    }
}
