using System;
using UnityEngine.InputSystem;

namespace CogniVision.Input
{
    /// <summary>SPEC.md section 7.5: real implementation of IClinicianControls, listening
    /// to config.input.clinician_pause_key (Esc by default, never hardcoded).</summary>
    public sealed class KeyboardClinicianControls : IClinicianControls, IDisposable
    {
        private readonly InputAction _action;

        public event Action<double> PauseRequested;

        public KeyboardClinicianControls(string pauseKeyBindingPath)
        {
            _action = new InputAction(binding: pauseKeyBindingPath, type: InputActionType.Button);
            _action.performed += OnPerformed;
            _action.Enable();
        }

        private void OnPerformed(InputAction.CallbackContext ctx)
        {
            PauseRequested?.Invoke(ctx.time);
        }

        public void Dispose()
        {
            _action.performed -= OnPerformed;
            _action.Dispose();
        }
    }
}
