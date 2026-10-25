using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>
    /// SPEC.md Step 1 check (d) (section 7.1): measures whether the Input System's low-level
    /// event time (InputEventPtr.time, the same clock InputAction.CallbackContext.time is
    /// derived from) shares the base of Time.realtimeSinceStartupAsDouble in this Unity
    /// version, and records any offset. Mirrors the queue+update pattern Unity's own
    /// Integration_CanSendAndReceiveEvents test (com.unity.inputsystem package) uses and
    /// confirms works in this exact headless batch-mode environment.
    /// </summary>
    public class InputTimingTests
    {
        [Test]
        public void InputEventTime_SharesBaseWithRealtimeSinceStartup()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            double? capturedEventTime = null;

            void OnEvent(InputEventPtr eventPtr, InputDevice device)
            {
                if (device == keyboard)
                {
                    capturedEventTime = eventPtr.time;
                }
            }

            InputSystem.onEvent += OnEvent;
            try
            {
                double before = Time.realtimeSinceStartupAsDouble;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                double after = Time.realtimeSinceStartupAsDouble;

                Assert.That(keyboard.spaceKey.isPressed, Is.True, "Key state did not update -- QueueStateEvent/Update did not work as expected.");
                Assert.That(capturedEventTime.HasValue, Is.True, "No input event was observed via InputSystem.onEvent.");

                double offsetFromBefore = capturedEventTime.Value - before;
                double offsetFromAfter = capturedEventTime.Value - after;

                TestContext.WriteLine($"Time.realtimeSinceStartupAsDouble before: {before:F6}");
                TestContext.WriteLine($"InputEventPtr.time:                       {capturedEventTime.Value:F6}");
                TestContext.WriteLine($"Time.realtimeSinceStartupAsDouble after:  {after:F6}");
                TestContext.WriteLine($"offset (event - before): {offsetFromBefore:F6}s, (event - after): {offsetFromAfter:F6}s");

                // Same base/epoch means the event time must be within a small window around
                // [before, after] -- not off by a large constant offset (which would indicate
                // a different epoch than Time.realtimeSinceStartupAsDouble).
                Assert.That(capturedEventTime.Value, Is.InRange(before - 1.0, after + 1.0),
                    "InputEventPtr.time does not share Time.realtimeSinceStartupAsDouble's base " +
                    "(event time fell far outside the window measured around it) -- see docs/step_reports/step_01.md.");
            }
            finally
            {
                InputSystem.onEvent -= OnEvent;
                InputSystem.RemoveDevice(keyboard);
            }
        }
    }
}
