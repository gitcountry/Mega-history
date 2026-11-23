//◆ Scope: Decode configured literal source markers and the supported native comment fields.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueFiles
    {
        public ImmutableArray<CatalogueMarker> Markers(string text, CatalogueMarkers syntax, bool native)
        { return DecodeMarkers(text, syntax, native); }
        internal static ImmutableArray<CatalogueMarker> DecodeMarkers(string text, CatalogueMarkers syntax, bool native)
        {
            string[] lines = (text ?? "").Split('\n');
            var found = new CatalogueMarker[lines.Length];
            int count = 0;
            bool citation = false;
            bool justification = false;
            bool levelChoice = false;
            for (int at = 0; at < lines.Length; at++)
            {
                string line = lines[at].Trim();
                if (native)
                {
                    if (line.StartsWith("//◆ Scope:", StringComparison.Ordinal))
                    {
                        string value = line.Substring("//◆ Scope:".Length).Trim();
                        int last = at;
                        if (value.Length == 0)
                        {
                            for (int next = at + 1; next < lines.Length; next++)
                            {
                                string field = lines[next].Trim();
                                if (!field.StartsWith("//◆   ", StringComparison.Ordinal)) break;
                                value = value.Length == 0 ? field.Substring(6).Trim() : value + " " + field.Substring(6).Trim();
                                last = next;
                            }
                        }
                        found[count++] = new CatalogueMarker(CatalogueMarkerKind.Scope, value, at + 1, last + 1);
                    }
                    if (line.StartsWith("//◇ ", StringComparison.Ordinal)
                        && !line.StartsWith("//◇   ", StringComparison.Ordinal))
                    {
                        citation = line == "//◇ CiteReliedOnFact:";
                        justification = line == "//◇ JustifyNonobviousChoice:";
                        levelChoice = false;
                    }
                    else if (!line.StartsWith("//◇", StringComparison.Ordinal))
                    { citation = false; justification = false; levelChoice = false; }
                    if (citation && line.StartsWith("//◇   Source:", StringComparison.Ordinal))
                        found[count++] = new CatalogueMarker(CatalogueMarkerKind.Source, line.Substring(13).Trim(), at + 1, at + 1, Citation(line.Substring(13).Trim()));
                    if (justification && line.StartsWith("//◇   Choice:", StringComparison.Ordinal))
                        levelChoice = line.Substring("//◇   Choice:".Length).TrimStart().StartsWith(syntax.CostReason, StringComparison.Ordinal);
                    if (justification && levelChoice && line.StartsWith("//◇   Because:", StringComparison.Ordinal))
                        found[count++] = new CatalogueMarker(CatalogueMarkerKind.CostReason,
                            line.Substring("//◇   Because:".Length).Trim(), at + 1, at + 1);
                }
                else if (line.StartsWith(syntax.Prefix, StringComparison.Ordinal))
                {
                    string value = line.Substring(syntax.Prefix.Length).TrimStart();
                    if (value.StartsWith(syntax.Scope, StringComparison.Ordinal))
                        found[count++] = new CatalogueMarker(CatalogueMarkerKind.Scope, value.Substring(syntax.Scope.Length).Trim(), at + 1, at + 1);
                    else if (value.StartsWith(syntax.Source, StringComparison.Ordinal))
                        found[count++] = new CatalogueMarker(CatalogueMarkerKind.Source, value.Substring(syntax.Source.Length).Trim(), at + 1, at + 1, Citation(value.Substring(syntax.Source.Length).Trim()));
                    else if (value.StartsWith(syntax.CostReason, StringComparison.Ordinal))
                        found[count++] = new CatalogueMarker(CatalogueMarkerKind.CostReason, value.Substring(syntax.CostReason.Length).Trim(), at + 1, at + 1);
                    else if (syntax.Level != null && value.StartsWith(syntax.Level, StringComparison.Ordinal))
                        found[count++] = new CatalogueMarker(CatalogueMarkerKind.Level, value.Substring(syntax.Level.Length).Trim(), at + 1, at + 1);
                }
            }
            var markers = new CatalogueMarker[count];
            for (int at = 0; at < count; at++) markers[at] = found[at];
            return ImmutableArray.Create(markers);
        }

        private static bool Citation(string value)
        {
            int separator = value.LastIndexOf('@');
            if (separator < 1 || separator == value.Length - 1) return false;
            foreach (char character in value) if (char.IsWhiteSpace(character)) return false;
            return true;
        }
    }
}
