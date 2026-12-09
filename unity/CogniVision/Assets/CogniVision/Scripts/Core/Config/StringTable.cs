using System;
using System.Text;
using CogniVision.Core.Json;

namespace CogniVision.Core.Config
{
    /// <summary>SPEC.md section 0.3: no hard-coded user-visible text; every patient- and
    /// clinician-facing string comes from `strings/en.json` (loaded and schema-validated the
    /// same way as every other config via ConfigLoader.LoadAndValidate). Supports simple
    /// `{placeholder}` substitution (e.g. "You flew past {count} asteroids.") -- there is no
    /// template engine, just a literal find-and-replace per placeholder, matching the
    /// project's general "no more machinery than the spec needs" style.</summary>
    public static class StringTable
    {
        public static string Get(JsonValue stringsJson, string key)
        {
            var strings = stringsJson.AsObject()["strings"];
            if (!strings.TryGet(key, out var value) || value.Kind != JsonKind.String)
            {
                throw new ArgumentException($"strings/en.json is missing key '{key}'"); // allow-literal: message text, not a tunable value
            }
            return value.AsString();
        }

        public static string Get(JsonValue stringsJson, string key, params (string Placeholder, string Value)[] substitutions)
        {
            var text = new StringBuilder(Get(stringsJson, key));
            foreach (var (placeholder, value) in substitutions)
            {
                text.Replace("{" + placeholder + "}", value);
            }
            return text.ToString();
        }
    }
}
