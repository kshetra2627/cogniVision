using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using CogniVision.Core.Constants;

namespace CogniVision.Scene
{
    /// <summary>SPEC.md section 11.8: the assessment-field background luminance check.
    /// "Assessment field = the annulus from central_exclusion_deg to
    /// eccentricity_range_deg[1] + size_range_deg[1]/2 around fixation... render check_frames
    /// frames... into a RenderTexture created with linear read/write and a half-float
    /// format, read back with AsyncGPUReadback. Per pixel, relative luminance on linear
    /// values: Y = 0.2126R + 0.7152G + 0.0722B. Over field pixels across all frames: mean Y
    /// and 99th-percentile Y."
    ///
    /// A pixel's eccentricity is reconstructed from the camera's own vertical FOV/aspect
    /// (not from the G1-G7 placement formulas directly, since this measures what the GPU
    /// actually rendered, independent of any target/body's own position math) -- an
    /// approximation appropriate to what section 11.8 itself calls "a software consistency
    /// guard on rendered pixel values", not a physical photometric calibration.</summary>
    public static class LuminanceMeasurement
    {
        public readonly struct FieldStats
        {
            public readonly double Mean;
            public readonly double P99;
            public readonly int SampleCount;
            public FieldStats(double mean, double p99, int sampleCount) { Mean = mean; P99 = p99; SampleCount = sampleCount; }
        }

        public static IEnumerator MeasureField(
            Camera cam, int width, int height, int frameCount,
            double centralExclusionDeg, double outerEdgeDeg, Action<FieldStats> onComplete)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); // allow-literal: standard 24-bit depth buffer, a rendering engineering constant, not a SPEC value
            var previousTarget = cam.targetTexture;
            var previousRect = cam.pixelRect;
            cam.targetTexture = rt;
            cam.pixelRect = new Rect(0, 0, width, height);

            var samples = new System.Collections.Generic.List<double>(width * height / 4); // allow-literal: initial list-capacity hint (the annulus covers roughly a quarter of the frame), a performance heuristic, not a SPEC value

            try
            {
                double tanHalfV = Math.Tan(cam.fieldOfView / 2.0 * UnitConstants.DegToRad);
                double tanHalfH = tanHalfV * cam.aspect;

                for (int frame = 0; frame < frameCount; frame++)
                {
                    RenderTexture.active = rt;
                    cam.Render();

                    // RGBAFloat (not RGBAHalf): a half-float pixel is 8 bytes (2 bytes x 4
                    // channels), but NativeArray<Color> above reads 16 bytes per element --
                    // requesting an RGBAFloat conversion during readback keeps the returned
                    // buffer's per-pixel byte layout matching Color exactly (confirmed by a
                    // real run: RGBAHalf returned a buffer with half as many elements as
                    // pixels and threw an IndexOutOfRangeException here).
                    var request = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAFloat);
                    while (!request.done) yield return null;
                    if (request.hasError)
                    {
                        throw new InvalidOperationException("AsyncGPUReadback failed for the luminance field measurement");
                    }

                    var data = request.GetData<Color>();
                    for (int y = 0; y < height; y++)
                    {
                        double ndcY = (y + 0.5) / height * 2.0 - 1.0;
                        for (int x = 0; x < width; x++)
                        {
                            double ndcX = (x + 0.5) / width * 2.0 - 1.0;
                            double hTan = ndcX * tanHalfH;
                            double vTan = ndcY * tanHalfV;
                            double eccDeg = Math.Atan(Math.Sqrt(hTan * hTan + vTan * vTan)) * UnitConstants.RadToDeg;
                            if (eccDeg < centralExclusionDeg || eccDeg > outerEdgeDeg) continue;

                            var pixel = data[y * width + x];
                            double lum = UnitConstants.LuminanceRedWeight * pixel.r
                                       + UnitConstants.LuminanceGreenWeight * pixel.g
                                       + UnitConstants.LuminanceBlueWeight * pixel.b;
                            samples.Add(lum);
                        }
                    }

                    yield return null; // let forward-motion animation (Starfield.Update) advance between frames
                }
            }
            finally
            {
                cam.targetTexture = previousTarget;
                cam.pixelRect = previousRect;
                RenderTexture.active = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }

            samples.Sort();
            double mean = samples.Count > 0 ? Mean(samples) : 0.0;
            double p99 = samples.Count > 0 ? Percentile(samples, 0.99) : 0.0; // allow-literal: SPEC 11.8 exact "99th-percentile Y" -- the statistical method itself, not the tunable p99_luminance_max threshold it is compared against
            onComplete(new FieldStats(mean, p99, samples.Count));
        }

        private static double Mean(System.Collections.Generic.List<double> sorted)
        {
            double sum = 0;
            foreach (var v in sorted) sum += v;
            return sum / sorted.Count;
        }

        private static double Percentile(System.Collections.Generic.List<double> sorted, double p)
        {
            int index = (int)Math.Ceiling(p * sorted.Count) - 1;
            index = Math.Max(0, Math.Min(sorted.Count - 1, index));
            return sorted[index];
        }
    }
}
