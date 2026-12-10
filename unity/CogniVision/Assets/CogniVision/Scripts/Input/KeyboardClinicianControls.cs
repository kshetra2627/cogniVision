using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace CogniVision.Input
{
    /// <summary>SPEC.md section 7.5: real implementation of IClinicianControls, listening
    /// to config.input.clinician_pause_key (Esc by default, never hardcoded).
    ///
    /// Uses the low-level InputSystem.onEvent API (edge-detecting the key's own value),
    /// not InputAction.performed -- same fix, same reason, as KeyboardResponseInput
    /// (DECISIONS.md, Step 1/8): InputAction callbacks do not reliably fire from events
    /// injected via InputSystem.QueueStateEvent + Update() in this environment. This class
    /// originally used InputAction and went untested by any live PlayMode test until Step
    /// 13b wired a real Esc press into a live session test -- the simulated key event was
    /// silently dropped every time (zero PauseRequested calls), the exact same failure mode
    /// already documented for the response key, just not yet found here because nothing had
    /// exercised this class live before.</summary>
    public sealed class KeyboardClinicianControls : IClinicianControls, IDisposable
    {
        private readonly string _controlName;
        private bool _wasDown;

        public event Action<double> PauseRequested;

        public KeyboardClinicianControls(string pauseKeyBindingPath)
        {
            int slash = pauseKeyBindingPath.LastIndexOf('/');
            _controlName = slash >= 0 ? pauseKeyBindingPath.Substring(slash + 1) : pauseKeyBindingPath;
            InputSystem.onEvent += OnInputEvent;
        }

        private void OnInputEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (!(device is Keyboard keyboard)) return;
            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>()) return;

            if (!(keyboard.TryGetChildControl(_controlName) is ButtonControl control)) return;

            bool isDownInEvent = control.ReadValueFromEvent(eventPtr) >= control.pressPointOrDefault;

            // Rising edge only -- holding Esc down must never repeat-fire a pause request.
            if (isDownInEvent && !_wasDown)
            {
                PauseRequested?.Invoke(eventPtr.time);
            }
            _wasDown = isDownInEvent;
        }

        public void Dispose()
        {
            InputSystem.onEvent -= OnInputEvent;
        }
    }
}
