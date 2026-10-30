// ◆ The exact, machine-readable text of one recorded command fact: meaning, timing, result and uncertainty.
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] The review rows timeline appends this after its unchanged display prefix, in FactValueText's token
    //   grammar and this fixed key order: execution, admission, meaning, classification, started, admission-revision,
    //   issuance, result, uncertainty, fact-observations, soft-failures. The keys started, effect-started and
    //   observed (in the fact, details, diagnostics, polls and observations) hold a time, and no other key does.
    //   Meaning text version 2 carries the actual requested ReadSelection. Prior stored meanings print
    //   UNESTABLISHED; None is an explicit kind, never a fill for historical absence. Input digests are not printed.
    internal static class CommandFactText
    {
        internal static string Format(CommandFact fact)
        {
            if (fact == null) return "";
            CommandAdmission admission = fact.Admission;
            CommandReference reference = admission == null ? null : admission.Reference;
            string text = " execution " + (reference == null ? "none" : FactValueText.Quote(reference.ExecutionId)) + " admission " + (reference == null ? "none" : FactValueText.Quote(reference.AdmissionId));
            text += " meaning " + Meaning(admission == null ? null : admission.Meaning);
            text += " classification " + (admission == null ? "none" : "" + admission.Classification) + " started " + (admission == null ? "none" : FactValueText.Time(admission.Started));
            text += " admission-revision " + (admission == null ? "none" : FactValueText.Number(admission.Revision)) + " issuance " + Issuance(fact.Issuance) + " result " + Result(fact.Result);
            return text + " uncertainty " + fact.Uncertainty + " fact-observations " + Observations(fact.Observations) + " soft-failures " + FactValueText.Number(fact.SoftFailureCount);
        }

        private static string Meaning(ProtectedCommandMeaning meaning)
        {
            if (meaning == null) return "none";
            return "( version 2 authored-id " + FactValueText.Quote(meaning.AuthoredId) + " row " + FactValueText.Number(meaning.Row) + " intent " + meaning.Intent + " command " + FactValueText.Quote(meaning.OriginalCommand) +
                " target " + FactValueText.Quote(meaning.OriginalTarget) + " group " + FactValueText.Quote(meaning.Group) + " page " + FactValueText.Quote(meaning.Page) + " fields " + Strings(meaning.OriginalFields) +
                " session " + FactValueText.Quote(meaning.SessionId) + " wait " + meaning.WaitIntent + " row-key " + FactValueText.Quote(meaning.CollectionRowKey) +
                " read-selection " + Selection(meaning.ReadSelection) +
                " timeout-ticks " + FactValueText.Number(meaning.EffectiveTimeout.Ticks) + " timeout-source " + FactValueText.Quote(meaning.TimeoutSource) + " )";
        }

        private static string Selection(BrowserReadSelection value)
        {
            if (value == null) return "UNESTABLISHED";
            return "( kind " + value.Kind + " key-column " + FactValueText.Quote(value.KeyColumn)
                + " row-key " + FactValueText.Quote(value.RowKey) + " columns " + Strings(value.Columns) + " )";
        }

        private static string Issuance(EffectIssuance issuance)
        {
            if (issuance == null) return "none";
            return "( attempt " + FactValueText.Quote(issuance.AttemptId) + " reason " + issuance.Reason + " justification " + FactValueText.Quote(issuance.Justification) + " revision " + FactValueText.Number(issuance.IssuedRevision) + " )";
        }

        private static string Result(ObjectiveResult result)
        {
            return result == null ? "none" : "( kind " + result.Kind + " observations " + Observations(result.Observations) + " )";
        }

        private static string Observations(CommandObservations observations)
        {
            if (observations == null) return "none";
            return "( provider-code " + FactValueText.Quote(observations.ProviderCode) + " details " + Details(observations.Details) + " diagnostics " + Diagnostics(observations.Diagnostics) +
                " collection " + observations.DiagnosticsCollection + " polls " + Polls(observations.Polls) + " session " + FactValueText.Session(observations.Session) +
                " effect-started " + FactValueText.Time(observations.EffectStarted) + " effect-observed " + FactValueText.Flag(observations.EffectObserved) +
                " completion-observed " + FactValueText.Flag(observations.CompletionObserved) + " elapsed-ticks " + (observations.Elapsed.HasValue ? FactValueText.Number(observations.Elapsed.Value.Ticks) : "none") +
                " observed " + FactValueText.Time(observations.Observed) + " )";
        }

        private static string Details(ImmutableArray<CommandDetail> details)
        {
            if (details.IsDefault) return "none";
            var items = new string[details.Length];
            for (int i = 0; i < items.Length; i++) items[i] = Detail(details[i]);
            return FactValueText.List(items);
        }

        private static string Detail(CommandDetail detail)
        {
            if (detail == null) return "none";
            string text = "( id " + FactValueText.Quote(detail.Identity) + " parent " + FactValueText.Quote(detail.ParentIdentity) + " stage " + FactValueText.Quote(detail.Stage) + " observation " + detail.Observation +
                " observed " + FactValueText.Time(detail.Observed) + " cells ";
            if (detail.Cells.IsDefault) return text + "none )";
            var items = new string[detail.Cells.Length];
            for (int i = 0; i < items.Length; i++) items[i] = Cell(detail.Cells[i]);
            return text + FactValueText.List(items) + " )";
        }

        private static string Cell(ComparisonCell cell)
        {
            if (cell == null) return "none";
            return "( row " + FactValueText.Number(cell.Row) + " column " + FactValueText.Quote(cell.Column) + " expected " + FactValueText.Quote(cell.ProtectedExpected) + " observation " + cell.Observation +
                " actual " + FactValueText.Quote(cell.ProtectedObserved) + " matcher " + FactValueText.Quote(cell.Matcher) + " matched " + FactValueText.Flag(cell.Matched) + " )";
        }

        private static string Diagnostics(ImmutableArray<ResultDiagnostic> diagnostics)
        {
            if (diagnostics.IsDefault) return "none";
            var items = new string[diagnostics.Length];
            for (int i = 0; i < items.Length; i++)
            {
                ResultDiagnostic item = diagnostics[i];
                items[i] = item == null ? "none" : "( kind " + FactValueText.Quote(item.Kind) + " message " + FactValueText.Quote(item.Message) + " omitted-bytes " + FactValueText.Number(item.OmittedBytes) + " observed " + FactValueText.Time(item.Observed) + " )";
            }
            return FactValueText.List(items);
        }

        private static string Polls(ImmutableArray<ResultPoll> polls)
        {
            if (polls.IsDefault) return "none";
            var items = new string[polls.Length];
            for (int i = 0; i < items.Length; i++)
            {
                ResultPoll item = polls[i];
                items[i] = item == null ? "none" : "( index " + FactValueText.Number(item.Index) + " satisfied " + FactValueText.Flag(item.Satisfied) + " observed " + FactValueText.Time(item.Observed) + " )";
            }
            return FactValueText.List(items);
        }

        private static string Strings(ImmutableArray<string> values)
        {
            if (values.IsDefault) return "none";
            var items = new string[values.Length];
            for (int i = 0; i < items.Length; i++) items[i] = FactValueText.Quote(values[i]);
            return FactValueText.List(items);
        }
    }
}
