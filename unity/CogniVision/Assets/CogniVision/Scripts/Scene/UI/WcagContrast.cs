using UnityEngine;

namespace CogniVision.Scene.UI
{
    /// <summary>SPEC.md section 14.2/14.3: every text/background pairing on a spatial panel
    /// or any patient screen must meet WCAG AA (4.5:1 normal text, 3:1 large text). Pure math,
    /// the exact WCAG 2.x relative-luminance and contrast-ratio formulas -- no SPEC-tunable
    /// values here, so nothing in this file needs a config entry or an allow-literal comment
    /// (the WCAG constants, e.g. the 0.2126/0.7152/0.0722 luminance weights and the 0.05
    /// contrast-ratio offset, are the external standard's own fixed definition, not an
    /// engineering choice this project made).</summary>
    public static class WcagContrast
    {
        public const double NormalTextMinRatio = 4.5; // allow-literal: WCAG 2.x AA normal-text threshold, the external standard's own fixed value
        public const double LargeTextMinRatio = 3.0; // allow-literal: WCAG 2.x AA large-text threshold, the external standard's own fixed value

        public static double RelativeLuminance(Color c)
        {
            double r = Channel(c.r);
            double g = Channel(c.g);
            double b = Channel(c.b);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b; // allow-literal: WCAG 2.x relative-luminance channel weights, the external standard's own fixed formula
        }

        public static double ContrastRatio(Color a, Color b)
        {
            double la = RelativeLuminance(a);
            double lb = RelativeLuminance(b);
            double lighter = System.Math.Max(la, lb);
            double darker = System.Math.Min(la, lb);
            return (lighter + 0.05) / (darker + 0.05); // allow-literal: WCAG 2.x contrast-ratio formula's fixed 0.05 offset, the external standard's own definition
        }

        public static bool MeetsAA(Color foreground, Color background, bool isLargeText) =>
            ContrastRatio(foreground, background) >= (isLargeText ? LargeTextMinRatio : NormalTextMinRatio);

        private static double Channel(float srgb)
        {
            double c = srgb;
            return c <= 0.03928 ? c / 12.92 : System.Math.Pow((c + 0.055) / 1.055, 2.4); // allow-literal: WCAG 2.x sRGB-to-linear channel formula, the external standard's own fixed constants
        }
    }
}
