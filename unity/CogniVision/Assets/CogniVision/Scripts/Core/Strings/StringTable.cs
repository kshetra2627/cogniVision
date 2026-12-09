using System;
using System.Collections.Generic;
using System.Text;
using CogniVision.Core.Json;

namespace CogniVision.Core.Strings
{
    /// <summary>SPEC.md section 23.3 "Dynamic and exported text": text may only be composed
    /// from templates in strings/en.json with named placeholders. Engine-agnostic (takes raw
    /// JSON text, like ConfigLoader), so it is testable without Play mode and works equally
    /// for strings/en.json and the Step 20-partial staging file
    /// (strings/en_pending_orchestrator_merge.json -- see docs/step_reports/step_20_partial.md
    /// for why a staging file exists: strings/en.json is claimed by the orchestrating session
    /// for this parallel build run and must not be edited directly from this branch). A
    /// caller that needs keys from both loads each file into its own StringTable and tries
    /// the staging one as a fallback (see <see cref="Merged"/>) until the orchestrator merges
    /// the staging keys into strings/en.json, at which point the fallback becomes a no-op and
    /// can be deleted.</summary>
    public sealed class StringTable
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

        public static StringTable Parse(string jsonText)
        {
            var root = JsonValue.Parse(jsonText);
            if (!root.TryGet("strings", out var strings) || strings.Kind != JsonKind.Object)
            {
                throw new FormatException("string table JSON has no 'strings' object");
            }

            var table = new StringTable();
            foreach (var kvp in strings.AsObject())
            {
                table._values[kvp.Key] = kvp.Value.AsString();
            }
            return table;
        }

        public bool TryGetRaw(string key, out string value) => _values.TryGetValue(key, out value);

        public string GetRaw(string key)
        {
            if (!_values.TryGetValue(key, out var value))
            {
                throw new KeyNotFoundException($"string table has no key '{key}'");
            }
            return value;
        }

        /// <summary>Renders a key's template, substituting every {name} placeholder from
        /// `values`. Throws if a placeholder in the template has no supplied value (mirrors
        /// analysis/cv_analysis/language_scan.py's render_template exactly).</summary>
        public string Render(string key, IReadOnlyDictionary<string, object> values = null)
        {
            string template = GetRaw(key);
            if (values == null) return template;

            var sb = new StringBuilder();
            int i = 0;
            while (i < template.Length)
            {
                char c = template[i];
                if (c == '{')
                {
                    int close = template.IndexOf('}', i + 1);
                    if (close < 0) throw new FormatException($"key '{key}': unterminated placeholder");
                    string name = template.Substring(i + 1, close - i - 1);
                    if (!values.TryGetValue(name, out var value))
                    {
                        throw new KeyNotFoundException($"key '{key}': template placeholder '{{{name}}}' has no value supplied");
                    }
                    sb.Append(value);
                    i = close + 1;
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
            }
            return sb.ToString();
        }

        /// <summary>Combines a primary table with a fallback table (keys in `primary` win).
        /// Used only during the Step 20-partial/Step 13 transition described above.</summary>
        public static StringTable Merged(StringTable primary, StringTable fallback)
        {
            var merged = new StringTable();
            foreach (var kvp in fallback._values) merged._values[kvp.Key] = kvp.Value;
            foreach (var kvp in primary._values) merged._values[kvp.Key] = kvp.Value;
            return merged;
        }
    }
}
