//◆ Scope: Carry bounded FitNesse declaration facts and the private literal comparison key.
using System.Collections.Immutable;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed class FitNesseAuthoringPage
    {
        internal FitNesseAuthoringPage(ImmutableArray<FitNesseScenario> scenarios, ImmutableArray<int> unsupportedScenarios,
            ImmutableArray<CatalogueDimensionRow> dimensions, string dimensionReason, int dimensionLine, bool exceeded)
        {
            Scenarios = scenarios; UnsupportedScenarios = unsupportedScenarios; Dimensions = dimensions;
            DimensionReason = dimensionReason; DimensionLine = dimensionLine; Exceeded = exceeded;
        }
        internal ImmutableArray<FitNesseScenario> Scenarios { get; }
        internal ImmutableArray<int> UnsupportedScenarios { get; }
        internal ImmutableArray<CatalogueDimensionRow> Dimensions { get; }
        internal string DimensionReason { get; }
        internal int DimensionLine { get; }
        internal bool Exceeded { get; }
    }

    internal sealed class FitNesseScenario
    {
        internal FitNesseScenario(int line, string name, ImmutableArray<string> inputs,
            ImmutableArray<string> outputs, string bodySha256, string literalShape)
        {
            Line = line; Name = name; Inputs = inputs; Outputs = outputs;
            BodySha256 = bodySha256; LiteralShape = literalShape;
        }
        internal int Line { get; }
        internal string Name { get; }
        internal ImmutableArray<string> Inputs { get; }
        internal ImmutableArray<string> Outputs { get; }
        internal string BodySha256 { get; }
        internal string LiteralShape { get; }
    }

    internal sealed class FitNesseScenarioOccurrence
    {
        internal FitNesseScenarioOccurrence(CatalogueScenario scenario, string literalShape)
        { Scenario = scenario; LiteralShape = literalShape; }
        internal CatalogueScenario Scenario { get; }
        internal string LiteralShape { get; }
    }
}
