using System.Collections.Generic;

namespace CogniVision.Core.Random
{
    /// <summary>
    /// SPEC.md section 6.1: the project PRNG interface. Never UnityEngine.Random or
    /// System.Random for anything that affects stimuli or scenery timing (CLAUDE.md).
    /// </summary>
    public interface IRandom
    {
        uint NextUInt();
        double NextDouble(); // [0, 1)
        float UniformFloat(float min, float max);
        int UniformInt(int minInclusive, int maxInclusive); // unbiased
        void Shuffle<T>(IList<T> list); // Fisher-Yates
    }
}
