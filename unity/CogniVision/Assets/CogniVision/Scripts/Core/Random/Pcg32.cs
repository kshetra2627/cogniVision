using System.Collections.Generic;
using CogniVision.Core.Constants;

namespace CogniVision.Core.Random
{
    /// <summary>
    /// PCG32 (O'Neill), per SPEC.md section 6.1: multiple independent streams, never shared.
    /// Mirrored exactly in analysis/cv_analysis/pcg32.py -- both must give identical output
    /// for the same (seed, streamId), verified by EditMode/pytest parity tests.
    /// </summary>
    public sealed class Pcg32 : IRandom
    {
        private ulong _state;
        private readonly ulong _inc;

        public Pcg32(ulong seed, ulong streamId)
        {
            _state = 0;
            _inc = (streamId << 1) | 1;
            Step();
            _state += seed;
            Step();
        }

        private uint Step()
        {
            ulong oldState = _state;
            _state = oldState * UnitConstants.Pcg32Multiplier + _inc;
            uint xorshifted = (uint)(((oldState >> UnitConstants.Pcg32XorshiftFirstShift) ^ oldState) >> UnitConstants.Pcg32XorshiftSecondShift);
            int rot = (int)(oldState >> UnitConstants.Pcg32RotationShift);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & UnitConstants.Pcg32OutputBits));
        }

        public uint NextUInt() => Step();

        public double NextDouble() => NextUInt() / UnitConstants.TwoToThe32;

        public float UniformFloat(float min, float max) => min + (float)NextDouble() * (max - min);

        public int UniformInt(int minInclusive, int maxInclusive)
        {
            uint range = (uint)(maxInclusive - minInclusive + 1);
            uint threshold = (uint)((0x100000000UL - range) % range);
            uint r;
            do { r = NextUInt(); } while (r < threshold);
            return minInclusive + (int)(r % range);
        }

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UniformInt(0, i);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
