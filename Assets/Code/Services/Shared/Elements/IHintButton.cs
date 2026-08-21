namespace BH.Services.Shared.Elements
{
    /// <summary> What the router reads off a hint button, whichever of the two types it is. </summary>
    public interface IHintButton
    {
        /// <summary> The FULL localization key, authored in UXML. Never a tail the service prefixes. </summary>
        string HintKey { get; }

        HintKind Kind { get; }
    }
}
