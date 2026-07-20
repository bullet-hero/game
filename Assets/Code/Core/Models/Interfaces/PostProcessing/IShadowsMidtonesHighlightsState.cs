using BH.Core.Models.States;

namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface IShadowsMidtonesHighlightsState
    {
        bool GetShadows();
        Color4State GetShadowsColor();
        bool GetMidtones();
        Color4State GetMidtonesColor();
        bool GetHighlights();
        Color4State GetHighlightsColor();
        Vector2State GetShadowLimits();
        Vector2State GetHighlightLimits();
    }
}
