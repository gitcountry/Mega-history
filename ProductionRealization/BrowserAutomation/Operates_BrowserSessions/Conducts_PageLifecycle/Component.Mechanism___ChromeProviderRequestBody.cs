//◆ Scope: Decode a request body once within its bound, name its operation and compare its declared fields.
using System;
using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Microsoft.Playwright;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed partial class ChromeProvider
    {
        private const int MaximumRequestBodyBytes = 256 * 1024;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        //◆ Invariant:    The one request-body decode: a body that is absent, over MaximumRequestBodyBytes or not
        //◆               strict UTF-8 throughout gives null. Any BOM stays in the text; each reading decides on it.
        //◇ CiteReliedOnFact:
        //◇   Source:     The raw 0xFF twin in ResponseProfileBrowserUnitTest on the pinned System.Text.Json.
        //◇   Fact:       Parsing bytes accepts malformed UTF-8 inside a string value it never decodes.
        private static string DecodeRequestBody(byte[] bytes)
        {
            if (bytes == null || bytes.Length > MaximumRequestBodyBytes) return null;
            try { return StrictUtf8.GetString(bytes); }
            catch (DecoderFallbackException) { return null; }
        }

        private static string RequestOperation(byte[] bytes)
        { return RequestOperation(DecodeRequestBody(bytes)); }

        //◆ Invariant:    Only decoded text forming a JSON object with exactly one top-level string operationName
        //◆               names an operation. Any other text, including absent, BOM-led, non-JSON, batched, null,
        //◆               duplicated or nested names, names none.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the one top-level name; never parse the query document or its variables.
        //◇   Because:    The rule distinguishes operations sharing one address. A query parser would add a second
        //◇               reading of the document that no consumer needs.
        private static string RequestOperation(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                using (JsonDocument document = JsonDocument.Parse(text))
                {
                    if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
                    string name = null;
                    int names = 0;
                    foreach (JsonProperty property in document.RootElement.EnumerateObject())
                        if (property.NameEquals("operationName") && ++names == 1
                            && property.Value.ValueKind == JsonValueKind.String)
                            name = property.Value.GetString();
                    return names == 1 ? name : null;
                }
            }
            catch (JsonException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        private sealed partial class SdkPage
        {
            //◆ Invariant:    A watch's body declaration is usable only with one expected value per path, distinct
            //◆               member paths within their bounds, and each value one unambiguous JSON value within its
            //◆               bound. Anything else refuses the watch before the click.
            private static bool UsableBody(ProviderRequestWatch watch)
            {
                if (watch.BodyFields.Length != watch.BodyLiterals.Length
                    || !ExpectedRequest.WellFormedBodyFields(watch.BodyFields)) return false;
                foreach (string literal in watch.BodyLiterals)
                {
                    if (!ExpectedRequest.BodyLiteral(literal)) return false;
                    using (JsonDocument expected = ReadUnambiguous(literal))
                        if (expected == null) return false;
                }
                return true;
            }

            //◆ Invariant:    The watched request's SDK buffer passes the one request-body decode; an absent request
            //◆               or a buffer the SDK cannot give reads as null.
            private static string ReadWatchedBody(IRequest watched)
            {
                byte[] bytes;
                try { bytes = watched?.PostDataBuffer; }
                catch (Exception) { bytes = null; }
                return DecodeRequestBody(bytes);
            }

            //◆ Invariant:    One leading BOM is skipped; the rest must be one unambiguous JSON value within the
            //◆               answer depth bound, as for an answer body, or the comparison body is null.
            private static JsonDocument ComparisonBody(string text)
            {
                if (text == null) return null;
                return ReadUnambiguous(text.Length != 0 && text[0] == '\uFEFF' ? text.Substring(1) : text);
            }

            //◆ BoundInference:
            //◆   From:       The comparison body of the one attributed match of a window that reached its close
            //◆               point, or null when it could not be read.
            //◆   Warrants:   One observation per declared path, in order. A null body, from an absent body, one over
            //◆               MaximumRequestBodyBytes, or one that is not strict UTF-8 forming one unambiguous JSON
            //◆               value, leaves every path Unavailable. Otherwise a path whose members are not all present
            //◆               through objects is Missing, and a present member is Equal or Differs by JsonEqual. No
            //◆               value leaves here.
            private static ImmutableArray<BodyFieldObservation> CompareBody(JsonDocument body, ProviderRequestWatch watch)
            {
                var seen = new BodyFieldObservation[watch.BodyFields.Length];
                for (int at = 0; at < seen.Length; at++)
                {
                    if (body == null) { seen[at] = BodyFieldObservation.Unavailable; continue; }
                    using (JsonDocument expected = ReadUnambiguous(watch.BodyLiterals[at]))
                    {
                        JsonElement member;
                        seen[at] = expected == null ? BodyFieldObservation.Unavailable
                            : !Member(body.RootElement, watch.BodyFields[at], out member)
                                ? BodyFieldObservation.Missing
                            : JsonEqual(member, expected.RootElement) ? BodyFieldObservation.Equal
                            : BodyFieldObservation.Differs;
                    }
                }
                return ImmutableArray.Create(seen);
            }

            private static JsonDocument ReadUnambiguous(string text)
            {
                JsonDocument document = null;
                try
                {
                    document = JsonDocument.Parse(text, AnswerJsonBounds);
                    if (UnambiguousJson(document.RootElement)) return document;
                }
                catch (JsonException) { }
                catch (InvalidOperationException) { }
                document?.Dispose();
                return null;
            }

            //◆ Invariant:    Each dot-separated segment names one member of an object, ordinally; anything else is
            //◆               Missing.
            private static bool Member(JsonElement node, string path, out JsonElement member)
            {
                member = node;
                foreach (string segment in path.Split('.'))
                    if (member.ValueKind != JsonValueKind.Object || !member.TryGetProperty(segment, out member))
                        return false;
                return true;
            }

            //◆ Invariant:    Equal kinds, and: strings by ordinal value; numbers by their exact JSON text; arrays by
            //◆               length and each element in order; objects by the same member names, in any order, each
            //◆               with an equal value. Both sides are unambiguous, so names are distinct.
            private static bool JsonEqual(JsonElement seen, JsonElement expected)
            {
                if (seen.ValueKind != expected.ValueKind) return false;
                switch (seen.ValueKind)
                {
                    case JsonValueKind.String:
                        return string.Equals(seen.GetString(), expected.GetString(), StringComparison.Ordinal);
                    case JsonValueKind.Number:
                        return string.Equals(seen.GetRawText(), expected.GetRawText(), StringComparison.Ordinal);
                    case JsonValueKind.Array:
                        if (seen.GetArrayLength() != expected.GetArrayLength()) return false;
                        using (JsonElement.ArrayEnumerator left = seen.EnumerateArray())
                        using (JsonElement.ArrayEnumerator right = expected.EnumerateArray())
                            while (left.MoveNext() && right.MoveNext())
                                if (!JsonEqual(left.Current, right.Current)) return false;
                        return true;
                    case JsonValueKind.Object:
                        int count = 0;
                        foreach (JsonProperty property in expected.EnumerateObject())
                        {
                            count++;
                            JsonElement other;
                            if (!seen.TryGetProperty(property.Name, out other) || !JsonEqual(other, property.Value))
                                return false;
                        }
                        foreach (JsonProperty property in seen.EnumerateObject()) count--;
                        return count == 0;
                    default:
                        return true;
                }
            }
        }
    }
}
