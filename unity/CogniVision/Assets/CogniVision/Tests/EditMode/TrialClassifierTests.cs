using NUnit.Framework;
using CogniVision.Assessment;

namespace CogniVision.Tests.EditMode
{
    /// <summary>
    /// SPEC.md section 23.2 "Classification" table and section 23.5 "Timing boundaries"
    /// table (exposure_only, g=200, T=2000; on/off on the integer-ms session timeline).
    /// </summary>
    public class TrialClassifierTests
    {
        private const long On = 1000;
        private const long ExposureMs = 500;
        private const long Off = On + ExposureMs; // 1500
        private const long G = 200;
        private const long T = 2000;

        [Test]
        public void PressDuringExposure_Valid()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, On + 100);
            Assert.That(rv, Is.EqualTo(ResponseValidity.Valid));
            Assert.That(TrialClassifier.IsDetected(TrialValidity.Valid, rv), Is.True);
        }

        [Test]
        public void Press100MsAfterOffset_Valid()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, Off + 100);
            Assert.That(rv, Is.EqualTo(ResponseValidity.Valid));
        }

        [Test]
        public void PressExactly200MsAfterOffset_Valid_InclusiveBoundary()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, Off + G);
            Assert.That(rv, Is.EqualTo(ResponseValidity.Valid));
        }

        [Test]
        public void Press201MsAfterOffset_Late()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, Off + G + 1);
            Assert.That(rv, Is.EqualTo(ResponseValidity.Late));
            Assert.That(TrialClassifier.IsDetected(TrialValidity.Valid, rv), Is.False);
        }

        [Test]
        public void NoPress_None()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, null);
            Assert.That(rv, Is.EqualTo(ResponseValidity.None));
        }

        [Test]
        public void PressAt_OnMinus1_TreatedAsOutsideWindow()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, On - 1);
            Assert.That(rv, Is.EqualTo(ResponseValidity.None)); // caller routes this as a stray press to the previous phase
        }

        [Test]
        public void PressAt_On_Valid()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, On);
            Assert.That(rv, Is.EqualTo(ResponseValidity.Valid));
        }

        [Test]
        public void PressAt_OnPlus1999_Late_WhenOffPlusGLessThan()
        {
            // off+g = 1700 < on+1999 = 2999, so this falls in the late window.
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, On + 1999);
            Assert.That(rv, Is.EqualTo(ResponseValidity.Late));
        }

        [Test]
        public void PressAt_OnPlusT_TreatedAsOutsideWindow_HalfOpen()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, On + T);
            Assert.That(rv, Is.EqualTo(ResponseValidity.None)); // caller routes this as a stray press to the next phase
        }

        [Test]
        public void InvalidTrial_ValidLookingPress_DetectedAlwaysFalse()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.ExposureOnly, On, Off, G, T, On + 50);
            Assert.That(rv, Is.EqualTo(ResponseValidity.Valid)); // response_validity kept for debugging
            Assert.That(TrialClassifier.IsDetected(TrialValidity.Invalid, rv), Is.False);
        }

        [Test]
        public void FullTimeoutWindow_PressAt1_9s_Detected()
        {
            var rv = TrialClassifier.Classify(ResponseWindowMode.FullTimeoutWindow, On, Off, G, T, On + 1900);
            Assert.That(rv, Is.EqualTo(ResponseValidity.Valid));
            Assert.That(TrialClassifier.IsDetected(TrialValidity.Valid, rv), Is.True);
        }

        [Test]
        public void FullTimeoutWindow_HasNoLateWindow()
        {
            // Even very close to on+T, full_timeout_window has no "late" classification.
            var rv = TrialClassifier.Classify(ResponseWindowMode.FullTimeoutWindow, On, Off, G, T, On + T - 1);
            Assert.That(rv, Is.EqualTo(ResponseValidity.Valid));
        }
    }
}
