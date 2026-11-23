//◆ Scope: Associate declared literal markers and native comment fields using supplied source spans, not code parsing.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal static class SourceMarkers
    {
        internal static ImmutableArray<CatalogueMarker> Unmatched(ImmutableArray<CatalogueMarker> markers,
            ImmutableArray<CatalogueSpan> spans)
        {
            var kept = new bool[markers.Length];
            int count = 0;
            for (int at = 0; at < markers.Length; at++)
            {
                CatalogueMarker marker = markers[at];
                if (marker.Kind == CatalogueMarkerKind.Scope) continue;
                bool matched = false;
                foreach (CatalogueSpan span in spans)
                    if (span.FirstLine > 0 && marker.FirstLine >= span.FirstLine && marker.LastLine <= span.LastLine)
                        matched = true;
                if (!matched && FileAssociation(marker.Kind) && spans.Length == 1 && spans[0].FirstLine <= 0)
                    matched = true;
                if (!matched) { kept[at] = true; count++; }
            }
            var unmatched = new CatalogueMarker[count];
            int next = 0;
            for (int at = 0; at < markers.Length; at++) if (kept[at]) unmatched[next++] = markers[at];
            return ImmutableArray.Create(unmatched);
        }

        internal static CatalogueText Select(ImmutableArray<CatalogueMarker> markers, CatalogueMarkerKind kind,
            string file, CatalogueSpan own, ImmutableArray<CatalogueSpan> spans, bool native = false)
        {
            CatalogueMarker selected = null;
            int count = 0;
            bool exists = false;
            bool positioned = own.FirstLine > 0 && own.LastLine >= own.FirstLine;
            foreach (CatalogueMarker marker in markers)
            {
                if (marker.Kind != kind) continue;
                exists = true;
                bool inside = positioned && marker.FirstLine >= own.FirstLine && marker.LastLine <= own.LastLine;
                if (!inside && !(!native && FileAssociation(kind) && !positioned && spans.Length == 1)) continue;
                selected = marker; count++;
            }
            CatalogueTextOrigin origin = CatalogueTextOrigin.Test;
            if (kind == CatalogueMarkerKind.Scope && count == 0)
            {
                foreach (CatalogueMarker marker in markers)
                {
                    if (marker.Kind != kind) continue;
                    if (native && marker.FirstLine != 1) continue;
                    bool inTest = false;
                    foreach (CatalogueSpan span in spans)
                        if (span.FirstLine > 0 && marker.FirstLine >= span.FirstLine && marker.FirstLine <= span.LastLine)
                            inTest = true;
                    if (inTest) continue;
                    selected = marker; count++;
                }
                origin = CatalogueTextOrigin.File;
            }
            if (count == 0)
            {
                if (kind == CatalogueMarkerKind.Level && !positioned && spans.Length != 1)
                    return new CatalogueText(null, CatalogueTextOrigin.None, CatalogueTextStanding.Unavailable, file, 0, 0);
                bool ambiguous = !native && exists && kind == CatalogueMarkerKind.Source && !positioned && spans.Length > 1;
                return new CatalogueText(null, CatalogueTextOrigin.None,
                    ambiguous ? CatalogueTextStanding.Ambiguous : CatalogueTextStanding.Missing, file, 0, 0);
            }
            if (count > 1) return new CatalogueText(null, origin, CatalogueTextStanding.Ambiguous, file, 0, 0);
            bool valid = selected.Value.Length > 0;
            if (kind == CatalogueMarkerKind.Source)
            {
                valid = selected.Citation;
            }
            return new CatalogueText(selected.Value, origin,
                valid ? CatalogueTextStanding.Present : CatalogueTextStanding.Malformed,
                file, selected.FirstLine, selected.LastLine);
        }

        private static bool FileAssociation(CatalogueMarkerKind kind)
        { return kind == CatalogueMarkerKind.Source || kind == CatalogueMarkerKind.Level; }
    }
}
