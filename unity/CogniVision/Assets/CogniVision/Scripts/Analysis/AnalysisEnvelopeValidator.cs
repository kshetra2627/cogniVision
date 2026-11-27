using CogniVision.Core.Json;

namespace CogniVision.Analysis
{
    public sealed class EnvelopeValidationResult
    {
        public bool Valid;
        public string ErrorMessage;
        public JsonValue Report;
        public string DetectionMapPngBase64;
    }

    /// <summary>SPEC.md section 2.4: "Unity validates the envelope (required fields,
    /// invariants section 16.2) and stores it in the SessionReport table." Also enforces
    /// "writes one JSON envelope to stdout and nothing else" -- any malformed or extra
    /// output is rejected, never partially trusted.</summary>
    public static class AnalysisEnvelopeValidator
    {
        private static readonly string[] MandatoryReportFields =
        {
            "schema_version", "generated_at", "session_id", "patient_id", "mode", "platform",
            "quality_flag", "total_trials", "valid_trials", "detected_trials", "missed_trials",
            "late_trials", "invalid_trials", "overall_detection_rate", "mean_rt_ms", "median_rt_ms",
            "regions", "detection_map", "missed_pattern", "comparison", "provenance",
        };

        public static EnvelopeValidationResult Validate(string stdout, string expectedSessionId)
        {
            var lines = stdout.TrimEnd('\n', '\r').Split('\n');
            string jsonLine = null;
            int nonEmptyLineCount = 0;
            foreach (var line in lines)
            {
                if (line.Trim().Length == 0) continue;
                nonEmptyLineCount++;
                jsonLine = line;
            }

            if (nonEmptyLineCount != 1)
            {
                return Fail($"expected exactly one line of stdout, found {nonEmptyLineCount}");
            }

            JsonValue envelope;
            try
            {
                envelope = JsonValue.Parse(jsonLine);
            }
            catch (System.Exception ex)
            {
                return Fail($"stdout was not valid JSON: {ex.Message}");
            }

            if (envelope.Kind != JsonKind.Object) return Fail("envelope root is not a JSON object");
            if (!envelope.TryGet("report", out var report) || report.Kind != JsonKind.Object)
                return Fail("envelope missing object field 'report'");
            if (!envelope.TryGet("detection_map_png_base64", out var pngField) || pngField.Kind != JsonKind.String)
                return Fail("envelope missing string field 'detection_map_png_base64'");

            foreach (var field in MandatoryReportFields)
            {
                if (!report.TryGet(field, out _))
                {
                    return Fail($"report missing mandatory field '{field}'");
                }
            }

            if (!report.TryGet("session_id", out var sessionIdField) || sessionIdField.AsString() != expectedSessionId)
            {
                return Fail("report.session_id does not match the session being analyzed");
            }

            if (!CheckInvariants(report, out var invariantError))
            {
                return Fail(invariantError);
            }

            return new EnvelopeValidationResult
            {
                Valid = true,
                Report = report,
                DetectionMapPngBase64 = pngField.AsString(),
            };
        }

        private static bool CheckInvariants(JsonValue report, out string error)
        {
            report.TryGet("total_trials", out var totalField);
            report.TryGet("detected_trials", out var detectedField);
            report.TryGet("missed_trials", out var missedField);
            report.TryGet("late_trials", out var lateField);
            report.TryGet("invalid_trials", out var invalidField);
            report.TryGet("valid_trials", out var validField);
            report.TryGet("regions", out var regionsField);

            double total = totalField.AsNumber();
            double detected = detectedField.AsNumber();
            double missed = missedField.AsNumber();
            double late = lateField.AsNumber();
            double invalid = invalidField.AsNumber();
            double valid = validField.AsNumber();

            if (total != detected + missed + late + invalid)
            {
                error = "invariant violated: total_trials != detected+missed+late+invalid";
                return false;
            }

            double regionTrialSum = 0;
            foreach (var region in regionsField.AsArray())
            {
                region.TryGet("trials", out var trialsField);
                regionTrialSum += trialsField.AsNumber();
            }

            if (valid != detected + missed + late || valid != regionTrialSum)
            {
                error = "invariant violated: valid_trials != detected+missed+late or != sum(regions.trials)";
                return false;
            }

            error = null;
            return true;
        }

        private static EnvelopeValidationResult Fail(string message) =>
            new EnvelopeValidationResult { Valid = false, ErrorMessage = message };
    }
}
