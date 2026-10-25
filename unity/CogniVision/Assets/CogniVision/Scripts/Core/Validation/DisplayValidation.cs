using System;
using System.Collections.Generic;
using System.Linq;
using CogniVision.Core.Constants;

namespace CogniVision.Core.Validation
{
    /// <summary>
    /// SPEC.md section 11.4 (FOV validation) and section 11.6 (cockpit clear-window check,
    /// the math part -- the PlayMode raycast half is a later step once real cockpit geometry
    /// exists). Canonical region centre angles from SPEC section 5.1.
    /// </summary>
    public static class DisplayValidation
    {
        public static readonly IReadOnlyDictionary<string, double> RegionCenterDeg = new Dictionary<string, double>
        {
            ["UL"] = UnitConstants.RegionCenterUL, ["U"] = UnitConstants.RegionCenterU,
            ["UR"] = UnitConstants.RegionCenterUR, ["R"] = UnitConstants.RegionCenterR,
            ["BR"] = UnitConstants.RegionCenterBR, ["B"] = UnitConstants.RegionCenterB,
            ["BL"] = UnitConstants.RegionCenterBL, ["L"] = UnitConstants.RegionCenterL,
        };

        private const double DegToRad = UnitConstants.DegToRad;
        private const double RadToDeg = UnitConstants.RadToDeg;

        public readonly struct Result
        {
            public readonly bool Passed;
            public readonly string FailureMessage;
            public Result(bool passed, string failureMessage) { Passed = passed; FailureMessage = failureMessage; }
            public static Result Pass() => new Result(true, null);
            public static Result Fail(string message) => new Result(false, message);
        }

        /// <summary>Candidate theta values (raw, not normalized to [0,360) -- cos/sin are
        /// periodic so this is safe and avoids wraparound bugs) for one region centre:
        /// centre - jitter, centre + jitter, and any of {0,90,180,270} inside that interval.</summary>
        public static IEnumerable<double> CandidateThetas(double centerDeg, double jitterDeg)
        {
            double lo = centerDeg - jitterDeg;
            double hi = centerDeg + jitterDeg;
            yield return lo;
            yield return hi;
            foreach (var axis in UnitConstants.AxisAnglesDeg)
            {
                if (AxisInInterval(axis, lo, hi)) yield return axis;
            }
        }

        private static bool AxisInInterval(double axis, double lo, double hi)
        {
            foreach (var offset in new[] { -UnitConstants.FullTurnDeg, 0.0, UnitConstants.FullTurnDeg })
            {
                double a = axis + offset;
                if (a >= lo && a <= hi) return true;
            }
            return false;
        }

        /// <summary>G6-based screen angle of a target centre at eccentricity E in direction theta.</summary>
        public static (double h, double v) ScreenAnglesForCandidate(double eccentricityDeg, double thetaDeg)
        {
            double tanE = Math.Tan(eccentricityDeg * DegToRad);
            double h = Math.Atan(tanE * Math.Abs(Math.Cos(thetaDeg * DegToRad))) * RadToDeg;
            double v = Math.Atan(tanE * Math.Abs(Math.Sin(thetaDeg * DegToRad))) * RadToDeg;
            return (h, v);
        }

