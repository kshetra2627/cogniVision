using UnityEngine;

namespace CogniVision.Session
{
    /// <summary>User-reported fix, 2026-12-17: targets are placed by visual angle across the
    /// whole screen (SPEC 5.1), so a small or resizable clinician-style window can cut off
    /// outer targets and lets other windows distract the patient mid-session. The live
    /// session (assessment or training, from ProductionSessionController.Build() through its
    /// Completed/Aborted event) must run full screen; clinician screens stay in the ordinary
    /// windowed mode the app otherwise launches in (WindowModeSetup.cs, same date). Abstracted
    /// behind an interface, same pattern as IClock/IResponseInput/IRandom, so
    /// ProductionSessionControllerTests can verify the real transitions happen at the right
    /// moments without depending on this test process's own real OS window state.</summary>
    public interface IWindowModeController
    {
        void SetFullScreen();
        void SetWindowed();
    }

    public sealed class RealWindowModeController : IWindowModeController
    {
        public void SetFullScreen() => Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
        public void SetWindowed() => Screen.fullScreenMode = FullScreenMode.Windowed;
    }
}
