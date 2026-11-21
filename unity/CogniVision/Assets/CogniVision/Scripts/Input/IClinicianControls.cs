using System;

namespace CogniVision.Input
{
    /// <summary>
    /// SPEC.md section 7.5: input.clinician_pause_key (Esc) is a clinician control, never a
    /// child response. Handled by a separate path from IResponseInput; the trial engine
    /// never sees it.
    /// </summary>
    public interface IClinicianControls
    {
        event Action<double> PauseRequested;
    }
}
