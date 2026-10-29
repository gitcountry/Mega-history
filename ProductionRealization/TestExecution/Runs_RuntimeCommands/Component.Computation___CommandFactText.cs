// ◆ The exact, machine-readable text of one recorded command fact: meaning, timing, result and uncertainty.
using System.Collections.Generic;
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
        internal static string Format(CommandFact fact) { return string.Concat(Parts(fact)); }

        internal static IEnumerable<string> Parts(CommandFact fact)
        {
            if (fact == null) yield break;
            CommandAdmission admission = fact.Admission;
            CommandReference reference = admission == null ? null : admission.Reference;
            yield return " execution ";
            if (reference == null) yield return "none";
            else foreach (string part in FactValueText.QuoteParts(reference.ExecutionId)) yield return part;
            yield return " admission ";
            if (reference == null) yield return "none";
            else foreach (string part in FactValueText.QuoteParts(reference.AdmissionId)) yield return part;
            yield return " meaning ";
            foreach (string part in Meaning(admission == null ? null : admission.Meaning)) yield return part;
            yield return " classification " + (admission == null ? "none" : "" + admission.Classification) + " started ";
            foreach (string part in FactValueText.TimeParts(admission == null ? null : admission.Started)) yield return part;
            yield return " admission-revision " + (admission == null ? "none" : FactValueText.Number(admission.Revision)) + " issuance ";
            foreach (string part in Issuance(fact.Issuance)) yield return part;
            yield return " result ";
            foreach (string part in Result(fact.Result)) yield return part;
            yield return " uncertainty " + fact.Uncertainty + " fact-observations ";
            foreach (string part in Observations(fact.Observations)) yield return part;
            yield return " soft-failures " + FactValueText.Number(fact.SoftFailureCount);
        }

        private static IEnumerable<string> Meaning(ProtectedCommandMeaning meaning)
        {
            if (meaning == null) { yield return "none"; yield break; }
            yield return "( version 2 authored-id ";
            foreach (string part in FactValueText.QuoteParts(meaning.AuthoredId)) yield return part;
            yield return " row " + FactValueText.Number(meaning.Row) + " intent " + meaning.Intent + " command ";
            foreach (string part in FactValueText.QuoteParts(meaning.OriginalCommand)) yield return part;
            yield return " target "; foreach (string part in FactValueText.QuoteParts(meaning.OriginalTarget)) yield return part;
            yield return " group "; foreach (string part in FactValueText.QuoteParts(meaning.Group)) yield return part;
            yield return " page "; foreach (string part in FactValueText.QuoteParts(meaning.Page)) yield return part;
            yield return " fields "; foreach (string part in Strings(meaning.OriginalFields)) yield return part;
            yield return " session "; foreach (string part in FactValueText.QuoteParts(meaning.SessionId)) yield return part;
            yield return " wait " + meaning.WaitIntent + " row-key ";
            foreach (string part in FactValueText.QuoteParts(meaning.CollectionRowKey)) yield return part;
            yield return " read-selection "; foreach (string part in Selection(meaning.ReadSelection)) yield return part;
            yield return " timeout-ticks " + FactValueText.Number(meaning.EffectiveTimeout.Ticks) + " timeout-source ";
            foreach (string part in FactValueText.QuoteParts(meaning.TimeoutSource)) yield return part;
            yield return " )";
        }

        private static IEnumerable<string> Selection(BrowserReadSelection value)
        {
            if (value == null) { yield return "UNESTABLISHED"; yield break; }
            yield return "( kind " + value.Kind + " key-column ";
            foreach (string part in FactValueText.QuoteParts(value.KeyColumn)) yield return part;
            yield return " row-key "; foreach (string part in FactValueText.QuoteParts(value.RowKey)) yield return part;
            yield return " columns "; foreach (string part in Strings(value.Columns)) yield return part;
            yield return " )";
        }

        private static IEnumerable<string> Issuance(EffectIssuance issuance)
        {
            if (issuance == null) { yield return "none"; yield break; }
            yield return "( attempt "; foreach (string part in FactValueText.QuoteParts(issuance.AttemptId)) yield return part;
            yield return " reason " + issuance.Reason + " justification ";
            foreach (string part in FactValueText.QuoteParts(issuance.Justification)) yield return part;
            yield return " revision " + FactValueText.Number(issuance.IssuedRevision) + " )";
        }

        private static IEnumerable<string> Result(ObjectiveResult result)
        {
            if (result == null) { yield return "none"; yield break; }
            yield return "( kind " + result.Kind + " observations ";
            foreach (string part in Observations(result.Observations)) yield return part;
            yield return " )";
        }

        private static IEnumerable<string> Observations(CommandObservations observations)
        {
            if (observations == null) { yield return "none"; yield break; }
            yield return "( provider-code "; foreach (string part in FactValueText.QuoteParts(observations.ProviderCode)) yield return part;
            yield return " details "; foreach (string part in Details(observations.Details)) yield return part;
            yield return " diagnostics "; foreach (string part in Diagnostics(observations.Diagnostics)) yield return part;
            yield return " collection " + observations.DiagnosticsCollection + " polls ";
            foreach (string part in Polls(observations.Polls)) yield return part;
            yield return " session "; foreach (string part in FactValueText.SessionParts(observations.Session)) yield return part;
            yield return " effect-started "; foreach (string part in FactValueText.TimeParts(observations.EffectStarted)) yield return part;
            yield return " effect-observed " + FactValueText.Flag(observations.EffectObserved) + " completion-observed " + FactValueText.Flag(observations.CompletionObserved)
                + " elapsed-ticks " + (observations.Elapsed.HasValue ? FactValueText.Number(observations.Elapsed.Value.Ticks) : "none") + " observed ";
            foreach (string part in FactValueText.TimeParts(observations.Observed)) yield return part;
            yield return " )";
        }

        private static IEnumerable<string> Details(ImmutableArray<CommandDetail> details)
        {
            if (details.IsDefault) { yield return "none"; yield break; }
            yield return "[";
            foreach (CommandDetail detail in details) { yield return " "; foreach (string part in Detail(detail)) yield return part; }
            yield return " ]";
        }

        private static IEnumerable<string> Detail(CommandDetail detail)
        {
            if (detail == null) { yield return "none"; yield break; }
            yield return "( id "; foreach (string part in FactValueText.QuoteParts(detail.Identity)) yield return part;
            yield return " parent "; foreach (string part in FactValueText.QuoteParts(detail.ParentIdentity)) yield return part;
            yield return " stage "; foreach (string part in FactValueText.QuoteParts(detail.Stage)) yield return part;
            yield return " observation " + detail.Observation + " observed ";
            foreach (string part in FactValueText.TimeParts(detail.Observed)) yield return part;
            yield return " cells ";
            if (detail.Cells.IsDefault) yield return "none";
            else
            {
                yield return "[";
                foreach (ComparisonCell cell in detail.Cells) { yield return " "; foreach (string part in Cell(cell)) yield return part; }
                yield return " ]";
            }
            yield return " )";
        }

        private static IEnumerable<string> Cell(ComparisonCell cell)
        {
            if (cell == null) { yield return "none"; yield break; }
            yield return "( row " + FactValueText.Number(cell.Row) + " column ";
            foreach (string part in FactValueText.QuoteParts(cell.Column)) yield return part;
            yield return " expected "; foreach (string part in FactValueText.QuoteParts(cell.ProtectedExpected)) yield return part;
            yield return " observation " + cell.Observation + " actual ";
            foreach (string part in FactValueText.QuoteParts(cell.ProtectedObserved)) yield return part;
            yield return " matcher "; foreach (string part in FactValueText.QuoteParts(cell.Matcher)) yield return part;
            yield return " matched " + FactValueText.Flag(cell.Matched) + " )";
        }

        private static IEnumerable<string> Diagnostics(ImmutableArray<ResultDiagnostic> diagnostics)
        {
            if (diagnostics.IsDefault) { yield return "none"; yield break; }
            yield return "[";
            foreach (ResultDiagnostic item in diagnostics)
            {
                yield return " ";
                if (item == null) { yield return "none"; continue; }
                yield return "( kind "; foreach (string part in FactValueText.QuoteParts(item.Kind)) yield return part;
                yield return " message "; foreach (string part in FactValueText.QuoteParts(item.Message)) yield return part;
                yield return " omitted-bytes " + FactValueText.Number(item.OmittedBytes) + " observed ";
                foreach (string part in FactValueText.TimeParts(item.Observed)) yield return part;
                yield return " )";
            }
            yield return " ]";
        }

        private static IEnumerable<string> Polls(ImmutableArray<ResultPoll> polls)
        {
            if (polls.IsDefault) { yield return "none"; yield break; }
            yield return "[";
            foreach (ResultPoll item in polls)
            {
                yield return " ";
                if (item == null) { yield return "none"; continue; }
                yield return "( index " + FactValueText.Number(item.Index) + " satisfied " + FactValueText.Flag(item.Satisfied) + " observed ";
                foreach (string part in FactValueText.TimeParts(item.Observed)) yield return part;
                yield return " )";
            }
            yield return " ]";
        }

        private static IEnumerable<string> Strings(ImmutableArray<string> values)
        {
            if (values.IsDefault) { yield return "none"; yield break; }
            yield return "[";
            foreach (string value in values) { yield return " "; foreach (string part in FactValueText.QuoteParts(value)) yield return part; }
            yield return " ]";
        }
    }
}
