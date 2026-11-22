//◆ Scope: Read bounded catalogue files and directories with explicit path admission and native retirement.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal interface ICatalogueInputs
    {
        CataloguePath Resolve(string root, string path, bool contained);
        CatalogueFile Read(string path, string admittedRoot, long maximumBytes,
            MonotonicCut cut, CancellationToken cancellation);
        CatalogueDirectory Enumerate(string path, int maximumEntries, MonotonicCut cut, CancellationToken cancellation);
        CatalogueConfigurationAnswer Configuration(string text, string homesFile);
        CatalogueParsedReport Report(string text, CatalogueReportKind kind, bool results, int maximumTests);
        ImmutableArray<CatalogueMarker> Markers(string text, CatalogueMarkers syntax, bool native);
        CataloguePage Page(string name, string text, string legacyProperties, CatalogueMarkers markers);
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal sealed class CataloguePath
    {
        internal CataloguePath(string path, string reason) { Path = path; Reason = reason; }
        internal string Path { get; }
        internal string Reason { get; }
    }

    internal sealed class CatalogueFile
    {
        internal CatalogueFile(CatalogueReadStatus status, string path, string text, long length,
            string sha256, string reason)
        { Status = status; Path = path; Text = text; Length = length; Sha256 = sha256; Reason = reason; }
        internal CatalogueReadStatus Status { get; }
        internal string Path { get; }
        internal string Text { get; }
        internal long Length { get; }
        internal string Sha256 { get; }
        internal string Reason { get; }
    }

    internal sealed class CatalogueDirectoryEntry
    {
        internal CatalogueDirectoryEntry(string path, string name, bool directory, bool reparse)
        { Path = path; Name = name; Directory = directory; Reparse = reparse; }
        internal string Path { get; }
        internal string Name { get; }
        internal bool Directory { get; }
        internal bool Reparse { get; }
    }

    internal sealed class CatalogueDirectory
    {
        internal CatalogueDirectory(CatalogueReadStatus status, ImmutableArray<CatalogueDirectoryEntry> entries,
            string reason)
        { Status = status; Entries = entries; Reason = reason; }
        internal CatalogueReadStatus Status { get; }
        internal ImmutableArray<CatalogueDirectoryEntry> Entries { get; }
        internal string Reason { get; }
    }
}
