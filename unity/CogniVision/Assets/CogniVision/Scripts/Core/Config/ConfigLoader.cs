using System;
using CogniVision.Core.Json;

namespace CogniVision.Core.Config
{
    /// <summary>
    /// SPEC.md section 0.3 "Startup validation": every config, catalog, profile, design-
    /// token file and string table is validated against its JSON Schema. A missing key, an
    /// unknown key or a wrong type stops the app before any child screen opens, with a
    /// clinician-facing message naming the file and key.
    /// </summary>
    public class ConfigValidationException : Exception
    {
        public readonly string FileName;
        public readonly string KeyPath;

        public ConfigValidationException(string fileName, string keyPath, string detail)
            : base(BuildMessage(fileName, keyPath, detail))
        {
            FileName = fileName;
            KeyPath = keyPath;
        }

        private static string BuildMessage(string fileName, string keyPath, string detail)
        {
            return keyPath == null
                ? $"{fileName}: {detail}"
                : $"{fileName}: {keyPath}: {detail}";
        }
    }

    /// <summary>
    /// Engine-agnostic: takes raw file text (the engine-aware caller is responsible for
    /// reading from StreamingAssets or wherever the file actually lives), so this is
    /// testable without Play mode.
    /// </summary>
    public static class ConfigLoader
    {
        public static JsonValue LoadAndValidate(string configFileName, string configJsonText, string schemaJsonText)
        {
            JsonValue instance;
            try
            {
                instance = JsonValue.Parse(configJsonText);
            }
            catch (Exception e)
            {
                throw new ConfigValidationException(configFileName, null, $"invalid JSON: {e.Message}");
            }

            JsonValue schema;
            try
            {
                schema = JsonValue.Parse(schemaJsonText);
            }
            catch (Exception e)
            {
                throw new ConfigValidationException(configFileName, null, $"invalid schema JSON: {e.Message}");
            }

            var errors = JsonSchemaValidator.Validate(instance, schema);
            if (errors.Count > 0)
            {
                var first = errors[0];
                throw new ConfigValidationException(configFileName, first.Path, first.Message);
            }

            return instance;
        }
    }
}
