//◆ Scope: Carry bounded catalogue selections, declared inventories, metadata origins and authoring findings.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum CatalogueReadStatus { Established, Refused, Unavailable, Expired, Cancelled }
    [Flags]
    public enum CatalogueFilter { None = 0, Skeleton = 1, Unsourced = 2, Failing = 4, MultipleLevels = 8 }
    public enum CatalogueInventory { Definitions, PartialDefinitions, ResultsOnly, Unavailable }
    public enum CatalogueTextOrigin { None, Test, File }
    public enum CatalogueTextStanding { Present, Missing, Malformed, LocatorNotConfigured, FileMissing, Ambiguous, Changed }
    public enum CatalogueFindingKind
    {
        RuleName, ScopeMissing, ScopeMalformed, SourceMissing, SourceMalformed, SourceAmbiguous, SourceUnavailable,
        SourceChanged, LevelUnknown, ExpensiveLevelReason, DuplicateIdentity, UnmatchedMarker, UnmatchedResult,
        SourceVersionMismatch, UnsupportedInput, InputUnavailable
    }

    public sealed class TestCatalogueRequest
    {
        public TestCatalogueRequest(string homesFile, string home, string rule, CatalogueFilter filter,
            int maximumTests, int maximumFiles, long maximumBytes, MonotonicCut cut)
        {
            HomesFile = homesFile; Home = home; Rule = rule; Filter = filter;
            MaximumTests = maximumTests; MaximumFiles = maximumFiles; MaximumBytes = maximumBytes; Cut = cut;
        }
        public string HomesFile { get; }
        public string Home { get; }
        public string Rule { get; }
        public CatalogueFilter Filter { get; }
        public int MaximumTests { get; }
        public int MaximumFiles { get; }
        public long MaximumBytes { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class TestCatalogueAnswer
    {
        public TestCatalogueAnswer(CatalogueReadStatus status, string reason, TestCatalogueDocument document)
        { Status = status; Reason = reason; Document = document; }
        public CatalogueReadStatus Status { get; }
        public string Reason { get; }
        public TestCatalogueDocument Document { get; }
    }

    public sealed class TestCatalogueDocument
    {
        public TestCatalogueDocument(ImmutableArray<CatalogueHome> homes, ImmutableArray<CatalogueTest> tests,
            ImmutableArray<CatalogueFinding> findings, ImmutableArray<CatalogueInput> inputs)
        { Homes = homes; Tests = tests; Findings = findings; Inputs = inputs; }
        public ImmutableArray<CatalogueHome> Homes { get; }
        public ImmutableArray<CatalogueTest> Tests { get; }
        public ImmutableArray<CatalogueFinding> Findings { get; }
        public ImmutableArray<CatalogueInput> Inputs { get; }
    }

    public sealed class CatalogueHome
    {
        public CatalogueHome(string name, CatalogueInventory inventory, string scope, string sourceVersion, string reason)
        { Name = name; Inventory = inventory; Scope = scope; SourceVersion = sourceVersion; Reason = reason; }
        public string Name { get; }
        public CatalogueInventory Inventory { get; }
        public string Scope { get; }
        public string SourceVersion { get; }
        public string Reason { get; }
    }

    public sealed class CatalogueIdentity
    {
        public CatalogueIdentity(string home, string container, string className, string member, string file)
        { Home = home; Container = container; ClassName = className; Member = member; File = file; }
        public string Home { get; }
        public string Container { get; }
        public string ClassName { get; }
        public string Member { get; }
        public string File { get; }
    }

    public sealed class CatalogueText
    {
        public CatalogueText(string value, CatalogueTextOrigin origin, CatalogueTextStanding standing,
            string file, int firstLine, int lastLine)
        { Value = value; Origin = origin; Standing = standing; File = file; FirstLine = firstLine; LastLine = lastLine; }
        public string Value { get; }
        public CatalogueTextOrigin Origin { get; }
        public CatalogueTextStanding Standing { get; }
        public string File { get; }
        public int FirstLine { get; }
        public int LastLine { get; }
    }

    public sealed class CatalogueMetadata
    {
        public CatalogueMetadata(string rule, string level, CatalogueText scope, CatalogueText source,
            bool skeleton, string declaredSkipReason, string costReason)
        {
            Rule = rule; Level = level; Scope = scope; Source = source; Skeleton = skeleton;
            DeclaredSkipReason = declaredSkipReason; CostReason = costReason;
        }
        public string Rule { get; }
        public string Level { get; }
        public CatalogueText Scope { get; }
        public CatalogueText Source { get; }
        public bool Skeleton { get; }
        public string DeclaredSkipReason { get; }
        public string CostReason { get; }
    }

    public sealed class CatalogueTest
    {
        public CatalogueTest(CatalogueIdentity identity, CatalogueMetadata metadata,
            ImmutableArray<CatalogueRunResult> results, int latestResultIndex,
            CatalogueResultStanding latestStanding, CatalogueFilter filters)
        {
            Identity = identity; Metadata = metadata; Results = results; LatestResultIndex = latestResultIndex;
            LatestStanding = latestStanding; Filters = filters;
        }
        public CatalogueIdentity Identity { get; }
        public CatalogueMetadata Metadata { get; }
        public ImmutableArray<CatalogueRunResult> Results { get; }
        public int LatestResultIndex { get; }
        public CatalogueResultStanding LatestStanding { get; }
        public CatalogueFilter Filters { get; }
    }

    public sealed class CatalogueFinding
    {
        public CatalogueFinding(CatalogueFindingKind kind, string home, CatalogueIdentity test,
            string file, int line, string message)
        { Kind = kind; Home = home; Test = test; File = file; Line = line; Message = message; }
        public CatalogueFindingKind Kind { get; }
        public string Home { get; }
        public CatalogueIdentity Test { get; }
        public string File { get; }
        public int Line { get; }
        public string Message { get; }
    }
}
