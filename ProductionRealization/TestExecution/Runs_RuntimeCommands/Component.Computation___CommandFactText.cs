// ◆ The exact, machine-readable text of one recorded command fact: meaning, timing, result and uncertainty.
using System.IO;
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
        internal static ImmutableArray<string> Parts(CommandFact fact, long maxBytes)
        {
            TextAllocation allocation = MeasureParts(fact);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (fact == null)
                return ImmutableArray.Create(parts);
            CommandAdmission admission = fact.Admission;
            CommandReference reference = admission == null ? null : admission.Reference;
            parts[at++] = " execution ";
            if (reference == null)
                parts[at++] = "none";
            else
                foreach (string part in FactValueText.QuoteParts(reference.ExecutionId, maxBytes))
                    parts[at++] = part;
            parts[at++] = " admission ";
            if (reference == null)
                parts[at++] = "none";
            else
                foreach (string part in FactValueText.QuoteParts(reference.AdmissionId, maxBytes))
                    parts[at++] = part;
            parts[at++] = " meaning ";
            foreach (string part in Meaning(admission == null ? null : admission.Meaning, maxBytes))
                parts[at++] = part;
            parts[at++] = " classification " + (admission == null ? "none" : "" + admission.Classification) + " started ";
            foreach (string part in FactValueText.TimeParts(admission == null ? null : admission.Started, maxBytes))
                parts[at++] = part;
            parts[at++] = " admission-revision " + (admission == null ? "none" : FactValueText.Number(admission.Revision)) + " issuance ";
            foreach (string part in Issuance(fact.Issuance, maxBytes))
                parts[at++] = part;
            parts[at++] = " result ";
            foreach (string part in Result(fact.Result, maxBytes))
                parts[at++] = part;
            parts[at++] = " uncertainty " + fact.Uncertainty + " fact-observations ";
            foreach (string part in Observations(fact.Observations, maxBytes))
                parts[at++] = part;
            parts[at++] = " soft-failures " + FactValueText.Number(fact.SoftFailureCount);
            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureParts(CommandFact fact)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (fact == null)
                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            CommandAdmission admission = fact.Admission;
            CommandReference reference = admission == null ? null : admission.Reference;
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            if (reference == null)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }
            else
            {
                TextAllocation child = FactValueText.MeasureQuoteParts(reference.ExecutionId);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            if (reference == null)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }
            else
            {
                TextAllocation child = FactValueText.MeasureQuoteParts(reference.AdmissionId);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureMeaning(admission == null ? null : admission.Meaning);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((admission == null ? 0 : ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters) + FactValueText.ArrayBytes(2))) + FactValueText.TextBytes((25 + (admission == null ? 4 : FactValueText.MaximumEnumCharacters))) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = FactValueText.MeasureTimeParts(admission == null ? null : admission.Started);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((admission == null ? 0 : FactValueText.TextBytes(20)) + FactValueText.TextBytes((30 + (admission == null ? 4 : 20))) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = MeasureIssuance(fact.Issuance);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureResult(fact.Result);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((32 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = MeasureObservations(fact.Observations);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(35) + FactValueText.ArrayBytes(2)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Meaning(ProtectedCommandMeaning meaning, long maxBytes)
        {
            TextAllocation allocation = MeasureMeaning(meaning);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (meaning == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( version 2 authored-id ";
            foreach (string part in FactValueText.QuoteParts(meaning.AuthoredId, maxBytes))
                parts[at++] = part;
            parts[at++] = " row " + FactValueText.Number(meaning.Row) + " intent " + meaning.Intent + " command ";
            foreach (string part in FactValueText.QuoteParts(meaning.OriginalCommand, maxBytes))
                parts[at++] = part;
            parts[at++] = " target ";
            foreach (string part in FactValueText.QuoteParts(meaning.OriginalTarget, maxBytes))
                parts[at++] = part;
            parts[at++] = " group ";
            foreach (string part in FactValueText.QuoteParts(meaning.Group, maxBytes))
                parts[at++] = part;
            parts[at++] = " page ";
            foreach (string part in FactValueText.QuoteParts(meaning.Page, maxBytes))
                parts[at++] = part;
            parts[at++] = " fields ";
            foreach (string part in Strings(meaning.OriginalFields, maxBytes))
                parts[at++] = part;
            parts[at++] = " session ";
            foreach (string part in FactValueText.QuoteParts(meaning.SessionId, maxBytes))
                parts[at++] = part;
            parts[at++] = " wait " + meaning.WaitIntent + " row-key ";
            foreach (string part in FactValueText.QuoteParts(meaning.CollectionRowKey, maxBytes))
                parts[at++] = part;
            parts[at++] = " read-selection ";
            foreach (string part in Selection(meaning.ReadSelection, maxBytes))
                parts[at++] = part;
            parts[at++] = " timeout-ticks " + FactValueText.Number(meaning.EffectiveTimeout.Ticks) + " timeout-source ";
            foreach (string part in FactValueText.QuoteParts(meaning.TimeoutSource, maxBytes))
                parts[at++] = part;
            parts[at++] = " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureMeaning(ProtectedCommandMeaning meaning)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (meaning == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(meaning.AuthoredId);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((42 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(5)));
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(meaning.OriginalCommand);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(meaning.OriginalTarget);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(meaning.Group);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(meaning.Page);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureStrings(meaning.OriginalFields);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(meaning.SessionId);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((15 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(meaning.CollectionRowKey);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureSelection(meaning.ReadSelection);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(51) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(meaning.TimeoutSource);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Selection(BrowserReadSelection value, long maxBytes)
        {
            TextAllocation allocation = MeasureSelection(value);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (value == null)
            {
                parts[at++] = "UNESTABLISHED";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( kind " + value.Kind + " key-column ";
            foreach (string part in FactValueText.QuoteParts(value.KeyColumn, maxBytes))
                parts[at++] = part;
            parts[at++] = " row-key ";
            foreach (string part in FactValueText.QuoteParts(value.RowKey, maxBytes))
                parts[at++] = part;
            parts[at++] = " columns ";
            foreach (string part in Strings(value.Columns, maxBytes))
                parts[at++] = part;
            parts[at++] = " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureSelection(BrowserReadSelection value)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (value == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((19 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(value.KeyColumn);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(value.RowKey);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureStrings(value.Columns);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Issuance(EffectIssuance issuance, long maxBytes)
        {
            TextAllocation allocation = MeasureIssuance(issuance);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (issuance == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( attempt ";
            foreach (string part in FactValueText.QuoteParts(issuance.AttemptId, maxBytes))
                parts[at++] = part;
            parts[at++] = " reason " + issuance.Reason + " justification ";
            foreach (string part in FactValueText.QuoteParts(issuance.Justification, maxBytes))
                parts[at++] = part;
            parts[at++] = " revision " + FactValueText.Number(issuance.IssuedRevision) + " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureIssuance(EffectIssuance issuance)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (issuance == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(issuance.AttemptId);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((23 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(issuance.Justification);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(32) + FactValueText.ArrayBytes(3)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Result(ObjectiveResult result, long maxBytes)
        {
            TextAllocation allocation = MeasureResult(result);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (result == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( kind " + result.Kind + " observations ";
            foreach (string part in Observations(result.Observations, maxBytes))
                parts[at++] = part;
            parts[at++] = " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureResult(ObjectiveResult result)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (result == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((21 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = MeasureObservations(result.Observations);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Observations(CommandObservations observations, long maxBytes)
        {
            TextAllocation allocation = MeasureObservations(observations);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (observations == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( provider-code ";
            foreach (string part in FactValueText.QuoteParts(observations.ProviderCode, maxBytes))
                parts[at++] = part;
            parts[at++] = " details ";
            foreach (string part in Details(observations.Details, maxBytes))
                parts[at++] = part;
            parts[at++] = " diagnostics ";
            foreach (string part in Diagnostics(observations.Diagnostics, maxBytes))
                parts[at++] = part;
            parts[at++] = " collection " + observations.DiagnosticsCollection + " polls ";
            foreach (string part in Polls(observations.Polls, maxBytes))
                parts[at++] = part;
            parts[at++] = " session ";
            foreach (string part in FactValueText.SessionParts(observations.Session, maxBytes))
                parts[at++] = part;
            parts[at++] = " effect-started ";
            foreach (string part in FactValueText.TimeParts(observations.EffectStarted, maxBytes))
                parts[at++] = part;
            parts[at++] = " effect-observed " + FactValueText.Flag(observations.EffectObserved) + " completion-observed " + FactValueText.Flag(observations.CompletionObserved) + " elapsed-ticks " + (observations.Elapsed.HasValue ? FactValueText.Number(observations.Elapsed.Value.Ticks) : "none") + " observed ";
            foreach (string part in FactValueText.TimeParts(observations.Observed, maxBytes))
                parts[at++] = part;
            parts[at++] = " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureObservations(CommandObservations observations)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (observations == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(observations.ProviderCode);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureDetails(observations.Details);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureDiagnostics(observations.Diagnostics);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((19 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = MeasurePolls(observations.Polls);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureSessionParts(observations.Session);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureTimeParts(observations.EffectStarted);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((observations.Elapsed.HasValue ? FactValueText.TextBytes(20) : 0) + FactValueText.TextBytes((73 + (observations.Elapsed.HasValue ? 20 : 4))) + FactValueText.ArrayBytes(7)));
            }

            {
                TextAllocation child = FactValueText.MeasureTimeParts(observations.Observed);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Details(ImmutableArray<CommandDetail> details, long maxBytes)
        {
            TextAllocation allocation = MeasureDetails(details);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (details.IsDefault)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "[";
            foreach (CommandDetail detail in details)
            {
                parts[at++] = " ";
                foreach (string part in Detail(detail, maxBytes))
                    parts[at++] = part;
            }

            parts[at++] = " ]";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureDetails(ImmutableArray<CommandDetail> details)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (details.IsDefault)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            foreach (CommandDetail detail in details)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = MeasureDetail(detail);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Detail(CommandDetail detail, long maxBytes)
        {
            TextAllocation allocation = MeasureDetail(detail);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (detail == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( id ";
            foreach (string part in FactValueText.QuoteParts(detail.Identity, maxBytes))
                parts[at++] = part;
            parts[at++] = " parent ";
            foreach (string part in FactValueText.QuoteParts(detail.ParentIdentity, maxBytes))
                parts[at++] = part;
            parts[at++] = " stage ";
            foreach (string part in FactValueText.QuoteParts(detail.Stage, maxBytes))
                parts[at++] = part;
            parts[at++] = " observation " + detail.Observation + " observed ";
            foreach (string part in FactValueText.TimeParts(detail.Observed, maxBytes))
                parts[at++] = part;
            parts[at++] = " cells ";
            if (detail.Cells.IsDefault)
                parts[at++] = "none";
            else
            {
                parts[at++] = "[";
                foreach (ComparisonCell cell in detail.Cells)
                {
                    parts[at++] = " ";
                    foreach (string part in Cell(cell, maxBytes))
                        parts[at++] = part;
                }

                parts[at++] = " ]";
            }

            parts[at++] = " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureDetail(CommandDetail detail)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (detail == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(detail.Identity);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(detail.ParentIdentity);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(detail.Stage);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((23 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = FactValueText.MeasureTimeParts(detail.Observed);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            if (detail.Cells.IsDefault)
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }
            else
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                foreach (ComparisonCell cell in detail.Cells)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    {
                        TextAllocation child = MeasureCell(cell);
                        fragmentCount = checked(fragmentCount + child.Count);
                        allocationBytes = checked(allocationBytes + child.Bytes);
                    }
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Cell(ComparisonCell cell, long maxBytes)
        {
            TextAllocation allocation = MeasureCell(cell);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (cell == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( row " + FactValueText.Number(cell.Row) + " column ";
            foreach (string part in FactValueText.QuoteParts(cell.Column, maxBytes))
                parts[at++] = part;
            parts[at++] = " expected ";
            foreach (string part in FactValueText.QuoteParts(cell.ProtectedExpected, maxBytes))
                parts[at++] = part;
            parts[at++] = " observation " + cell.Observation + " actual ";
            foreach (string part in FactValueText.QuoteParts(cell.ProtectedObserved, maxBytes))
                parts[at++] = part;
            parts[at++] = " matcher ";
            foreach (string part in FactValueText.QuoteParts(cell.Matcher, maxBytes))
                parts[at++] = part;
            parts[at++] = " matched " + FactValueText.Flag(cell.Matched) + " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureCell(ComparisonCell cell)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (cell == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(34) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(cell.Column);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(cell.ProtectedExpected);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((21 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(cell.ProtectedObserved);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(cell.Matcher);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(16) + FactValueText.ArrayBytes(3)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Diagnostics(ImmutableArray<ResultDiagnostic> diagnostics, long maxBytes)
        {
            TextAllocation allocation = MeasureDiagnostics(diagnostics);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (diagnostics.IsDefault)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "[";
            foreach (ResultDiagnostic item in diagnostics)
            {
                parts[at++] = " ";
                if (item == null)
                {
                    parts[at++] = "none";
                    continue;
                }

                parts[at++] = "( kind ";
                foreach (string part in FactValueText.QuoteParts(item.Kind, maxBytes))
                    parts[at++] = part;
                parts[at++] = " message ";
                foreach (string part in FactValueText.QuoteParts(item.Message, maxBytes))
                    parts[at++] = part;
                parts[at++] = " omitted-bytes " + FactValueText.Number(item.OmittedBytes) + " observed ";
                foreach (string part in FactValueText.TimeParts(item.Observed, maxBytes))
                    parts[at++] = part;
                parts[at++] = " )";
            }

            parts[at++] = " ]";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureDiagnostics(ImmutableArray<ResultDiagnostic> diagnostics)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (diagnostics.IsDefault)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            foreach (ResultDiagnostic item in diagnostics)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                if (item == null)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    continue;
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = FactValueText.MeasureQuoteParts(item.Kind);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = FactValueText.MeasureQuoteParts(item.Message);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(45) + FactValueText.ArrayBytes(3)));
                }

                {
                    TextAllocation child = FactValueText.MeasureTimeParts(item.Observed);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Polls(ImmutableArray<ResultPoll> polls, long maxBytes)
        {
            TextAllocation allocation = MeasurePolls(polls);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (polls.IsDefault)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "[";
            foreach (ResultPoll item in polls)
            {
                parts[at++] = " ";
                if (item == null)
                {
                    parts[at++] = "none";
                    continue;
                }

                parts[at++] = "( index " + FactValueText.Number(item.Index) + " satisfied " + FactValueText.Flag(item.Satisfied) + " observed ";
                foreach (string part in FactValueText.TimeParts(item.Observed, maxBytes))
                    parts[at++] = part;
                parts[at++] = " )";
            }

            parts[at++] = " ]";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasurePolls(ImmutableArray<ResultPoll> polls)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (polls.IsDefault)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            foreach (ResultPoll item in polls)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                if (item == null)
                {
                    {
                        fragmentCount = checked(fragmentCount + 1);
                        allocationBytes = checked(allocationBytes + 0);
                    }

                    continue;
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(54) + FactValueText.ArrayBytes(5)));
                }

                {
                    TextAllocation child = FactValueText.MeasureTimeParts(item.Observed);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }

                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Strings(ImmutableArray<string> values, long maxBytes)
        {
            TextAllocation allocation = MeasureStrings(values);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (values.IsDefault)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "[";
            foreach (string value in values)
            {
                parts[at++] = " ";
                foreach (string part in FactValueText.QuoteParts(value, maxBytes))
                    parts[at++] = part;
            }

            parts[at++] = " ]";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureStrings(ImmutableArray<string> values)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (values.IsDefault)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            foreach (string value in values)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                {
                    TextAllocation child = FactValueText.MeasureQuoteParts(value);
                    fragmentCount = checked(fragmentCount + child.Count);
                    allocationBytes = checked(allocationBytes + child.Bytes);
                }
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }
    }
}