using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using CogniVision.Input;

namespace CogniVision.Tests.PlayMode
{
    /// <summary>SPEC.md section 7.5 / DECISIONS.md 2026-11-26: this app never sets
    /// InputSystem.settings.backgroundBehavior to IgnoreFocus in production, so Unity's own
    /// device-level focus gating already stops background key presses reaching the app. This
    /// test proves the second, explicit guarantee in KeyboardResponseInput itself: a
    /// response-key event while the application is not the focused window is never recorded
    /// as a response, not even as a stray press (it never reaches ResponseReceived at all).
    /// Uses an injected isApplicationFocused provider since Application.isFocused itself
    /// can't be set directly in a test.</summary>
    public class KeyboardResponseInputTests
    {
        [Test]
        public void EventWhileUnfocused_IsNeverRecorded()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            KeyboardResponseInput input = null;
            try
            {
                bool received = false;
                input = new KeyboardResponseInput("<Keyboard>/space", isApplicationFocused: () => false);
                input.ResponseReceived += _ => received = true;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();

                Assert.That(received, Is.False,
                    "a response-key event while the app is not focused must never be recorded");
            }
            finally
            {
                input?.Dispose();
                InputSystem.RemoveDevice(keyboard);
            }
        }

        [Test]
        public void EventWhileFocused_IsRecorded()
        {
            // Sanity check that the focus guard doesn't also suppress the normal case.
            var keyboard = InputSystem.AddDevice<Keyboard>();
            KeyboardResponseInput input = null;
            try
            {
                bool received = false;
                input = new KeyboardResponseInput("<Keyboard>/space", isApplicationFocused: () => true);
                input.ResponseReceived += _ => received = true;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();

                Assert.That(received, Is.True);
            }
            finally
            {
                input?.Dispose();
                InputSystem.RemoveDevice(keyboard);
            }
        }

        /// <summary>SPEC 7.1: timestamps come from the Input System event's own time
        /// (InputEventPtr.time), not the time the handler happens to run. Captures the same
        /// event's time via the raw InputSystem.onEvent hook (the mechanism Step 1 already
        /// proved shares Time.realtimeSinceStartupAsDouble's base) and asserts
        /// KeyboardResponseInput reports the identical value, not a separately-read clock.</summary>
        [Test]
        public void ResponseReceived_UsesTheInputEventsOwnTimestamp()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            KeyboardResponseInput input = null;
            double? rawEventTime = null;
            void CaptureRawEventTime(InputEventPtr ptr, InputDevice dev)
            {
                if (dev == keyboard) rawEventTime = ptr.time;
            }
            try
            {
                InputSystem.onEvent += CaptureRawEventTime;
                double? reportedTime = null;
                input = new KeyboardResponseInput("<Keyboard>/space", isApplicationFocused: () => true);
                input.ResponseReceived += t => reportedTime = t;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();

                Assert.That(rawEventTime.HasValue, Is.True);
                Assert.That(reportedTime.HasValue, Is.True);
                Assert.That(reportedTime.Value, Is.EqualTo(rawEventTime.Value),
                    "ResponseReceived must report the event's own InputEventPtr.time exactly, not a clock read at handler time");
            }
            finally
            {
                InputSystem.onEvent -= CaptureRawEventTime;
                input?.Dispose();
                InputSystem.RemoveDevice(keyboard);
            }
        }

        /// <summary>SPEC 7.4: "Only key-down events of input.response_key count. Key-up
        /// events are ignored."</summary>
        [Test]
        public void KeyUp_IsIgnored()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            KeyboardResponseInput input = null;
            try
            {
                int count = 0;
                input = new KeyboardResponseInput("<Keyboard>/space", isApplicationFocused: () => true);
                input.ResponseReceived += _ => count++;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                Assert.That(count, Is.EqualTo(1));

                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); // release
                InputSystem.Update();

                Assert.That(count, Is.EqualTo(1), "a key-up event must never raise ResponseReceived");
            }
            finally
            {
                input?.Dispose();
                InputSystem.RemoveDevice(keyboard);
            }
        }

        /// <summary>SPEC 7.4: "OS auto-repeat key-downs... are ignored, so holding Space
        /// produces exactly one press." Re-sending the same already-down state (what OS
        /// auto-repeat looks like at the state level) must not create a second edge.</summary>
        [Test]
        public void AutoRepeat_StillDownState_IsIgnored()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            KeyboardResponseInput input = null;
            try
            {
                int count = 0;
                input = new KeyboardResponseInput("<Keyboard>/space", isApplicationFocused: () => true);
                input.ResponseReceived += _ => count++;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); // repeat, still down
                InputSystem.Update();

                Assert.That(count, Is.EqualTo(1), "holding the key down must produce exactly one event");
            }
            finally
            {
                input?.Dispose();
                InputSystem.RemoveDevice(keyboard);
            }
        }

        /// <summary>BLOCKING BUG found 2026-12-20 (HUMAN_CHECKS): "only the Mission Briefing
        /// screen appears" -- a new KeyboardResponseInput used to default _wasDown to false
        /// regardless of the key's real physical state. In the real app, the clinician may
        /// still be physically holding the response key down from System Check's own
        /// confirmation at the exact moment START SESSION's click handler constructs
        /// PatientFlowController's own listener; the next input event that merely reports
        /// the key as still down then read as a brand-new rising edge on the fresh
        /// instance, silently advancing the patient flow one extra screen before anyone
        /// could see it. A listener constructed while the key is already down must not
        /// fire until a real release-then-press cycle happens.</summary>
        [Test]
        public void ConstructedWhileKeyAlreadyDown_DoesNotFireOnNextStillDownEvent()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            KeyboardResponseInput input = null;
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update(); // key is now physically down before the listener exists

                int count = 0;
                input = new KeyboardResponseInput("<Keyboard>/space", isApplicationFocused: () => true);
                input.ResponseReceived += _ => count++;

                // Any later event that merely reports the key as still down (an OS
                // auto-repeat, or an unrelated state resync) -- must not look like a fresh
                // press to a listener that started while the key was already held.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                Assert.That(count, Is.EqualTo(0), "a listener built while the key is already down must not fire on the next still-down event");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); // real release
                InputSystem.Update();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space)); // real new press
                InputSystem.Update();
                Assert.That(count, Is.EqualTo(1), "a genuine release-then-press cycle must still fire exactly once");
            }
            finally
            {
                input?.Dispose();
                InputSystem.RemoveDevice(keyboard);
            }
        }

        /// <summary>SPEC 7.4 / 0.3: "All other keys are ignored" -- only input.response_key
        /// (here bound to Space) counts.</summary>
        [Test]
        public void OtherKey_IsIgnored()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            KeyboardResponseInput input = null;
            try
            {
                int count = 0;
                input = new KeyboardResponseInput("<Keyboard>/space", isApplicationFocused: () => true);
                input.ResponseReceived += _ => count++;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A));
                InputSystem.Update();

                Assert.That(count, Is.EqualTo(0), "a key other than the configured response key must never raise ResponseReceived");
            }
            finally
            {
                input?.Dispose();
                InputSystem.RemoveDevice(keyboard);
            }
        }
    }
}