        /// <summary>SPEC 11.4: FOV validation. widthCm/heightCm/viewingDistanceCm from the
        /// display profile; eccentricityMaxDeg/sizeMaxDeg/edgeMarginDeg from the assessment
        /// config; jitterDeg = region_geometry.angular_jitter_deg.</summary>
        public static Result CheckFov(
            double widthCm, double heightCm, double viewingDistanceCm,
            double eccentricityMaxDeg, double sizeMaxDeg, double edgeMarginDeg, double jitterDeg)
        {
            double halfH = Math.Atan((widthCm / 2.0) / viewingDistanceCm) * RadToDeg;
            double halfV = Math.Atan((heightCm / 2.0) / viewingDistanceCm) * RadToDeg;
            double r = sizeMaxDeg / 2.0;
            double m = edgeMarginDeg;

            double worstHMargin = double.PositiveInfinity;
            double worstVMargin = double.PositiveInfinity;
            double worstHCos = 0;
            double worstVSin = 0;

            foreach (var center in RegionCenterDeg.Values)
            {
                foreach (var theta in CandidateThetas(center, jitterDeg))
                {
                    var (h, v) = ScreenAnglesForCandidate(eccentricityMaxDeg, theta);
                    double hMargin = halfH - (h + r + m);
                    double vMargin = halfV - (v + r + m);
                    if (hMargin < worstHMargin) { worstHMargin = hMargin; worstHCos = Math.Abs(Math.Cos(theta * DegToRad)); }
                    if (vMargin < worstVMargin) { worstVMargin = vMargin; worstVSin = Math.Abs(Math.Sin(theta * DegToRad)); }
                }
            }

            if (worstHMargin >= 0 && worstVMargin >= 0)
            {
                return Result.Pass();
            }

            bool horizontalFails = worstHMargin < worstVMargin;
            string axis = horizontalFails ? "horizontal" : "vertical";
            double half = horizontalFails ? halfH : halfV;
            double cMax = horizontalFails ? worstHCos : worstVSin;
            double eMaxRad = Math.Atan(Math.Tan((half - r - m) * DegToRad) / cMax);
            double eMaxDeg = Math.Floor(eMaxRad * RadToDeg * UnitConstants.FovMessageRoundingStepsPerDegree) / UnitConstants.FovMessageRoundingStepsPerDegree;

            return Result.Fail($"largest eccentricity that fits: {eMaxDeg:F1}° ({axis} axis)");
        }

        /// <summary>SPEC 11.6: cockpit clear-window check (math only). leftDeg/rightDeg/upDeg/
        /// downDeg from the display profile's cockpit_window.</summary>
        public static Result CheckCockpitWindow(
            double leftDeg, double rightDeg, double upDeg, double downDeg,
            double eccentricityMaxDeg, double sizeMaxDeg, double edgeMarginDeg, double jitterDeg)
        {
            double r = sizeMaxDeg / 2.0;
            double m = edgeMarginDeg;

            foreach (var center in RegionCenterDeg.Values)
            {
                foreach (var theta in CandidateThetas(center, jitterDeg))
                {
                    var (h, v) = ScreenAnglesForCandidate(eccentricityMaxDeg, theta);
                    double cosT = Math.Cos(theta * DegToRad);
                    double sinT = Math.Sin(theta * DegToRad);
                    double hLimit = cosT >= 0 ? rightDeg : leftDeg;
                    double vLimit = sinT >= 0 ? upDeg : downDeg;

                    if (h + r + m > hLimit || v + r + m > vLimit)
                    {
                        return Result.Fail($"target at theta={theta:F1}°, ecc={eccentricityMaxDeg:F1}° exceeds the cockpit clear window");
                    }
                }
            }

            return Result.Pass();
        }

        /// <summary>SPEC 11.3 "what blocks a session": pixel aspect ratio vs physical aspect
        /// ratio must not differ by more than display_limits.max_aspect_mismatch.</summary>
        public static Result CheckAspectRatio(double widthCm, double heightCm, int pixelWidth, int pixelHeight, double maxAspectMismatch)
        {
            double physicalAspect = widthCm / heightCm;
            double pixelAspect = (double)pixelWidth / pixelHeight;
            if (Math.Abs(physicalAspect - pixelAspect) > maxAspectMismatch)
            {
                return Result.Fail("aspect mismatch");
            }
            return Result.Pass();
        }

        /// <summary>SPEC 11.5: destination body check, numeric part (diameter/clearance vs
        /// central exclusion, diameter vs max, brightness vs max). Measured peak luminance
        /// is a later-step PlayMode check once real galaxy content exists.</summary>
        public static Result CheckDestinationBody(
            double diameterDeg, double brightness,
            double centralExclusionDeg, double clearanceDeg, double maxDiameterDeg, double maxBrightness)
        {
            if (diameterDeg / 2.0 + clearanceDeg > centralExclusionDeg)
            {
                return Result.Fail("destination body diameter + clearance exceeds the central exclusion zone");
            }
            if (diameterDeg > maxDiameterDeg)
            {
                return Result.Fail("destination body diameter exceeds scene_limits.destination_body.max_diameter_deg");
            }
            if (brightness > maxBrightness)
            {
                return Result.Fail("destination body brightness exceeds scene_limits.destination_body.max_brightness");
            }
            return Result.Pass();
        }
    }
}
