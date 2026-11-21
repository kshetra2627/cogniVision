using System;

namespace CogniVision.Input
{
    /// <summary>
    /// SPEC.md section 2.3: "the Trial Engine depends only on IResponseInput, which raises
    /// ResponseReceived(double monotonicTimeSeconds)." The only implementation in this
    /// version is KeyboardResponseInput; a Bluetooth implementation can be added later
    /// behind the same interface (Appendix C -- not built in this version).
    /// </summary>
    public interface IResponseInput
    {
        event Action<double> ResponseReceived;

        /// <summary>SPEC Trial.response_source: "keyboard" for this version
        /// ("bluetooth_remote" reserved).</summary>
        string ResponseSource { get; }
    }
}
