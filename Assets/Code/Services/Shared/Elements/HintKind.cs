namespace BH.Services.Shared.Elements
{
    /// <summary> Which surface a hint opens in. Carried by the button, never decided by the service. </summary>
    public enum HintKind
    {
        /// <summary> Small floating panel next to the button. Text only, one localization entry. </summary>
        Tooltip = 0,

        /// <summary> Full-screen modal. Header plus scrolling body, two localization entries. </summary>
        Window = 1,
    }
}
