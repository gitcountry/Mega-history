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
                Emit("]}");
            }
            Emit("}}\n");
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
                Emit("  Scope: " + test.Metadata.Scope.Standing + " " + TextOrDash(test.Metadata.Scope.Value)
                    + "\n  Source: " + test.Metadata.Source.Standing + " " + TextOrDash(test.Metadata.Source.Value) + "\n");
            }
            foreach (CatalogueFinding finding in answer.Document.Findings)
                Emit("finding: " + finding.Kind + " " + finding.Home + " " + finding.Message + "\n");
        }
    }
}
