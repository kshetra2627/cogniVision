using NUnit.Framework;
using UnityEngine;
using CogniVision.Scene.UI;

namespace CogniVision.Tests.EditMode
{
    /// <summary>HUMAN_CHECKS bug fix, 2026-12-21: "the tick shows as a '^' arrow." The
    /// checkmark's middle vertex was the HIGHEST of its three points (texture y=0 is the
    /// bottom, matched by how this baked texture is displayed with no separate flip), so the
    /// two strokes rose then fell -- a caret, not a checkmark. This test directly measures
    /// the rendered texture's own shape (not just the input vertex coordinates) to prove the
    /// middle vertex is the LOWEST point, the defining feature of a checkmark ("✓") as
    /// opposed to a caret ("^").</summary>
    public class CheckmarkIconTests
    {
        /// <summary>Finds the y-row (0 = bottom) with the highest alpha in the given column
        /// -- the column's own "most opaque" row, i.e. where the stroke passes through.</summary>
        private static int PeakAlphaRow(Texture2D tex, int x)
        {
            int bestY = -1;
            float bestAlpha = -1f;
            for (int y = 0; y < tex.height; y++)
            {
                float a = tex.GetPixel(x, y).a;
                if (a > bestAlpha)
                {
                    bestAlpha = a;
                    bestY = y;
                }
            }
            return bestY;
        }

        [Test]
        public void MiddleVertex_IsTheLowestPoint_NotTheHighest()
        {
            var tex = ProceduralUiTextures.BuildCheckmarkIcon();

            // Sample near each vertex's own x-fraction (0.16, 0.38, 0.84 of the texture
            // width, matching BuildCheckmarkIcon's own vertex placement) rather than
            // hardcoding the vertices' exact values here, so this test keeps proving the
            // real rendered shape even if the exact silhouette proportions are retuned later.
            int leftX = Mathf.RoundToInt(0.16f * tex.width);
            int middleX = Mathf.RoundToInt(0.38f * tex.width);
            int rightX = Mathf.RoundToInt(0.84f * tex.width);

            int leftY = PeakAlphaRow(tex, leftX);
            int middleY = PeakAlphaRow(tex, middleX);
            int rightY = PeakAlphaRow(tex, rightX);

            Assert.That(middleY, Is.LessThan(leftY), "the checkmark's middle vertex (the 'dip') must be lower than its left (short-stroke) end -- a caret has it higher instead");
            Assert.That(middleY, Is.LessThan(rightY), "the checkmark's middle vertex (the 'dip') must be lower than its right (long-stroke) end -- a caret has it higher instead");
            Assert.That(rightY, Is.GreaterThan(leftY), "the long stroke's far end must sit higher than the short stroke's far end, the standard checkmark silhouette");
        }
    }
}
