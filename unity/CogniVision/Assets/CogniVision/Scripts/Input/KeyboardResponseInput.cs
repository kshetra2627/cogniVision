using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace CogniVision.Input
{
    /// <summary>
    /// SPEC.md sections 2.3 and 7.4: listens only to input.response_key (Space by default,
    /// from config -- never hardcoded, SPEC 0.3). All other keys are ignored. Key-up events
    /// and OS auto-repeat key-downs never raise ResponseReceived, so holding the key down
    /// produces exactly one event. Timestamps come from the Input System event time
    /// (InputEventPtr.time), confirmed in Step 1 to share Time.realtimeSinceStartupAsDouble's
    /// base in this Unity version.
    ///
    /// Uses the low-level InputSystem.onEvent API (edge-detecting the key's own value),
    /// not InputAction.performed: Step 1's own investigation (see DECISIONS.md,
    /// docs/step_reports/step_01.md) already found that InputAction callbacks do not
    /// reliably fire from events injected via InputSystem.QueueStateEvent + Update() in
    /// this environment, which is exactly why InputTimingTests uses InputSystem.onEvent
    /// directly -- found the hard way in Step 8 when a live PlayMode test showed every
    /// single simulated key press being silently dropped (zero ResponseReceived calls)
    /// despite the raw key state updating correctly.
    /// </summary>
    public sealed class KeyboardResponseInput : IResponseInput, IDisposable
    {
        private readonly string _controlName;
        private readonly Func<bool> _isApplicationFocused;
        private bool _wasDown;

        public event Action<double> ResponseReceived;

        public string ResponseSource => "keyboard";

        /// <summary>responseKeyBindingPath, e.g. "&lt;Keyboard&gt;/space" -- built by the
        /// caller from config.input.response_key, never hardcoded here. Only the control
        /// name (the part after the last '/') is used to look it up on whichever Keyboard
        /// device the event came from.
        /// isApplicationFocused defaults to UnityEngine.Application.isFocused; a test
        /// supplies a fake provider instead, since that engine property can't be set
        /// directly. This app never sets InputSystem.settings.backgroundBehavior to
        /// IgnoreFocus (DECISIONS.md), so Unity's own device-level focus gating already
        /// stops truly background key presses from reaching here in production -- this
        /// check is a second, explicit guarantee that a response-key event while the app
        /// is not the focused window is never recorded, not even as a stray press.</summary>
        public KeyboardResponseInput(string responseKeyBindingPath, Func<bool> isApplicationFocused = null)
        {
            int slash = responseKeyBindingPath.LastIndexOf('/');
            _controlName = slash >= 0 ? responseKeyBindingPath.Substring(slash + 1) : responseKeyBindingPath;
            _isApplicationFocused = isApplicationFocused ?? (() => UnityEngine.Application.isFocused);

            // BLOCKING BUG found 2026-12-20 (HUMAN_CHECKS): _wasDown used to default to
            // false unconditionally. If the response key is still physically held down the
            // instant a NEW KeyboardResponseInput is constructed -- exactly what happens in
            // the real app when the clinician is still holding the key down from System
            // Check's own response-key confirmation at the moment START SESSION's click
            // handler constructs PatientFlowController's own listener -- the next input
            // event that merely reports the key as still down (an OS auto-repeat, or any
            // unrelated keyboard state resync) reads as a brand new rising edge on this
            // fresh instance, firing ResponseReceived immediately and silently advancing
            // the patient flow one extra screen before the patient/clinician ever saw it.
            // Reading the key's real current state at construction time instead makes a
            // new listener agree with reality from its very first event.
            if (Keyboard.current != null && Keyboard.current.TryGetChildControl(_controlName) is ButtonControl initialControl)
            {
                _wasDown = initialControl.isPressed;
            }
            InputSystem.onEvent += OnInputEvent;
        }

        private void OnInputEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (!_isApplicationFocused()) return;
            if (!(device is Keyboard keyboard)) return;
            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>()) return;

            if (!(keyboard.TryGetChildControl(_controlName) is ButtonControl control)) return;

            bool isDownInEvent = control.ReadValueFromEvent(eventPtr) >= control.pressPointOrDefault;

            // Rising edge only: this is the key-down edge SPEC 7.4 requires. OS auto-repeat
            // re-sends "already down" state, which never creates a new rising edge here, so
            // holding the key down produces exactly one event.
            if (isDownInEvent && !_wasDown)
            {
                ResponseReceived?.Invoke(eventPtr.time);
            }
            _wasDown = isDownInEvent;
        }

        public void Dispose()
        {
            InputSystem.onEvent -= OnInputEvent;
        }
    }
}
