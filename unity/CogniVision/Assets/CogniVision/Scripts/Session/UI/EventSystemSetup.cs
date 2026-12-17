using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace CogniVision.Session.UI
{
    /// <summary>Real bug found 2026-12-17 via HUMAN_CHECKS Part A step 1 on the real built
    /// app: no scene in this project ever contained an EventSystem, so every uGUI
    /// interaction that depends on one -- CogniButton's IPointerClickHandler.OnPointerClick,
    /// TMP_InputField's keyboard focus/typing, Toggle clicks -- was silently never dispatched
    /// at all. A GraphicRaycaster alone (every Canvas already has one) only finds *what* was
    /// clicked; routing an actual click or keypress to it needs an EventSystem plus an input
    /// module, and the project's Input System package (SPEC 2.2: "Active Input Handling =
    /// Input System Package") needs InputSystemUIInputModule specifically -- the legacy
    /// StandaloneInputModule does not read from the new Input System at all. This went
    /// uncaught through every prior step because every existing PlayMode test exercises
    /// button/field behavior by calling C# methods or firing low-level InputSystem.onEvent
    /// keyboard events directly (e.g. KeyboardResponseInput, KeyEventFilter), never through a
    /// real EventSystem-routed click or TMP_InputField keystroke -- see
    /// ClinicianShellRealInteractionTests.cs, the first test that actually proves this path.</summary>
    public static class EventSystemSetup
    {
        public static void EnsureExists()
        {
            if (EventSystem.current != null) return;

            // Deliberately NOT DontDestroyOnLoad: the real app lives in one scene for its
            // whole lifetime (no additive/replace scene loads), and a cross-scene-persistent
            // object here would leak across PlayMode tests the same way unparented screen
            // GameObjects once did (DECISIONS.md 2026-12-09 "Step 12 screenshots caught two
            // real bugs") -- ordinary scene-scoped cleanup is enough and safer for tests.
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
