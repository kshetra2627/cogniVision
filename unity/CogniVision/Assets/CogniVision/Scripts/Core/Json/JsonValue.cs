using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CogniVision.Core.Json
{
    public enum JsonKind { Null, Bool, Number, String, Array, Object }

    /// <summary>
    /// Minimal generic JSON value model + parser (Core is engine-free and no third-party
    /// JSON package is referenced, so config/schema files are parsed with this rather than
    /// a typed deserializer -- needed because JsonSchemaValidator must walk an arbitrary
    /// schema tree, not a fixed set of classes). Supports the full JSON grammar.
    /// </summary>
    public sealed class JsonValue
    {
        public JsonKind Kind { get; }
        private readonly bool _boolValue;
        private readonly double _numberValue;
        private readonly string _stringValue;
        private readonly List<JsonValue> _arrayValue;
        private readonly Dictionary<string, JsonValue> _objectValue;

        public static readonly JsonValue Null = new JsonValue();

        private JsonValue() { Kind = JsonKind.Null; }
        private JsonValue(bool b) { Kind = JsonKind.Bool; _boolValue = b; }
        private JsonValue(double n) { Kind = JsonKind.Number; _numberValue = n; }
        private JsonValue(string s) { Kind = JsonKind.String; _stringValue = s; }
        private JsonValue(List<JsonValue> a) { Kind = JsonKind.Array; _arrayValue = a; }
        private JsonValue(Dictionary<string, JsonValue> o) { Kind = JsonKind.Object; _objectValue = o; }

        public static JsonValue Of(bool b) => new JsonValue(b);
        public static JsonValue Of(double n) => new JsonValue(n);
        public static JsonValue Of(string s) => s == null ? Null : new JsonValue(s);
        public static JsonValue OfArray(List<JsonValue> a) => new JsonValue(a);
        public static JsonValue OfObject(Dictionary<string, JsonValue> o) => new JsonValue(o);

        public bool AsBool() => _boolValue;
        public double AsNumber() => _numberValue;
        public string AsString() => _stringValue;
        public IReadOnlyList<JsonValue> AsArray() => _arrayValue;
        public IReadOnlyDictionary<string, JsonValue> AsObject() => _objectValue;

        public bool TryGet(string key, out JsonValue value)
        {
            if (Kind == JsonKind.Object && _objectValue.TryGetValue(key, out value)) return true;
            value = null;
            return false;
        }

        public static JsonValue Parse(string text)
        {
            int pos = 0;
            var value = ParseValue(text, ref pos);
            SkipWhitespace(text, ref pos);
            if (pos != text.Length) throw new FormatException($"Unexpected trailing content at position {pos}");
            return value;
        }

        private static void SkipWhitespace(string s, ref int pos)
        {
            while (pos < s.Length && char.IsWhiteSpace(s[pos])) pos++;
        }

        private static JsonValue ParseValue(string s, ref int pos)
        {
            SkipWhitespace(s, ref pos);
            if (pos >= s.Length) throw new FormatException("Unexpected end of JSON");
            char c = s[pos];
            switch (c)
            {
                case '{': return ParseObject(s, ref pos);
                case '[': return ParseArray(s, ref pos);
                case '"': return Of(ParseString(s, ref pos));
                case 't':
                    Expect(s, ref pos, "true"); return Of(true);
                case 'f':
                    Expect(s, ref pos, "false"); return Of(false);
                case 'n':
                    Expect(s, ref pos, "null"); return Null;
                default:
                    return Of(ParseNumber(s, ref pos));
            }
        }

        private static void Expect(string s, ref int pos, string literal)
        {
            if (pos + literal.Length > s.Length || s.Substring(pos, literal.Length) != literal)
                throw new FormatException($"Expected '{literal}' at position {pos}");
            pos += literal.Length;
        }

        private static JsonValue ParseObject(string s, ref int pos)
        {
            pos++; // '{'
            var dict = new Dictionary<string, JsonValue>();
            SkipWhitespace(s, ref pos);
            if (pos < s.Length && s[pos] == '}') { pos++; return OfObject(dict); }
            while (true)
            {
                SkipWhitespace(s, ref pos);
                string key = ParseString(s, ref pos);
                SkipWhitespace(s, ref pos);
                if (s[pos] != ':') throw new FormatException($"Expected ':' at position {pos}");
                pos++;
                var val = ParseValue(s, ref pos);
                dict[key] = val;
                SkipWhitespace(s, ref pos);
                if (pos >= s.Length) throw new FormatException("Unexpected end of JSON object");
                if (s[pos] == ',') { pos++; continue; }
                if (s[pos] == '}') { pos++; break; }
                throw new FormatException($"Expected ',' or '}}' at position {pos}");
            }
            return OfObject(dict);
        }

        private static JsonValue ParseArray(string s, ref int pos)
        {
            pos++; // '['
            var list = new List<JsonValue>();
            SkipWhitespace(s, ref pos);
            if (pos < s.Length && s[pos] == ']') { pos++; return OfArray(list); }
            while (true)
            {
                var val = ParseValue(s, ref pos);
                list.Add(val);
                SkipWhitespace(s, ref pos);
                if (pos >= s.Length) throw new FormatException("Unexpected end of JSON array");
                if (s[pos] == ',') { pos++; continue; }
                if (s[pos] == ']') { pos++; break; }
                throw new FormatException($"Expected ',' or ']' at position {pos}");
            }
            return OfArray(list);
        }

        private static string ParseString(string s, ref int pos)
        {
            if (s[pos] != '"') throw new FormatException($"Expected '\"' at position {pos}");
            pos++;
            var sb = new StringBuilder();
            while (true)
            {
                if (pos >= s.Length) throw new FormatException("Unterminated string");
                char c = s[pos++];
                if (c == '"') break;
                if (c == '\\')
                {
                    char esc = s[pos++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            string hex = s.Substring(pos, 4); // allow-literal: JSON spec \uXXXX is always 4 hex digits
                            pos += 4; // allow-literal: JSON spec \uXXXX is always 4 hex digits
                            sb.Append((char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            break;
                        default:
                            throw new FormatException($"Invalid escape '\\{esc}'");
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public string Serialize(bool pretty = false)
        {
            var sb = new StringBuilder();
            WriteTo(sb, pretty, 0);
            return sb.ToString();
        }

        private void WriteTo(StringBuilder sb, bool pretty, int indent)
        {
            switch (Kind)
            {
                case JsonKind.Null:
                    sb.Append("null");
                    break;
                case JsonKind.Bool:
                    sb.Append(_boolValue ? "true" : "false");
                    break;
                case JsonKind.Number:
                    sb.Append(_numberValue.ToString("R", CultureInfo.InvariantCulture));
                    break;
                case JsonKind.String:
                    WriteString(sb, _stringValue);
                    break;
                case JsonKind.Array:
                    WriteArray(sb, pretty, indent);
                    break;
                case JsonKind.Object:
                    WriteObject(sb, pretty, indent);
                    break;
            }
        }

        private void WriteArray(StringBuilder sb, bool pretty, int indent)
        {
            if (_arrayValue.Count == 0) { sb.Append("[]"); return; }
            sb.Append('[');
            for (int i = 0; i < _arrayValue.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (pretty) { sb.Append('\n'); sb.Append(' ', (indent + 1) * 2); }
                _arrayValue[i].WriteTo(sb, pretty, indent + 1);
            }
            if (pretty) { sb.Append('\n'); sb.Append(' ', indent * 2); }
            sb.Append(']');
        }

        private void WriteObject(StringBuilder sb, bool pretty, int indent)
        {
            if (_objectValue.Count == 0) { sb.Append("{}"); return; }
            sb.Append('{');
            bool first = true;
            foreach (var kvp in _objectValue)
            {
                if (!first) sb.Append(',');
                first = false;
                if (pretty) { sb.Append('\n'); sb.Append(' ', (indent + 1) * 2); }
                WriteString(sb, kvp.Key);
                sb.Append(':');
                if (pretty) sb.Append(' ');
                kvp.Value.WriteTo(sb, pretty, indent + 1);
            }
            if (pretty) { sb.Append('\n'); sb.Append(' ', indent * 2); }
            sb.Append('}');
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }

        private static double ParseNumber(string s, ref int pos)
        {
            int start = pos;
            if (pos < s.Length && (s[pos] == '-' || s[pos] == '+')) pos++;
            while (pos < s.Length && (char.IsDigit(s[pos]) || s[pos] == '.' || s[pos] == 'e' || s[pos] == 'E' || s[pos] == '+' || s[pos] == '-')) pos++;
            string numStr = s.Substring(start, pos - start);
            return double.Parse(numStr, CultureInfo.InvariantCulture);
        }
    }
}
