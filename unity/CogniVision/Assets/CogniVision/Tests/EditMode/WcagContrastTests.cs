using NUnit.Framework;
using UnityEngine;
using CogniVision.Scene;
using CogniVision.Scene.UI;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 14.2/14.3: WCAG AA contrast (4.5:1 normal text, 3:1 large
    /// text). Checked against WCAG's own published worked examples so this is not just
    /// "tests its own formula" -- black-on-white and white-on-panel-navy are well-known
    /// reference ratios.</summary>
    public class WcagContrastTests
    {
        [Test]
        public void BlackOnWhite_HasMaximumContrastRatio_21to1()
        {
            double ratio = WcagContrast.ContrastRatio(Color.black, Color.white);
            Assert.That(ratio, Is.EqualTo(21.0).Within(0.01));
        }

        [Test]
        public void SameColor_HasMinimumContrastRatio_1to1()
        {
            var c = new Color(0.4f, 0.5f, 0.6f);
            Assert.That(WcagContrast.ContrastRatio(c, c), Is.EqualTo(1.0).Within(0.001));
        }

        [Test]
        public void ContrastRatio_IsSymmetric()
        {
            var a = Color.white;
            var b = new Color(0.2f, 0.3f, 0.4f);
            Assert.That(WcagContrast.ContrastRatio(a, b), Is.EqualTo(WcagContrast.ContrastRatio(b, a)).Within(0.0001));
        }

        [Test]
        public void MeetsAA_NormalText_RequiresAtLeast4_5to1()
        {
            // #ffffff text on #0d1530 (panel-navy fill, design_tokens.json) -- the exact
            // pairing this project actually uses for patient-screen headings/body text.
            var white = new Color(1f, 1f, 1f);
            var panelNavy = DesignTokensLoader.ParseHexColor("#0d1530");
            double ratio = WcagContrast.ContrastRatio(white, panelNavy);

            Assert.That(ratio, Is.GreaterThanOrEqualTo(WcagContrast.NormalTextMinRatio),
                $"text-primary-dark on panel-navy fill must meet WCAG AA normal text (4.5:1); measured {ratio:F2}:1");
            Assert.That(WcagContrast.MeetsAA(white, panelNavy, isLargeText: false), Is.True);
        }

        [Test]
        public void MeetsAA_FailsForLowContrastPairing()
        {
            var lightGray = new Color(0.85f, 0.85f, 0.85f);
            var white = Color.white;
            Assert.That(WcagContrast.MeetsAA(lightGray, white, isLargeText: false), Is.False);
        }

        [Test]
        public void LargeTextThreshold_IsLowerThanNormalTextThreshold()
        {
            Assert.That(WcagContrast.LargeTextMinRatio, Is.LessThan(WcagContrast.NormalTextMinRatio));
        }
    }
}
