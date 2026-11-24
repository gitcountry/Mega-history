//◆ Scope: Render catalogue projections through the review output's existing bounded and verified stage.
using System;
using System.Globalization;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed partial class ReviewOutput
    {
        public void Catalogue(TestCatalogueRequest request, TestCatalogueAnswer answer, int exit)
        {
            if (_stage == null) return;
            if (_format != OutputFormat.Json) { CatalogueText(answer, exit); return; }
            Emit("{\"schema\":\"mega.offline-review\",\"schemaVersion\":2,\"view\":\"catalogue\",\"request\":{");
            Emit("\"homesFile\":"); JStr(request.HomesFile);
            Emit(",\"home\":"); JStr(request.Home);
            Emit(",\"maximumTests\":"); JI32(request.MaximumTests);
            Emit(",\"maximumFiles\":"); JI32(request.MaximumFiles);
            Emit(",\"maximumBytes\":"); JI64(request.MaximumBytes);
            Emit("},\"entryExit\":"); JI32(exit);
            Emit(",\"answer\":{\"status\":"); JStr(answer.Status.ToString());
            Emit(",\"reason\":"); JStr(answer.Reason);
            Emit(",\"document\":");
            if (answer.Document == null) Emit("null");
            else
            {
                TestCatalogueDocument doc = answer.Document;
                Emit("{\"homes\":[");
                for (int at = 0; at < doc.Homes.Length; at++)
                {
                    if (at > 0) Emit(",");
                    CatalogueHome home = doc.Homes[at];
                    Emit("{\"name\":"); JStr(home.Name);
                    Emit(",\"inventory\":"); JStr(home.Inventory.ToString());
                    Emit(",\"reason\":"); JStr(home.Reason); Emit("}");
                }
                Emit("],\"tests\":[");
                for (int at = 0; at < doc.Tests.Length; at++)
                { if (at > 0) Emit(","); JCatalogueTest(doc.Tests[at]); }
                Emit("],\"findings\":[");
                for (int at = 0; at < doc.Findings.Length; at++)
                {
                    if (at > 0) Emit(",");
                    CatalogueFinding finding = doc.Findings[at];
                    Emit("{\"kind\":"); JStr(finding.Kind.ToString());
                    Emit(",\"home\":"); JStr(finding.Home);
                    Emit(",\"test\":"); JCatalogueIdentity(finding.Test);
                    Emit(",\"file\":"); JStr(finding.File);
                    Emit(",\"line\":"); JI32(finding.Line);
                    Emit(",\"message\":"); JStr(finding.Message); Emit("}");
                }
                Emit("],\"inputs\":[");
                for (int at = 0; at < doc.Inputs.Length; at++)
                {
                    if (at > 0) Emit(",");
                    CatalogueInput input = doc.Inputs[at];
                    Emit("{\"home\":"); JStr(input.Home);
                    Emit(",\"role\":"); JStr(input.Role.ToString());
                    Emit(",\"path\":"); JStr(input.Path);
                    Emit(",\"length\":"); JI64N(input.Length);
                    Emit(",\"sha256\":"); JStr(input.Sha256);
                    Emit(",\"sourceVersion\":"); JStr(input.SourceVersion);
                    Emit(",\"observedAt\":"); if (input.ObservedAt.HasValue) JDto(input.ObservedAt.Value); else Emit("null");
                    Emit(",\"note\":"); JStr(input.Note); Emit("}");
                }
                Emit("]");
                JCatalogueAuthoring(doc);
                Emit("}");
            }
            Emit("}}\n");
        }

        private void JCatalogueAuthoring(TestCatalogueDocument document)
        {
            if (document.DimensionPages.IsEmpty && document.Scenarios.IsEmpty) return;
            Emit(",\"authoring\":{\"dimensionPages\":[");
            for (int at = 0; at < document.DimensionPages.Length; at++)
            {
                if (at > 0) Emit(",");
                CatalogueDimensionPage page = document.DimensionPages[at];
                Emit("{\"home\":"); JStr(page.Home);
                Emit(",\"page\":"); JStr(page.Page);
                Emit(",\"file\":"); JStr(page.File);
                Emit(",\"sourceSha256\":"); JStr(page.SourceSha256);
                Emit(",\"reason\":"); JStr(page.Reason);
                Emit(",\"rows\":[");
                for (int rowAt = 0; rowAt < page.Rows.Length; rowAt++)
                {
                    if (rowAt > 0) Emit(",");
                    CatalogueDimensionRow row = page.Rows[rowAt];
                    Emit("{\"line\":"); JI32(row.Line);
                    Emit(",\"selection\":"); JStr(row.Selection.HasValue ? row.Selection.Value.ToString() : null);
                    Emit(",\"dimensions\":[");
                    for (int col = 0; col < row.Dimensions.Length; col++)
                    {
                        if (col > 0) Emit(",");
                        CatalogueDimensionValue dimension = row.Dimensions[col];
                        Emit("{\"name\":"); JStr(dimension.Name);
                        Emit(",\"value\":"); JStr(dimension.Value); Emit("}");
                    }
                    Emit("]}");
                }
                Emit("]}");
            }
            Emit("],\"scenarios\":[");
            for (int at = 0; at < document.Scenarios.Length; at++)
            {
                if (at > 0) Emit(",");
                CatalogueScenario scenario = document.Scenarios[at];
                Emit("{\"home\":"); JStr(scenario.Home);
                Emit(",\"page\":"); JStr(scenario.Page);
                Emit(",\"file\":"); JStr(scenario.File);
                Emit(",\"line\":"); JI32(scenario.Line);
                Emit(",\"depth\":"); JI32(scenario.Depth);
                Emit(",\"name\":"); JStr(scenario.Name);
                Emit(",\"inputs\":"); JStringArray(scenario.Inputs);
                Emit(",\"outputs\":"); JStringArray(scenario.Outputs);
                Emit(",\"bodySha256\":"); JStr(scenario.BodySha256); Emit("}");
            }
            Emit("]}");
        }

        private void JCatalogueIdentity(CatalogueIdentity identity)
        {
            if (identity == null) { Emit("null"); return; }
            Emit("{\"home\":"); JStr(identity.Home);
            Emit(",\"container\":"); JStr(identity.Container);
            Emit(",\"className\":"); JStr(identity.ClassName);
            Emit(",\"member\":"); JStr(identity.Member);
            Emit(",\"file\":"); JStr(identity.File); Emit("}");
        }

        private void JCatalogueText(CatalogueText text)
        {
            if (text == null) { Emit("null"); return; }
            Emit("{\"value\":"); JStr(text.Value);
            Emit(",\"origin\":"); JStr(text.Origin.ToString());
            Emit(",\"standing\":"); JStr(text.Standing.ToString());
            Emit(",\"file\":"); JStr(text.File);
            Emit(",\"firstLine\":"); JI32(text.FirstLine);
            Emit(",\"lastLine\":"); JI32(text.LastLine); Emit("}");
        }

        private void JCatalogueTest(CatalogueTest test)
        {
            Emit("{\"identity\":"); JCatalogueIdentity(test.Identity);
            Emit(",\"metadata\":{\"rule\":"); JStr(test.Metadata.Rule);
            Emit(",\"level\":"); JStr(test.Metadata.Level);
            Emit(",\"scope\":"); JCatalogueText(test.Metadata.Scope);
            Emit(",\"source\":"); JCatalogueText(test.Metadata.Source);
            Emit(",\"skeleton\":"); JBool(test.Metadata.Skeleton);
            Emit(",\"costReason\":"); JStr(test.Metadata.CostReason);
            Emit("},\"standing\":"); JStr(test.Standing.ToString());
            Emit(",\"filters\":"); JI32((int)test.Filters);
            Emit(",\"result\":");
            CatalogueResult result = test.Result;
            if (result == null) { Emit("null}"); return; }
            Emit("{\"run\":"); JStr(result.Run);
            Emit(",\"observedAt\":"); if (result.ObservedAt.HasValue) JDto(result.ObservedAt.Value); else Emit("null");
            Emit(",\"rawOutcome\":"); JStr(result.RawOutcome);
            Emit(",\"outcome\":"); JStr(result.Outcome.ToString());
            Emit(",\"message\":"); JStr(result.Message);
            Emit(",\"reportedPageElapsedMilliseconds\":");
            if (result.ReportedPageElapsedMilliseconds is int milliseconds) JI32(milliseconds); else Emit("null");
            Emit(",\"attemptLabel\":"); JStr(result.AttemptLabel);
            Emit(",\"nativeTerminal\":"); JTerminalSnapshot(result.NativeTerminal);
            Emit(",\"attempts\":[");
            for (int at = 0; at < result.Attempts.Length; at++)
            {
                if (at > 0) Emit(",");
                CatalogueAttempt attempt = result.Attempts[at];
                Emit("{\"ordinal\":"); JI32(attempt.Ordinal);
                Emit(",\"rawOutcome\":"); JStr(attempt.RawOutcome);
                Emit(",\"message\":"); JStr(attempt.Message); Emit("}");
            }
            Emit("],\"evidence\":");
            if (result.Evidence == null) Emit("null");
            else
            {
                Emit("{\"nativeBinding\":"); JExecutionBinding(result.Evidence.NativeBinding);
                Emit(",\"externalUri\":"); JStr(result.Evidence.ExternalUri); Emit("}");
            }
            Emit("}}");
        }

        private void CatalogueText(TestCatalogueAnswer answer, int exit)
        {
            Emit("view: catalogue\nentryExit: " + exit.ToString(CultureInfo.InvariantCulture)
                + "\nstatus: " + answer.Status + "\n");
            if (answer.Reason != null) Emit("reason: " + answer.Reason + "\n");
            if (answer.Document == null) return;
            Emit("The catalogue shows selected inventory and reported results, not code or behavior coverage.\n");
            foreach (CatalogueHome home in answer.Document.Homes)
                Emit("home: " + home.Name + " inventory: " + home.Inventory + " " + TextOrDash(home.Reason) + "\n");
            foreach (CatalogueTest test in answer.Document.Tests)
            {
                Emit("test: " + test.Identity.Home + ":" + test.Identity.ClassName + "." + test.Identity.Member
                    + " rule: " + TextOrDash(test.Metadata.Rule) + " level: " + TextOrDash(test.Metadata.Level)
                    + " standing: " + test.Standing + "\n");
                if (test.Result != null) Emit("  result: " + test.Result.Outcome + " raw: " + TextOrDash(test.Result.RawOutcome)
                    + " run: " + TextOrDash(test.Result.Run) + " attempt label: " + TextOrDash(test.Result.AttemptLabel) + "\n");
                if (test.Result?.ReportedPageElapsedMilliseconds is int milliseconds)
                    Emit("  reported page elapsed: " + milliseconds.ToString(CultureInfo.InvariantCulture) + " ms\n");
                Emit("  Scope: " + test.Metadata.Scope.Standing + " " + TextOrDash(test.Metadata.Scope.Value)
                    + "\n  Source: " + test.Metadata.Source.Standing + " " + TextOrDash(test.Metadata.Source.Value) + "\n");
            }
            foreach (CatalogueDimensionPage page in answer.Document.DimensionPages)
            {
                Emit("dimension page: " + page.Home + ":" + page.Page + "\n");
                foreach (CatalogueDimensionRow row in page.Rows)
                {
                    Emit("  line " + row.Line.ToString(CultureInfo.InvariantCulture));
                    foreach (CatalogueDimensionValue dimension in row.Dimensions)
                        Emit(" " + dimension.Name + "=" + dimension.Value);
                    if (row.Selection.HasValue) Emit(" " + row.Selection.Value);
                    Emit("\n");
                }
            }
            foreach (CatalogueScenario scenario in answer.Document.Scenarios)
                Emit("scenario: " + scenario.Home + ":" + scenario.Page + " " + scenario.Name
                    + " body: " + scenario.BodySha256 + "\n");
            foreach (CatalogueFinding finding in answer.Document.Findings)
                Emit("finding: " + finding.Kind + " " + finding.Home + " " + finding.Message + "\n");
        }
    }
}
