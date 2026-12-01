//◆ Scope: Compare the declared member paths of the one attributed request's JSON body with their expected values.
using System;
using System.Collections.Immutable;
using System.Text.Json;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Microsoft.Playwright;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed partial class ChromeProvider
    {
        private sealed partial class SdkPage
        {
            private const int MaximumRequestBodyBytes = 256 * 1024;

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
                    using (JsonDocument expected = ReadLiteral(literal))
                        if (expected == null) return false;
                }
                return true;
            }

            //◆ BoundInference:
            //◆   From:       The one attributed match of a window that reached its close point, or null when that
            //◆               match could not be read.
            //◆   Warrants:   One observation per declared path, in order. A body that is absent, over
            //◆               MaximumRequestBodyBytes, or not one unambiguous UTF-8 JSON value leaves every path
            //◆               Unavailable. Otherwise a path whose members are not all present through objects is
            //◆               Missing, and a present member is Equal or Differs by JsonEqual. No value leaves here.
            private static ImmutableArray<BodyFieldObservation> CompareBody(IRequest watched, ProviderRequestWatch watch)
            {
                var seen = new BodyFieldObservation[watch.BodyFields.Length];
                byte[] bytes;
                try { bytes = watched?.PostDataBuffer; }
                catch (Exception) { bytes = null; }
                using (JsonDocument body = bytes == null || bytes.Length > MaximumRequestBodyBytes ? null
                    : ReadAnswerJson(bytes, out _))
                {
                    for (int at = 0; at < seen.Length; at++)
                    {
                        if (body == null) { seen[at] = BodyFieldObservation.Unavailable; continue; }
                        using (JsonDocument expected = ReadLiteral(watch.BodyLiterals[at]))
                        {
                            JsonElement member;
                            seen[at] = expected == null ? BodyFieldObservation.Unavailable
                                : !Member(body.RootElement, watch.BodyFields[at], out member)
                                    ? BodyFieldObservation.Missing
                                : JsonEqual(member, expected.RootElement) ? BodyFieldObservation.Equal
                                : BodyFieldObservation.Differs;
                        }
                    }
                }
                return ImmutableArray.Create(seen);
            }

            private static JsonDocument ReadLiteral(string literal)
            {
                JsonDocument document = null;
                try
                {
                    document = JsonDocument.Parse(literal, AnswerJsonBounds);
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
