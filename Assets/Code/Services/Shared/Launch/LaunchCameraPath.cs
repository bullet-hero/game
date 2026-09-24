namespace BH.Services.Shared.Launch
{
    // A MEASURING SWITCH, NOT A PLAYER OPTION. The level camera's shipping path renders offscreen and
    // presents through a second camera (`Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`); the other values
    // exist so one build on one device can be compared against itself, which is the only comparison
    // that record trusts - two builds of "the same level" are two different measurements.

    /// <summary> How `Services.Game`'s `GameCameraService` puts the level on the screen, as
    /// `--camera-path` asked for it. </summary>
    public enum LaunchCameraPath : byte
    {
        /// <summary> The shipping path: a screen-sized target with the MSAA setting's sample count and
        /// a 24-bit depth buffer, presented and letterboxed by a second camera. </summary>
        Offscreen = 0,

        /// <summary> The path before the letterbox fix: no target texture, no presenting camera, the
        /// letterbox written into <c>camera.rect</c>. Reintroduces the aspect-animation stall on
        /// purpose. </summary>
        Direct = 1,

        /// <summary> Offscreen, with a 1-sample target. URP takes the camera's MSAA from the target
        /// texture, so this is the offscreen path WITHOUT MSAA; FXAA still applies. </summary>
        Lean = 2,

        /// <summary> Offscreen, with the target's depth and MSAA surfaces declared memoryless, so a
        /// tile-based GPU never writes them to memory. </summary>
        Memoryless = 3,
    }
}
