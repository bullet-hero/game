namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface IAnalogGlitchState
    {
        float GetScanLineJitter();
        float GetVerticalJump();
        float GetHorizontalShake();
        float GetColorDrift();
    }
}
