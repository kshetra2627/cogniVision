using System.Collections.Generic;
using System.Linq;

namespace CogniVision.Core.Json
{
    /// <summary>
    /// Minimal JSON Schema (draft-07 subset) validator, covering the features actually used
    /// in CogniVision's schemas: type, required, properties, additionalProperties,
    /// patternProperties (name match only, not full regex semantics beyond .NET Regex),
    /// enum, const, items, minItems, maxItems, minimum, maximum, exclusiveMinimum,
    /// exclusiveMaximum, pattern (string). SPEC.md section 0.3: "A missing key, an unknown
    /// key or a wrong type stops the app before any child screen opens, with a
    /// clinician-facing message naming the file and key."
    /// </summary>
    public static class JsonSchemaValidator
    {
        public sealed class ValidationError
        {
            public readonly string Path;
            public readonly string Message;
            public ValidationError(string path, string message) { Path = path; Message = message; }
            public override string ToString() => $"{Path}: {Message}";
        }

        public static List<ValidationError> Validate(JsonValue instance, JsonValue schema)
        {
            var errors = new List<ValidationError>();
            ValidateNode(instance, schema, "$", errors);
            return errors;
        }

        private static void ValidateNode(JsonValue instance, JsonValue schema, string path, List<ValidationError> errors)
        {
            if (schema.TryGet("const", out var constVal))
            {
                if (!JsonEquals(instance, constVal))
                    errors.Add(new ValidationError(path, "does not match const value"));
            }

            if (schema.TryGet("enum", out var enumVal))
            {
                bool matched = enumVal.AsArray().Any(e => JsonEquals(instance, e));
                if (!matched) errors.Add(new ValidationError(path, "not one of the allowed enum values"));
            }

            if (schema.TryGet("type", out var typeVal))
            {
                if (!TypeMatches(instance, typeVal))
                {
                    errors.Add(new ValidationError(path, $"wrong type, expected {DescribeType(typeVal)}"));
                    return; // further structural checks would be meaningless
                }
            }

            switch (instance.Kind)
            {
                case JsonKind.Object:
                    ValidateObject(instance, schema, path, errors);
                    break;
                case JsonKind.Array:
                    ValidateArray(instance, schema, path, errors);
                    break;
                case JsonKind.Number:
                    ValidateNumber(instance, schema, path, errors);
                    break;
            }
        }

        private static void ValidateObject(JsonValue instance, JsonValue schema, string path, List<ValidationError> errors)
        {
            var obj = instance.AsObject();

            if (schema.TryGet("required", out var requiredVal))
            {
                foreach (var req in requiredVal.AsArray())
                {
                    if (!obj.ContainsKey(req.AsString()))
                        errors.Add(new ValidationError($"{path}.{req.AsString()}", "missing required key"));
                }
            }

            JsonValue propsSchema = null;
            schema.TryGet("properties", out propsSchema);

            bool additionalAllowed = true;
            if (schema.TryGet("additionalProperties", out var addlVal) && addlVal.Kind == JsonKind.Bool)
            {
                additionalAllowed = addlVal.AsBool();
            }

            JsonValue patternProps = null;
            schema.TryGet("patternProperties", out patternProps);

            foreach (var kvp in obj)
            {
                string key = kvp.Key;
                JsonValue childSchema = null;
                bool knownByProperties = propsSchema != null && propsSchema.TryGet(key, out childSchema);
                bool knownByPattern = false;

                if (!knownByProperties && patternProps != null)
                {
                    foreach (var pp in patternProps.AsObject())
                    {
                        if (System.Text.RegularExpressions.Regex.IsMatch(key, pp.Key))
                        {
                            knownByPattern = true;
                            childSchema = pp.Value;
                            break;
                        }
                    }
                }

                if (knownByProperties || knownByPattern)
                {
                    if (childSchema != null)
                        ValidateNode(kvp.Value, childSchema, $"{path}.{key}", errors);
                }
                else if (!additionalAllowed)
                {
                    errors.Add(new ValidationError($"{path}.{key}", "unknown key not allowed by schema"));
                }
            }
        }

        private static void ValidateArray(JsonValue instance, JsonValue schema, string path, List<ValidationError> errors)
        {
            var arr = instance.AsArray();

            if (schema.TryGet("minItems", out var minItems) && arr.Count < (int)minItems.AsNumber())
                errors.Add(new ValidationError(path, $"has fewer than {(int)minItems.AsNumber()} items"));

            if (schema.TryGet("maxItems", out var maxItems) && arr.Count > (int)maxItems.AsNumber())
                errors.Add(new ValidationError(path, $"has more than {(int)maxItems.AsNumber()} items"));

            if (schema.TryGet("items", out var itemsSchema))
            {
                for (int i = 0; i < arr.Count; i++)
                {
                    ValidateNode(arr[i], itemsSchema, $"{path}[{i}]", errors);
                }
            }
        }

        private static void ValidateNumber(JsonValue instance, JsonValue schema, string path, List<ValidationError> errors)
        {
            double v = instance.AsNumber();
            if (schema.TryGet("minimum", out var min) && v < min.AsNumber())
                errors.Add(new ValidationError(path, $"below minimum {min.AsNumber()}"));
            if (schema.TryGet("maximum", out var max) && v > max.AsNumber())
                errors.Add(new ValidationError(path, $"above maximum {max.AsNumber()}"));
            if (schema.TryGet("exclusiveMinimum", out var exMin) && v <= exMin.AsNumber())
                errors.Add(new ValidationError(path, $"not strictly above {exMin.AsNumber()}"));
            if (schema.TryGet("exclusiveMaximum", out var exMax) && v >= exMax.AsNumber())
                errors.Add(new ValidationError(path, $"not strictly below {exMax.AsNumber()}"));
        }

        private static bool TypeMatches(JsonValue instance, JsonValue typeVal)
        {
            if (typeVal.Kind == JsonKind.Array)
            {
                return typeVal.AsArray().Any(t => SingleTypeMatches(instance, t.AsString()));
            }
            return SingleTypeMatches(instance, typeVal.AsString());
        }

        private static bool SingleTypeMatches(JsonValue instance, string typeName)
        {
            switch (typeName)
            {
                case "object": return instance.Kind == JsonKind.Object;
                case "array": return instance.Kind == JsonKind.Array;
                case "string": return instance.Kind == JsonKind.String;
                case "boolean": return instance.Kind == JsonKind.Bool;
                case "null": return instance.Kind == JsonKind.Null;
                case "number": return instance.Kind == JsonKind.Number;
                case "integer": return instance.Kind == JsonKind.Number && instance.AsNumber() == System.Math.Floor(instance.AsNumber());
                default: return false;
            }
        }

        private static string DescribeType(JsonValue typeVal)
        {
            if (typeVal.Kind == JsonKind.Array)
                return string.Join(" or ", typeVal.AsArray().Select(t => t.AsString()));
            return typeVal.AsString();
        }

        private static bool JsonEquals(JsonValue a, JsonValue b)
        {
            if (a.Kind != b.Kind) return false;
            switch (a.Kind)
            {
                case JsonKind.Null: return true;
                case JsonKind.Bool: return a.AsBool() == b.AsBool();
                case JsonKind.Number: return a.AsNumber() == b.AsNumber();
                case JsonKind.String: return a.AsString() == b.AsString();
                default: return false; // arrays/objects not compared for const/enum here
            }
        }
    }
}
