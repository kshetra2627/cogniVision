using System;

namespace CogniVision.Core.Constants
{
    /// <summary>
    /// SPEC.md section 0.3: unit conversions and mathematical constants (1000 ms per s,
    /// degrees<->radians, pi). Deliberately compile-time, excluded from check_hardcoding.py.
    /// Mirrored in analysis/cv_analysis/units.py.
    /// </summary>
    public static class UnitConstants
    {
        public const double DegToRad = Math.PI / 180.0;
        public const double RadToDeg = 180.0 / Math.PI;
        public const int MillisecondsPerSecond = 1000;
        public const int SecondsPerDay = 86400;
        public const long MillisecondsPerDay = (long)MillisecondsPerSecond * SecondsPerDay;

        /// <summary>SPEC.md section 5.1 R1/G6: each of the 8 canonical regions spans a 45-degree sector.</summary>
        public const double RegionSectorDeg = 45.0;

        /// <summary>Full turn, used for angle wraparound candidate generation (section 11.4).</summary>
        public const double FullTurnDeg = 360.0;

        /// <summary>SPEC.md section 11.8 exact formula: "Y = 0.2126*R + 0.7152*G + 0.0722*B"
        /// (Rec. 709 relative luminance on linear values).</summary>
        public const double LuminanceRedWeight = 0.2126;
        public const double LuminanceGreenWeight = 0.7152;
        public const double LuminanceBlueWeight = 0.0722;

        /// <summary>Axis angles (right/up/left/down) used by the FOV and cockpit-window checks (section 11.4/11.6).</summary>
        public static readonly double[] AxisAnglesDeg = { 0.0, 90.0, 180.0, 270.0 };

        /// <summary>SPEC.md section 5.1 table: canonical region center angles, counter-clockwise from right.</summary>
        public const double RegionCenterUL = 135.0;
        public const double RegionCenterU = 90.0;
        public const double RegionCenterUR = 45.0;
        public const double RegionCenterR = 0.0;
        public const double RegionCenterBR = 315.0;
        public const double RegionCenterB = 270.0;
        public const double RegionCenterBL = 225.0;
        public const double RegionCenterL = 180.0;

        /// <summary>SPEC.md section 11.4: the failing-eccentricity message is rounded down to this precision.</summary>
        public const double FovMessageRoundingStepsPerDegree = 10.0;

        /// <summary>SPEC.md section 4 Trial table: asteroid_id is asteroid_01..asteroid_06
        /// from the fixed target set.</summary>
        public const int TargetAsteroidVariantCount = 6;

        /// <summary>PCG32 (O'Neill): fixed constants from the published algorithm, not
        /// tunable config -- SPEC.md section 6.1.</summary>
        public const ulong Pcg32Multiplier = 6364136223846793005UL;
        public const int Pcg32XorshiftFirstShift = 18;
        public const int Pcg32XorshiftSecondShift = 27;
        public const int Pcg32RotationShift = 59;
        public const int Pcg32OutputBits = 31; // bit mask for the final rotate (32-bit output, 0-31)
        public const double TwoToThe32 = 4294967296.0;
        public const int Sha256PrefixBytesForSceneSeed = 8;
        public const int BitsPerByte = 8;
    }
}
