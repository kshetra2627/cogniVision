using System.Collections.Generic;
using CogniVision.Core.Json;

namespace CogniVision.Core.Config
{
    /// <summary>SPEC.md section 19.2 rehabilitation-training config. There is no "training"
    /// key in config/assessment_laptop.json (or its JSON Schema) yet -- that file and its
    /// schema are claimed by the orchestrator coordinating three parallel work lines, so this
    /// class only reads the key if present (forward-compatible once it is added) and falls
    /// back to Default() otherwise.
    ///
    /// TODO(orchestrator): assessment_laptop.json needs a top-level "training" key shaped
    /// like Default()'s TrainingConfigJsonShape doc comment below, with its own JSON Schema
    /// entry, so Default() can eventually be deleted.</summary>
    public sealed class TrainingLevelRange
    {
        public readonly double[] SizeRangeDeg;
        public readonly double[] BrightnessRange;
        public readonly int[] ExposureMsRange;

        public TrainingLevelRange(double[] sizeRangeDeg, double[] brightnessRange, int[] exposureMsRange)
        {
            SizeRangeDeg = sizeRangeDeg;
            BrightnessRange = brightnessRange;
            ExposureMsRange = exposureMsRange;
        }
    }

    public sealed class TrainingConfig
    {
        public readonly double ConfirmedRegionMultiplier;
        public readonly double MinRegionWeightFraction;

        /// <summary>Index 0 = level 1 (easiest), index 2 = level 3 (hardest). SPEC 19.2:
        /// "level 1 = easiest/largest/brightest/longest, level 3 = hardest".</summary>
        public readonly TrainingLevelRange[] Levels;

        public TrainingConfig(double confirmedRegionMultiplier, double minRegionWeightFraction, TrainingLevelRange[] levels)
        {
            ConfirmedRegionMultiplier = confirmedRegionMultiplier;
            MinRegionWeightFraction = minRegionWeightFraction;
            Levels = levels;
        }

        public TrainingLevelRange ForLevel(int level) => Levels[level - 1]; // allow-literal: level is 1-based per SPEC 19.2, array is 0-based

        /// <summary>Parses the optional top-level "training" key of an already-parsed
        /// assessment config root. Returns Default() when the key is absent, so every caller
        /// can use TrainingConfig.FromRootOrDefault(root) today and keep working unchanged
        /// once the orchestrator adds the real key.</summary>
        public static TrainingConfig FromRootOrDefault(JsonValue configRoot)
        {
            if (configRoot == null || !configRoot.TryGet("training", out var training))
            {
                return Default();
            }

            double multiplier = GetDouble(training, "confirmed_region_multiplier", DefaultConfirmedRegionMultiplier);
            double minFraction = GetDouble(training, "min_region_weight_fraction", DefaultMinRegionWeightFraction);

            TrainingLevelRange[] levels;
            if (training.TryGet("levels", out var levelsArray) && levelsArray.Kind == JsonKind.Array)
            {
                var list = new List<TrainingLevelRange>();
                foreach (var levelEntry in levelsArray.AsArray())
                {
                    list.Add(new TrainingLevelRange(
                        GetDoubleArray(levelEntry, "size_range_deg", DefaultLevels[list.Count].SizeRangeDeg),
                        GetDoubleArray(levelEntry, "brightness_range", DefaultLevels[list.Count].BrightnessRange),
                        GetIntArray(levelEntry, "exposure_ms_range", DefaultLevels[list.Count].ExposureMsRange)));
                }
                levels = list.ToArray();
            }
            else
            {
                levels = DefaultLevels;
            }

            return new TrainingConfig(multiplier, minFraction, levels);
        }

        private static double GetDouble(JsonValue obj, string key, double fallback) =>
            obj.TryGet(key, out var v) && v.Kind == JsonKind.Number ? v.AsNumber() : fallback;

        private static double[] GetDoubleArray(JsonValue obj, string key, double[] fallback)
        {
            if (!obj.TryGet(key, out var v) || v.Kind != JsonKind.Array) return fallback;
            var arr = v.AsArray();
            var result = new double[arr.Count];
            for (int i = 0; i < arr.Count; i++) result[i] = arr[i].AsNumber();
            return result;
        }

        private static int[] GetIntArray(JsonValue obj, string key, int[] fallback)
        {
            if (!obj.TryGet(key, out var v) || v.Kind != JsonKind.Array) return fallback;
            var arr = v.AsArray();
            var result = new int[arr.Count];
            for (int i = 0; i < arr.Count; i++) result[i] = (int)arr[i].AsNumber();
            return result;
        }

        // SPEC 19.2 gives explicit numeric defaults for these two: "default 1.5" / "default 0.05".
        private const double DefaultConfirmedRegionMultiplier = 1.5; // allow-literal: SPEC 19.2 exact stated default
        private const double DefaultMinRegionWeightFraction = 0.05; // allow-literal: SPEC 19.2 exact stated default

        /// <summary>PROVISIONAL - needs mentor review (see docs/DECISIONS.md): SPEC 19.2 does
        /// not pin numeric size/brightness/exposure ranges per level, only the ordering rule
        /// (1 easiest .. 3 hardest). Level 2 is set equal to the main assessment's own
        /// size_range_deg/brightness_range/exposure_ms_range (assessment_laptop.json today:
        /// [0.3,1.0] / [0.3,1.0] / [500,1500]ms) so the "middle" training difficulty matches
        /// assessment difficulty; level 1 widens/brightens/lengthens from there, level 3
        /// narrows/dims/shortens from there. These are placeholders only, pending the
        /// orchestrator adding a real "training" key to assessment_laptop.json.</summary>
        private static readonly TrainingLevelRange[] DefaultLevels =
        {
            new TrainingLevelRange(
                new[] { 0.6, 1.6 }, // allow-literal: PROVISIONAL training default, see DECISIONS.md
                new[] { 0.6, 1.0 }, // allow-literal: PROVISIONAL training default, see DECISIONS.md
                new[] { 1000, 2000 }), // allow-literal: PROVISIONAL training default, see DECISIONS.md
            new TrainingLevelRange(
                new[] { 0.3, 1.0 }, // allow-literal: PROVISIONAL training default, see DECISIONS.md (== main assessment range)
                new[] { 0.3, 1.0 }, // allow-literal: PROVISIONAL training default, see DECISIONS.md (== main assessment range)
                new[] { 500, 1500 }), // allow-literal: PROVISIONAL training default, see DECISIONS.md (== main assessment range)
            new TrainingLevelRange(
                new[] { 0.15, 0.45 }, // allow-literal: PROVISIONAL training default, see DECISIONS.md
                new[] { 0.15, 0.45 }, // allow-literal: PROVISIONAL training default, see DECISIONS.md
                new[] { 300, 700 }), // allow-literal: PROVISIONAL training default, see DECISIONS.md
        };

        public static TrainingConfig Default() =>
            new TrainingConfig(DefaultConfirmedRegionMultiplier, DefaultMinRegionWeightFraction, DefaultLevels);
    }
}
