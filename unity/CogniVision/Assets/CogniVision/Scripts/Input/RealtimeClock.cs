using CogniVision.Core.Timing;
using UnityEngine;

namespace CogniVision.Input
{
    /// <summary>SPEC.md section 7.1: IClock.MonotonicSeconds = Time.realtimeSinceStartupAsDouble.</summary>
    public sealed class RealtimeClock : IClock
    {
        public double MonotonicSeconds => Time.realtimeSinceStartupAsDouble;
    }
}
