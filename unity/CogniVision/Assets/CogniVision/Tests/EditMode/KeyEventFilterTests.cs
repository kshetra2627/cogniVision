using NUnit.Framework;
using CogniVision.Assessment;

namespace CogniVision.Tests.EditMode
{
    /// <summary>
    /// SPEC.md section 7.4 (debounce, held-key rule) and section 23.5's matching
    /// timing-boundary rows. Note: "OS auto-repeat key-downs are ignored" is not
    /// independently testable at this layer -- KeyEventFilter is only ever given genuine
    /// key-down edges; auto-repeat suppression happens in the concrete input source
    /// (KeyboardResponseInput relies on the Input System's edge-triggered "performed"
    /// callback, proven in Step 1's InputTimingTests not to double-fire).
    /// </summary>
    public class KeyEventFilterTests
    {
        [Test]
        public void KeyDownWithin150Ms_SamePhase_IsDiscarded()
        {
            var filter = new KeyEventFilter(debounceMs: 150);
            Assert.That(filter.RegisterKeyDown(1000), Is.True);
            filter.RegisterKeyUp();
            Assert.That(filter.RegisterKeyDown(1100), Is.False); // 100ms later, same phase -> discarded
        }

        [Test]
        public void DebounceDoesNotCrossPhases()
        {
            // "Stray at on-50, then key-down at on+10 (within debounce_ms of the stray) ->
            // trial valid -- debounce does not cross phases."
            var filter = new KeyEventFilter(debounceMs: 150);
            filter.RegisterKeyDown(950); // stray, in the pre-trial phase
            filter.RegisterKeyUp();

            filter.SetPhase(); // onset: phase changes to "trial", debounce state resets

            Assert.That(filter.RegisterKeyDown(1010), Is.True); // only 60ms after the stray, but a new phase
        }

        [Test]
        public void TwoKeyDownsFartherApartThanDebounce_BothEligible_ButClassifierUsesOnlyFirst()
        {
            var filter = new KeyEventFilter(debounceMs: 150);
            Assert.That(filter.RegisterKeyDown(1000), Is.True);
            filter.RegisterKeyUp();
            Assert.That(filter.RegisterKeyDown(1200), Is.True); // 200ms later: not debounced
            // SPEC 8 "First-response rule": the caller must use only the first eligible
            // press for classification; the second is ignored, not a stray press. That
            // policy lives in the caller (the future live trial loop), not in this filter.
        }

        [Test]
        public void HeldKeyAcrossPhaseChange_NeverRegistersForNewPhase()
        {
            // "Space held down from before on through the whole window -> none (missed);
            // no stray, no response." Modeled here: the key-down edge happened in the
            // previous phase; no new edge event occurs at the phase boundary, so nothing is
            // ever passed to RegisterKeyDown for the new ("trial") phase.
            var filter = new KeyEventFilter(debounceMs: 150);
            filter.RegisterKeyDown(900); // pressed before onset, still held
            filter.SetPhase(); // onset happens while key is still down -- no edge event here
            Assert.That(filter.IsKeyCurrentlyHeld, Is.True);
            // No RegisterKeyDown call occurs during the whole trial window: the caller's
            // TrialClassifier correctly receives firstEligiblePressMs = null -> None.
        }

        [Test]
        public void HeldKeyThenReleasedThenPressedAgain_IsEligible()
        {
            var filter = new KeyEventFilter(debounceMs: 150);
            filter.RegisterKeyDown(900);
            filter.SetPhase();
            filter.RegisterKeyUp();
            Assert.That(filter.RegisterKeyDown(1300), Is.True); // pressed again at on+300
        }
    }
}
