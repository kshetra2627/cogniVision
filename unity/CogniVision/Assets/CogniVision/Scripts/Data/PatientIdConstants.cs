namespace CogniVision.Data
{
    /// <summary>SPEC.md section 17.1: patient_id = "CV-" + 6 characters from this exact
    /// alphabet (no 0/1/I/L/O ambiguity with digits or each other), generated with a
    /// cryptographic RNG.</summary>
    public static class PatientIdConstants
    {
        public const string Prefix = "CV-";
        public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
        public const int CodeChars = 6; // allow-literal: SPEC 17.1 "CV-" + 6 characters, exact
    }
}
