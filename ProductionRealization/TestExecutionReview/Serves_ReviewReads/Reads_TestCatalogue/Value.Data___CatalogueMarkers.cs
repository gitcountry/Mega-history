//◆ Scope: Carry literal source markers and reported test spans for unambiguous attribution.
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal enum CatalogueMarkerKind { Scope, Source, CostReason, Level }

    internal sealed class CatalogueMarker
    {
        internal CatalogueMarker(CatalogueMarkerKind kind, string value, int firstLine, int lastLine, bool citation = false)
        { Kind = kind; Value = value; FirstLine = firstLine; LastLine = lastLine; Citation = citation; }
        internal CatalogueMarkerKind Kind { get; }
        internal string Value { get; }
        internal int FirstLine { get; }
        internal int LastLine { get; }
        internal bool Citation { get; }
    }

    internal sealed class CatalogueSpan
    {
        internal CatalogueSpan(int firstLine, int lastLine) { FirstLine = firstLine; LastLine = lastLine; }
        internal int FirstLine { get; }
        internal int LastLine { get; }
    }
}
