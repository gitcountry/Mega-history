//◆ Scope: Carry source-bound FitNesse case rows and scenario definitions in the catalogue.
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum CatalogueSliceSelection { Selected, NotRun }

    public sealed class CatalogueDimensionValue
    {
        public CatalogueDimensionValue(string name, string value) { Name = name; Value = value; }
        public string Name { get; }
        public string Value { get; }
    }

    public sealed class CatalogueDimensionRow
    {
        public CatalogueDimensionRow(int line, ImmutableArray<CatalogueDimensionValue> dimensions,
            CatalogueSliceSelection? selection = null)
        { Line = line; Dimensions = dimensions; Selection = selection; }
        public int Line { get; }
        public ImmutableArray<CatalogueDimensionValue> Dimensions { get; }
        public CatalogueSliceSelection? Selection { get; }
    }

    public sealed class CatalogueDimensionPage
    {
        public CatalogueDimensionPage(string home, string page, string file, string sourceSha256,
            ImmutableArray<CatalogueDimensionRow> rows, string reason = null)
        { Home = home; Page = page; File = file; SourceSha256 = sourceSha256; Rows = rows; Reason = reason; }
        public string Home { get; }
        public string Page { get; }
        public string File { get; }
        public string SourceSha256 { get; }
        public ImmutableArray<CatalogueDimensionRow> Rows { get; }
        public string Reason { get; }
    }

    public sealed class CatalogueScenario
    {
        public CatalogueScenario(string home, string page, string file, int line, int depth, string name,
            ImmutableArray<string> inputs, ImmutableArray<string> outputs, string bodySha256)
        {
            Home = home; Page = page; File = file; Line = line; Depth = depth; Name = name;
            Inputs = inputs; Outputs = outputs; BodySha256 = bodySha256;
        }
        public string Home { get; }
        public string Page { get; }
        public string File { get; }
        public int Line { get; }
        public int Depth { get; }
        public string Name { get; }
        public ImmutableArray<string> Inputs { get; }
        public ImmutableArray<string> Outputs { get; }
        public string BodySha256 { get; }
    }
}
