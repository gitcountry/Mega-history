//◆ Scope: Carry the closed home, source-marker, rule-selection, level and selected-result declarations.
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal enum CatalogueHomeKind { FitNesse, JUnit }
    internal enum CatalogueReportKind { JUnit, Surefire, Mega, FitNesse, Record }

    internal sealed class CatalogueMarkers
    {
        internal CatalogueMarkers(string prefix, string scope, string source, string costReason, string level = null)
        { Prefix = prefix; Scope = scope; Source = source; CostReason = costReason; Level = level; }
        internal string Prefix { get; }
        internal string Scope { get; }
        internal string Source { get; }
        internal string CostReason { get; }
        internal string Level { get; }
    }

    internal sealed class CatalogueLevel
    {
        internal CatalogueLevel(string prefix, string name, int cost)
        { Prefix = prefix; Name = name; Cost = cost; }
        internal string Prefix { get; }
        internal string Name { get; }
        internal int Cost { get; }
    }

    internal sealed class CatalogueResultInput
    {
        internal CatalogueResultInput(string path, CatalogueReportKind kind, string run, string sourceVersion, string attempt = null, string selection = null)
        { Path = path; Kind = kind; Run = run; SourceVersion = sourceVersion; Attempt = attempt; Selection = selection; }
        internal string Path { get; }
        internal CatalogueReportKind Kind { get; }
        internal string Run { get; }
        internal string SourceVersion { get; }
        internal string Attempt { get; }
        internal string Selection { get; }
    }

    internal sealed class CatalogueHomeConfiguration
    {
        internal CatalogueHomeConfiguration(string name, string root, CatalogueHomeKind kind,
            ImmutableArray<string> prefix, string nameSeparator, string leafSeparator, ImmutableArray<int> parts, CatalogueMarkers markers,
            ImmutableArray<CatalogueLevel> levels, string rulesFile, ImmutableArray<string> definitions, CatalogueReportKind definitionsKind,
            string definitionVersion, CatalogueResultInput result, string sourcePrefix, string sourceExtension)
        {
            Name = name; Root = root; Kind = kind; Prefix = prefix; NameSeparator = nameSeparator; LeafSeparator = leafSeparator; Parts = parts;
            Markers = markers; Levels = levels; RulesFile = rulesFile; Definitions = definitions; DefinitionsKind = definitionsKind;
            DefinitionVersion = definitionVersion; Result = result; SourcePrefix = sourcePrefix; SourceExtension = sourceExtension;
        }
        internal string Name { get; }
        internal string Root { get; }
        internal CatalogueHomeKind Kind { get; }
        internal ImmutableArray<string> Prefix { get; }
        internal string NameSeparator { get; }
        internal string LeafSeparator { get; }
        internal ImmutableArray<int> Parts { get; }
        internal CatalogueMarkers Markers { get; }
        internal ImmutableArray<CatalogueLevel> Levels { get; }
        internal string RulesFile { get; }
        internal ImmutableArray<string> Definitions { get; }
        internal CatalogueReportKind DefinitionsKind { get; }
        internal string DefinitionVersion { get; }
        internal CatalogueResultInput Result { get; }
        internal string SourcePrefix { get; }
        internal string SourceExtension { get; }
    }

    internal sealed class CatalogueConfigurationAnswer
    {
        internal CatalogueConfigurationAnswer(ImmutableArray<CatalogueHomeConfiguration> homes, string reason)
        { Homes = homes; Reason = reason; }
        internal ImmutableArray<CatalogueHomeConfiguration> Homes { get; }
        internal string Reason { get; }
    }
}
