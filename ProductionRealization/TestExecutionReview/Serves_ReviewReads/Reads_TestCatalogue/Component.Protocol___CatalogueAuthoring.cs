//◆ Scope: Project FitNesse authoring facts and apply only source- and run-matched slice selections.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueRetrieval
    {
        private sealed partial class Course
        {
            private readonly List<CatalogueDimensionPage> dimensionPages = new List<CatalogueDimensionPage>();
            private readonly List<CatalogueScenario> scenarios = new List<CatalogueScenario>();
            private int authoringEntries;

            private void ReadAuthoring(CatalogueHomeConfiguration home, PageInventory pages)
            {
                var occurrences = new List<FitNesseScenarioOccurrence>();
                for (int at = 0; at < pages.Count; at++)
                {
                    if (!Check()) return;
                    PageItem item = pages.At(at);
                    if (pages.Named(item.Key) == null) continue;
                    bool test = item.Page.Test && !item.Page.Pruned;
                    if (test)
                    {
                        ImmutableArray<string> tokens = this.inputs.Tokens("", item.Key, home.NameSeparator,
                            home.LeafSeparator, out string leaf);
                        test = RulePaths.Resolve(tokens, home.Prefix, home.Parts, leaf).Status != RuleResolutionStatus.OutsidePrefix;
                    }
                    FitNesseAuthoringPage decoded = this.inputs.Authoring(item.File.Text, item.Page.BodyFirstLine, test,
                        this.request.MaximumTests - this.authoringEntries);
                    int added = decoded.Scenarios.Length + decoded.UnsupportedScenarios.Length
                        + (decoded.Dimensions.IsDefault ? 0 : decoded.Dimensions.Length) + (decoded.DimensionReason == null ? 0 : 1);
                    if (decoded.Exceeded || added > this.request.MaximumTests - this.authoringEntries)
                    { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the FitNesse authoring bound"); return; }
                    this.authoringEntries += added;
                    foreach (int line in decoded.UnsupportedScenarios)
                        Finding(CatalogueFindingKind.ScenarioUnsupported, home.Name, null, item.File.Path, line,
                            "the scenario declaration or body uses unsupported markup");
                    foreach (FitNesseScenario scenario in decoded.Scenarios)
                    {
                        int depth = 1;
                        for (int unit = 0; unit < item.Key.Length; unit++) if (item.Key[unit] == '.') depth++;
                        var definition = new CatalogueScenario(home.Name, item.Key, item.Relative, scenario.Line, depth,
                            scenario.Name, scenario.Inputs, scenario.Outputs, scenario.BodySha256);
                        this.scenarios.Add(definition);
                        occurrences.Add(new FitNesseScenarioOccurrence(definition, scenario.LiteralShape));
                    }
                    if (decoded.DimensionLine == 0) continue;
                    this.dimensionPages.Add(new CatalogueDimensionPage(home.Name, item.Key, item.Relative,
                        item.File.Sha256, decoded.Dimensions, decoded.DimensionReason));
                    if (decoded.DimensionReason != null)
                        Finding(CatalogueFindingKind.DimensionTableUnsupported, home.Name, null, item.File.Path,
                            decoded.DimensionLine, decoded.DimensionReason);
                }
                foreach (CatalogueFinding finding in this.inputs.ScenarioFindings(ImmutableArray.Create(occurrences.ToArray())))
                    this.findings.Add(finding);
            }

            private void ApplySelection(CatalogueHomeConfiguration home, Candidates candidates, int first)
            {
                if (home.Result == null || home.Result.Selection == null || !Check()) return;
                CatalogueFile file = File(home.Name, CatalogueInputRole.Selection, home.Result.Selection, null,
                    home.Result.Run, Math.Min(4194304L, this.request.MaximumBytes));
                if (!Check()) return;
                var pages = new List<CatalogueDimensionPage>();
                for (int at = first; at < this.dimensionPages.Count; at++) pages.Add(this.dimensionPages[at]);
                var reported = new List<string>();
                for (int at = 0; at < candidates.Count; at++)
                {
                    Candidate item = candidates.At(at);
                    if (item.Result != null) reported.Add(item.Declaration.Member);
                }
                ImmutableArray<CatalogueDimensionPage> bound = file != null && file.Status == CatalogueReadStatus.Established
                    ? this.inputs.BindSelection(file.Text, home.Name, home.Result.Run, ImmutableArray.Create(pages.ToArray()),
                        ImmutableArray.Create(reported.ToArray()), this.request.MaximumTests) : default;
                if (bound.IsDefault)
                {
                    Finding(CatalogueFindingKind.SliceSelectionMismatch, home.Name, null, home.Result.Selection, 0,
                        "the selection receipt does not establish this run's row selection for the captured source");
                    return;
                }
                for (int at = 0; at < bound.Length; at++) this.dimensionPages[first + at] = bound[at];
            }
        }
    }
}
