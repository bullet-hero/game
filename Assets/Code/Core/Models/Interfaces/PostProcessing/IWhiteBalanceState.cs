namespace BH.Core.Models.Interfaces.PostProcessing
{
    public interface IWhiteBalanceState
    {
        float GetTemperature();
        float GetTint();
    }
}
