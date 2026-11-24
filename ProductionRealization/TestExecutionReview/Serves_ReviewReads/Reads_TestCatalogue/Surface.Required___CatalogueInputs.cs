//◆ Scope: Read bounded catalogue files and directories with explicit path admission and native retirement.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal interface ICatalogueInputs
    {
        CataloguePath Resolve(string root, string path, bool contained, MonotonicCut cut, CancellationToken cancellation,
            string sourceClass = null, string sourcePrefix = null, string sourceExtension = null);
        CatalogueFile Read(string path, string admittedRoot, long maximumBytes,
            MonotonicCut cut, CancellationToken cancellation);
        CatalogueDirectory Enumerate(string path, int maximumEntries, MonotonicCut cut, CancellationToken cancellation);
        CatalogueConfigurationAnswer Configuration(string text, string homesFile);
        string Rules(string text, out CatalogueMarkers markers, out ImmutableArray<CatalogueLevel> levels);
        CatalogueParsedReport Report(string text, CatalogueReportKind kind, bool results, int maximumTests);
        ImmutableArray<CatalogueMarker> Markers(string text, CatalogueMarkers syntax, bool native);
        FitNesseAuthoringPage Authoring(string text, int bodyFirstLine, bool isTest, int maximumEntries);
        ImmutableArray<CatalogueFinding> ScenarioFindings(ImmutableArray<FitNesseScenarioOccurrence> scenarios);
        ImmutableArray<CatalogueDimensionPage> BindSelection(string text, string home, string run,
            ImmutableArray<CatalogueDimensionPage> pages, ImmutableArray<string> reportedPages, int maximumEntries);
        CataloguePage Page(string name, string text, string legacyProperties, CatalogueMarkers markers);

        //◆ Invariant: ruleLeaf is null for a plain leaf, empty for malformed syntax, and the rule segment otherwise.
        ImmutableArray<string> Tokens(string className, string member, string separator, string leafSeparator, out string ruleLeaf);
        ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal sealed class CataloguePath
    {
        internal CataloguePath(string path, string reason, string relative = null,
            CatalogueReadStatus status = CatalogueReadStatus.Established, bool? directory = null)
        { Path = path; Reason = reason; Relative = relative; Status = status; Directory = directory; }
        internal string Path { get; }
        internal string Reason { get; }
        internal string Relative { get; }
        internal CatalogueReadStatus Status { get; }
        internal bool? Directory { get; }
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
            string reason, int visited = 0)
        { Status = status; Entries = entries; Reason = reason; Visited = visited; }
        internal CatalogueReadStatus Status { get; }
        internal ImmutableArray<CatalogueDirectoryEntry> Entries { get; }
        internal string Reason { get; }
        internal int Visited { get; }
    }
}
