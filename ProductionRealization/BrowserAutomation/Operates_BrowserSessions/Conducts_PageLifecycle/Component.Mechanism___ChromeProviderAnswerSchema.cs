//◆ Scope: Evaluate one admitted offline JSON Schema against the exact page's privately held answer.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed partial class ChromeProvider
    {
        private sealed partial class SdkPage
        {
            private const string SchemaDialect = "https://json-schema.org/draft/2020-12/schema";
            private const int MaximumJsonDepth = 24;
            private static readonly JsonDocumentOptions AnswerJsonBounds = new JsonDocumentOptions { MaxDepth = MaximumJsonDepth };
            private static readonly UTF8Encoding AnswerUtf8 = new UTF8Encoding(false, true);

            private static AnswerSchemaVerdict EvaluateAnswer(ServerAnswer answer, AnswerSchemaCapture capture)
            {
                if (capture.Bytes.IsDefault) return new AnswerSchemaVerdict(AnswerSchemaStatus.ContractUnavailable, null);
                using (JsonDocument schema = ReadAnswerJson(capture.Bytes.ToArray(), out _))
                {
                    if (schema == null || !SchemaNode(schema.RootElement, root: true))
                        return new AnswerSchemaVerdict(AnswerSchemaStatus.InvalidContract, capture.Sha256);
                    if (answer.BodyOverBound) return new AnswerSchemaVerdict(AnswerSchemaStatus.BodyTooLarge, capture.Sha256);
                    if (answer.Body == null) return new AnswerSchemaVerdict(AnswerSchemaStatus.BodyUnavailable, capture.Sha256);

                    using (JsonDocument body = ReadAnswerJson(answer.Body, out bool tooDeep))
                    {
                        if (tooDeep) return new AnswerSchemaVerdict(AnswerSchemaStatus.EvaluationUnavailable, capture.Sha256);
                        if (body == null) return new AnswerSchemaVerdict(AnswerSchemaStatus.InvalidJson, capture.Sha256);
                        if (!ExactComparisons(schema.RootElement, body.RootElement))
                            return new AnswerSchemaVerdict(AnswerSchemaStatus.EvaluationUnavailable, capture.Sha256);

                        string text = schema.RootElement.GetRawText();
                        if (!schema.RootElement.TryGetProperty("$schema", out _))
                            text = text.Insert(1, "\"$schema\":\"" + SchemaDialect + "\",");
                        JsonSchema contract = JsonSchema.FromText(text);
                        var options = new EvaluationOptions { OutputFormat = OutputFormat.List };
                        options.SchemaRegistry.Fetch = _ => throw new InvalidOperationException("Answer schema lookup is disabled.");
                        JsonNode instance = JsonNode.Parse(body.RootElement.GetRawText(), documentOptions: AnswerJsonBounds);
                        EvaluationResults result = contract.Evaluate(instance, options);
                        AnswerSchemaViolation violations = result.IsValid ? AnswerSchemaViolation.None : Violations(result);
                        if (!result.IsValid && violations == AnswerSchemaViolation.None)
                            violations = AnswerSchemaViolation.Other;
                        return new AnswerSchemaVerdict(AnswerSchemaStatus.Evaluated, capture.Sha256, violations);
                    }
                }
            }

            private static JsonDocument ReadAnswerJson(byte[] bytes, out bool tooDeep)
            {
                tooDeep = false;
                int offset = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
                JsonDocument document = null;
                try
                {
                    document = JsonDocument.Parse(AnswerUtf8.GetString(bytes, offset, bytes.Length - offset), AnswerJsonBounds);
                    if (UnambiguousJson(document.RootElement)) return document;
                }
                catch (JsonException) { tooDeep = DepthExceeded(bytes, offset); }
                catch (DecoderFallbackException) { }
                catch (InvalidOperationException) { }
                document?.Dispose();
                return null;
            }

            private static bool DepthExceeded(byte[] bytes, int offset)
            {
                var reader = new Utf8JsonReader(bytes.AsSpan(offset),
                    new JsonReaderOptions { MaxDepth = MaximumJsonDepth + 1 });
                try
                {
                    while (reader.Read())
                        if (reader.CurrentDepth >= MaximumJsonDepth
                            && (reader.TokenType == JsonTokenType.StartObject || reader.TokenType == JsonTokenType.StartArray))
                            return true;
                }
                catch (JsonException) { }
                return false;
            }

            private static bool UnambiguousJson(JsonElement node)
            {
                switch (node.ValueKind)
                {
                    case JsonValueKind.Object:
                        var names = new HashSet<string>(StringComparer.Ordinal);
                        foreach (JsonProperty property in node.EnumerateObject())
                            if (!names.Add(property.Name) || !UnambiguousJson(property.Value)) return false;
                        break;
                    case JsonValueKind.Array:
                        foreach (JsonElement child in node.EnumerateArray())
                            if (!UnambiguousJson(child)) return false;
                        break;
                    case JsonValueKind.String:
                        node.GetString();
                        break;
                }
                return true;
            }

            //◆ Invariant: Only the numeric values the evaluator compares need its exact decimal representation.
            private static bool ExactComparisons(JsonElement schema, JsonElement instance)
            {
                if (instance.ValueKind == JsonValueKind.Number
                    && (SchemaType(schema.GetProperty("type"), false) == "integer" || NumericEnum(schema)))
                    return ExactNumber(instance.GetRawText());
                if (instance.ValueKind == JsonValueKind.Object && schema.TryGetProperty("properties", out JsonElement fields))
                {
                    foreach (JsonProperty field in fields.EnumerateObject())
                        if (instance.TryGetProperty(field.Name, out JsonElement value)
                            && !ExactComparisons(field.Value, value)) return false;
                }
                else if (instance.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out JsonElement items))
                {
                    foreach (JsonElement value in instance.EnumerateArray())
                        if (!ExactComparisons(items, value)) return false;
                }
                return true;
            }

            private static bool NumericEnum(JsonElement schema)
            {
                if (schema.TryGetProperty("enum", out JsonElement allowed))
                    foreach (JsonElement value in allowed.EnumerateArray())
                        if (value.ValueKind == JsonValueKind.Number) return true;
                return false;
            }

            //◆ Invariant: The reduced coefficient has at most 28 digits and a representable decimal scale.
            private static bool ExactNumber(string text)
            {
                int digits = 0, trailingZeroes = 0, fractionDigits = 0, exponent = 0;
                bool fraction = false;
                for (int at = text[0] == '-' ? 1 : 0; at < text.Length; at++)
                {
                    char c = text[at];
                    if (c == 'e' || c == 'E')
                    {
                        if (!int.TryParse(text.Substring(at + 1), NumberStyles.AllowLeadingSign,
                            CultureInfo.InvariantCulture, out exponent)) return false;
                        break;
                    }
                    if (c == '.') { fraction = true; continue; }
                    if (fraction) fractionDigits++;
                    if (digits == 0 && c == '0') continue;
                    digits++;
                    trailingZeroes = c == '0' ? trailingZeroes + 1 : 0;
                }
                if (digits == 0) return true;
                long scale = (long)fractionDigits - exponent - trailingZeroes;
                return scale <= 28 && digits - trailingZeroes + Math.Max(-scale, 0) <= 28;
            }

            private static bool SchemaNode(JsonElement node, bool root = false)
            {
                if (node.ValueKind != JsonValueKind.Object
                    || !node.TryGetProperty("type", out JsonElement declared)) return false;
                string type = SchemaType(declared, root);
                if (type == null) return false;
                foreach (JsonProperty keyword in node.EnumerateObject())
                {
                    JsonElement value = keyword.Value;
                    switch (keyword.Name)
                    {
                        case "type": break;
                        case "$schema":
                            if (!root || value.ValueKind != JsonValueKind.String || value.GetString() != SchemaDialect) return false;
                            break;
                        case "properties":
                            if (type != "object" || value.ValueKind != JsonValueKind.Object) return false;
                            foreach (JsonProperty property in value.EnumerateObject())
                                if (!SchemaNode(property.Value)) return false;
                            break;
                        case "required":
                            if (type != "object" || !RequiredNames(node, value)) return false;
                            break;
                        case "additionalProperties":
                            if (type != "object" || (value.ValueKind != JsonValueKind.True && value.ValueKind != JsonValueKind.False))
                                return false;
                            break;
                        case "items":
                            if (type != "array" || !SchemaNode(value)) return false;
                            break;
                        case "enum":
                            if (type == "object" || type == "array" || value.ValueKind != JsonValueKind.Array
                                || value.GetArrayLength() == 0 || value.GetArrayLength() > 128) return false;
                            foreach (JsonElement item in value.EnumerateArray())
                                if (item.ValueKind == JsonValueKind.Object || item.ValueKind == JsonValueKind.Array
                                    || item.ValueKind == JsonValueKind.Number && !ExactNumber(item.GetRawText())) return false;
                            break;
                        default: return false;
                    }
                }
                return true;
            }

            private static string SchemaType(JsonElement declared, bool root)
            {
                if (root) return declared.ValueKind == JsonValueKind.String && declared.GetString() == "object"
                    ? "object" : null;
                if (declared.ValueKind == JsonValueKind.String)
                {
                    string type = declared.GetString();
                    return type == "null" ? type : NonNullType(type);
                }
                if (declared.ValueKind != JsonValueKind.Array || declared.GetArrayLength() != 2
                    || declared[0].ValueKind != JsonValueKind.String || declared[1].ValueKind != JsonValueKind.String)
                    return null;
                string first = declared[0].GetString(), second = declared[1].GetString();
                return first == "null" ? NonNullType(second) : second == "null" ? NonNullType(first) : null;
            }

            private static string NonNullType(string type)
            {
                switch (type)
                {
                    case "object": case "array": case "string": case "integer": case "number": case "boolean": return type;
                    default: return null;
                }
            }

            private static bool RequiredNames(JsonElement node, JsonElement value)
            {
                if (value.ValueKind != JsonValueKind.Array || !node.TryGetProperty("properties", out JsonElement properties)
                    || properties.ValueKind != JsonValueKind.Object) return false;
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (JsonElement name in value.EnumerateArray())
                    if (name.ValueKind != JsonValueKind.String || !names.Add(name.GetString())
                        || !properties.TryGetProperty(name.GetString(), out _)) return false;
                return true;
            }

            private static AnswerSchemaViolation Violations(EvaluationResults result)
            {
                AnswerSchemaViolation violations = AnswerSchemaViolation.None;
                for (int at = 0; at < result.EvaluationPath.Count; at++)
                {
                    string segment = result.EvaluationPath[at];
                    if (segment == "additionalProperties") violations |= AnswerSchemaViolation.Additional;
                    if (segment == "properties") at++;
                }
                if (result.Errors != null)
                {
                    foreach (string key in result.Errors.Keys)
                    {
                        switch (key)
                        {
                            case "required": violations |= AnswerSchemaViolation.Required; break;
                            case "type": violations |= AnswerSchemaViolation.Type; break;
                            case "enum": violations |= AnswerSchemaViolation.Enum; break;
                        }
                    }
                }
                foreach (EvaluationResults child in result.Details)
                    if (!child.IsValid)
                    {
                        violations |= Violations(child);
                    }
                return violations;
            }
        }
    }
}
