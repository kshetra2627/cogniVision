using System;
using UnityEngine.InputSystem;

namespace CogniVision.Input
{
    /// <summary>
    /// SPEC.md sections 2.3 and 7.4: listens only to input.response_key (Space by default,
    /// from config -- never hardcoded, SPEC 0.3). All other keys are ignored. Key-up events
    /// and OS auto-repeat key-downs never raise ResponseReceived, so holding the key down
    /// produces exactly one event. Timestamps come from the Input System event time
    /// (InputAction.CallbackContext.time), confirmed in Step 1 to share
    /// Time.realtimeSinceStartupAsDouble's base in this Unity version.
    /// </summary>
    public sealed class KeyboardResponseInput : IResponseInput, IDisposable
    {
        private readonly InputAction _action;

        public event Action<double> ResponseReceived;

        public string ResponseSource => "keyboard";

        /// <summary>responseKeyBindingPath, e.g. "&lt;Keyboard&gt;/space" -- built by the
        /// caller from config.input.response_key, never hardcoded here.</summary>
        public KeyboardResponseInput(string responseKeyBindingPath)
        {
            _action = new InputAction(binding: responseKeyBindingPath, type: InputActionType.Button);
            _action.performed += OnPerformed;
            _action.Enable();
        }

        private void OnPerformed(InputAction.CallbackContext ctx)
        {
            // InputActionType.Button with the default press interaction fires "performed"
            // exactly once per physical press (not on OS auto-repeat, not on release),
            // which is the key-down edge SPEC 7.4 requires.
            ResponseReceived?.Invoke(ctx.time);
        }

        public void Dispose()
        {
            _action.performed -= OnPerformed;
            _action.Dispose();
        }
    }
}
