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
    public enum CatalogueTextStanding { Present, Missing, Malformed, Unavailable, Ambiguous, Changed }
    public enum CatalogueFindingKind
    {
        RuleName, LevelUnknown, ExpensiveLevelReason, DuplicateIdentity, UnmatchedMarker, UnmatchedResult,
        UnsupportedInput, InputUnavailable, LevelMissing, LevelDuplicate, LevelUnavailable,
        DimensionTableUnsupported, SliceSelectionMismatch, ScenarioUnsupported, ScenarioNameRepeated,
        ScenarioBodyRepeated, ScenarioLiteralVariants
    }

    public sealed class TestCatalogueRequest
    {
        public TestCatalogueRequest(string homesFile, string home,
            int maximumTests, int maximumFiles, long maximumBytes, MonotonicCut cut)
        {
            HomesFile = homesFile; Home = home;
            MaximumTests = maximumTests; MaximumFiles = maximumFiles; MaximumBytes = maximumBytes; Cut = cut;
        }
        public string HomesFile { get; }
        public string Home { get; }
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
            : this(homes, tests, findings, inputs, ImmutableArray<CatalogueDimensionPage>.Empty,
                ImmutableArray<CatalogueScenario>.Empty) { }

        public TestCatalogueDocument(ImmutableArray<CatalogueHome> homes, ImmutableArray<CatalogueTest> tests,
            ImmutableArray<CatalogueFinding> findings, ImmutableArray<CatalogueInput> inputs,
            ImmutableArray<CatalogueDimensionPage> dimensionPages, ImmutableArray<CatalogueScenario> scenarios)
        {
            Homes = homes; Tests = tests; Findings = findings; Inputs = inputs;
            DimensionPages = dimensionPages.IsDefault ? ImmutableArray<CatalogueDimensionPage>.Empty : dimensionPages;
            Scenarios = scenarios.IsDefault ? ImmutableArray<CatalogueScenario>.Empty : scenarios;
        }
        public ImmutableArray<CatalogueHome> Homes { get; }
        public ImmutableArray<CatalogueTest> Tests { get; }
        public ImmutableArray<CatalogueFinding> Findings { get; }
        public ImmutableArray<CatalogueInput> Inputs { get; }
        public ImmutableArray<CatalogueDimensionPage> DimensionPages { get; }
        public ImmutableArray<CatalogueScenario> Scenarios { get; }
    }

    public sealed class CatalogueHome
    {
        public CatalogueHome(string name, CatalogueInventory inventory, string reason)
        { Name = name; Inventory = inventory; Reason = reason; }
        public string Name { get; }
        public CatalogueInventory Inventory { get; }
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
            bool skeleton, string costReason)
        {
            Rule = rule; Level = level; Scope = scope; Source = source; Skeleton = skeleton;
            CostReason = costReason;
        }
        public string Rule { get; }
        public string Level { get; }
        public CatalogueText Scope { get; }
        public CatalogueText Source { get; }
        public bool Skeleton { get; }
        public string CostReason { get; }
    }

    public sealed class CatalogueTest
    {
        public CatalogueTest(CatalogueIdentity identity, CatalogueMetadata metadata,
            CatalogueResult result, CatalogueResultStanding standing, CatalogueFilter filters)
        {
            Identity = identity; Metadata = metadata; Result = result; Standing = standing; Filters = filters;
        }
        public CatalogueIdentity Identity { get; }
        public CatalogueMetadata Metadata { get; }
        public CatalogueResult Result { get; }
        public CatalogueResultStanding Standing { get; }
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
