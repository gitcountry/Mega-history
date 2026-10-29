// ◆ Admitted, Issued, Completed or Uncertain; fresh issuance only; first result wins; exact retry by meaning.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions
{
    internal sealed class CommandStages : ICommandRules
    {
        public CommandDecision Admit(CommandsView commands, CutView cut, ProtectedCommandMeaning meaning, EffectiveClassification classification, ObservationTime started)
        {
            if (!commands.Established || commands.DistinctCommandCount < 0 || meaning.OriginalFields.IsDefault || commands.Bound <= 0 || !ValidSelection(meaning)) return Refuse(RefusalExplanation.Invalid);
            int running = Math.Max(0, commands.MaximumSoftFailureCount);
            CommandFact fact = commands.Candidate;
            if (fact != null && string.Equals(fact.Admission.Meaning.AuthoredId, meaning.AuthoredId))
            {
                bool same = SameMeaning(fact.Admission.Meaning, meaning) && fact.Admission.Classification == classification;
                return same ? Existing(fact) : Refuse(RefusalExplanation.Conflict);
            }
            if (commands.RecordingClosed) return Refuse(RefusalExplanation.RecordingClosed);
            if (cut.TerminalElected) return Refuse(RefusalExplanation.Closed);
            if (commands.DistinctCommandCount >= commands.Bound) return Refuse(RefusalExplanation.CommandLimitReached);
            if (commands.HighWater == long.MaxValue || commands.Revision == long.MaxValue) return Refuse(RefusalExplanation.Invalid);
            long sequence = commands.HighWater + 1;
            CommandReference reference = new CommandReference(commands.ExecutionId, "adm-" + sequence.ToString(CultureInfo.InvariantCulture), sequence);
            CommandAdmission admission = new CommandAdmission(reference, meaning, classification, started, commands.Revision + 1);
            CommandFact admitted = new CommandFact(admission, CommandStage.Admitted, null, null, UncertaintyKind.None, null, ContinuationKind.Continue, running, commands.Revision + 1);
            return new CommandDecision(DecisionKind.Proposed, new CommandsProposal(admitted, sequence), null, RefusalExplanation.None);
        }

        public CommandDecision Issue(CommandsView commands, CutView cut, CommandReference command, string attemptId, EffectReason reason, string justification, OperationBinding actual)
        {
            if (!commands.Established || commands.DistinctCommandCount < 0) return Refuse(RefusalExplanation.Invalid);
            CommandFact fact = Find(commands, command);
            if (fact == null) return Refuse(commands.RecordingClosed ? RefusalExplanation.RecordingClosed : Unmatched(commands, command));
            ProtectedCommandMeaning meaning = fact.Admission.Meaning;
            if (fact.Issuance != null)
            {
                if (!Matches(meaning, actual)) return Refuse(RefusalExplanation.OperationMismatch);
                if (string.Equals(fact.Issuance.AttemptId, attemptId)) return Existing(fact);
                if (fact.Stage != CommandStage.Issued) return Refuse(RefusalExplanation.Foreign);
            }
            if (commands.RecordingClosed) return Refuse(RefusalExplanation.RecordingClosed);
            if (cut.TerminalElected) return Refuse(RefusalExplanation.Closed);
            if (string.IsNullOrEmpty(attemptId) || !NeedsEffect(meaning.Intent)) return Refuse(RefusalExplanation.Invalid);
            if (!Matches(meaning, actual)) return Refuse(RefusalExplanation.OperationMismatch);
            if (fact.Stage == CommandStage.Issued)
            {
                bool justified = (reason == EffectReason.ConclusiveBeforeEffect || reason == EffectReason.ProvenIdempotent) && !string.IsNullOrEmpty(justification);
                if (!justified) return Refuse(RefusalExplanation.Invalid);
            }
            else if (fact.Stage != CommandStage.Admitted) return Refuse(RefusalExplanation.Invalid);
            if (commands.Revision == long.MaxValue) return Refuse(RefusalExplanation.Invalid);
            EffectIssuance issuance = new EffectIssuance(attemptId, reason, justification, commands.Revision + 1);
            return Replace(commands, new CommandFact(fact.Admission, CommandStage.Issued, issuance, null, UncertaintyKind.None, null, fact.Continuation, fact.SoftFailureCount, commands.Revision + 1));
        }

        public CommandDecision Complete(CommandsView commands, CommandReference command, string attemptId, ObjectiveResult result)
        {
            if (!commands.Established || commands.DistinctCommandCount < 0) return Refuse(RefusalExplanation.Invalid);
            CommandFact fact = Find(commands, command);
            if (fact == null) return Refuse(commands.RecordingClosed ? RefusalExplanation.RecordingClosed : Unmatched(commands, command));
            if (result == null || result.Observations == null) return Refuse(commands.RecordingClosed ? RefusalExplanation.RecordingClosed : RefusalExplanation.Invalid);
            string issued = fact.Issuance == null ? null : fact.Issuance.AttemptId;
            if (fact.Stage == CommandStage.Completed)
            {
                if (!string.Equals(issued, attemptId)) return Refuse(RefusalExplanation.Foreign);
                return SameResult(fact.Result, result) ? Existing(fact) : Refuse(RefusalExplanation.Conflict);
            }
            if (fact.Stage == CommandStage.Uncertain)
            {
                if (!string.Equals(issued, attemptId)) return Refuse(RefusalExplanation.Foreign);
                return Refuse(commands.RecordingClosed ? RefusalExplanation.RecordingClosed : RefusalExplanation.Conflict);
            }
            if (commands.RecordingClosed) return Refuse(RefusalExplanation.RecordingClosed);
            if (NeedsEffect(fact.Admission.Meaning.Intent))
            {
                if (fact.Stage == CommandStage.Admitted && attemptId == null)
                {
                    if (!FailedBeforeIssuance(result)) return Refuse(RefusalExplanation.Invalid);
                }
                else
                {
                    if (fact.Stage != CommandStage.Issued) return Refuse(RefusalExplanation.Invalid);
                    if (!string.Equals(issued, attemptId)) return Refuse(RefusalExplanation.Foreign);
                }
            }
            else if (fact.Stage != CommandStage.Admitted || attemptId != null) return Refuse(RefusalExplanation.Invalid);
            if (commands.Revision == long.MaxValue) return Refuse(RefusalExplanation.Invalid);
            return Replace(commands, new CommandFact(fact.Admission, CommandStage.Completed, fact.Issuance, result, fact.Uncertainty, null, fact.Continuation, fact.SoftFailureCount, commands.Revision + 1));
        }

        public CommandDecision MarkUncertain(CommandsView commands, CommandReference command, string attemptId, UncertaintyKind kind, CommandObservations observations)
        {
            if (!commands.Established || commands.DistinctCommandCount < 0) return Refuse(RefusalExplanation.Invalid);
            CommandFact fact = Find(commands, command);
            if (fact == null) return Refuse(commands.RecordingClosed ? RefusalExplanation.RecordingClosed : Unmatched(commands, command));
            if (kind == UncertaintyKind.None) return Refuse(RefusalExplanation.Invalid);
            string issued = fact.Issuance == null ? null : fact.Issuance.AttemptId;
            if (fact.Stage == CommandStage.Uncertain && fact.Issuance == null)
            {
                if (!string.Equals(issued, attemptId)) return Refuse(RefusalExplanation.Foreign);
                return fact.Uncertainty != kind || !SameObservations(fact.Observations, observations) ? Refuse(RefusalExplanation.Conflict) : Existing(fact);
            }
            if (fact.Stage == CommandStage.Completed || fact.Stage == CommandStage.Uncertain)
            {
                if (fact.Issuance == null) return Refuse(RefusalExplanation.Invalid);
                if (!string.Equals(issued, attemptId)) return Refuse(RefusalExplanation.Foreign);
                if (fact.Stage == CommandStage.Uncertain && (fact.Uncertainty != kind || !SameObservations(fact.Observations, observations))) return Refuse(RefusalExplanation.Conflict);
                return Existing(fact);
            }
            if (commands.RecordingClosed) return Refuse(RefusalExplanation.RecordingClosed);
            if (IsReadOnlyBrowser(fact.Admission.Meaning.Intent))
            {
                bool route = kind == UncertaintyKind.ProviderLost || (kind == UncertaintyKind.CompletionUnobserved && observations != null);
                if (fact.Stage != CommandStage.Admitted || attemptId != null || !route) return Refuse(RefusalExplanation.Invalid);
                if (commands.Revision == long.MaxValue) return Refuse(RefusalExplanation.Invalid);
                return Replace(commands, new CommandFact(fact.Admission, CommandStage.Uncertain, null, null, kind, observations, fact.Continuation, fact.SoftFailureCount, commands.Revision + 1));
            }
            if (fact.Stage != CommandStage.Issued) return Refuse(RefusalExplanation.Invalid);
            if (!string.Equals(issued, attemptId)) return Refuse(RefusalExplanation.Foreign);
            if (commands.Revision == long.MaxValue) return Refuse(RefusalExplanation.Invalid);
            return Replace(commands, new CommandFact(fact.Admission, CommandStage.Uncertain, fact.Issuance, null, kind, observations, fact.Continuation, fact.SoftFailureCount, commands.Revision + 1));
        }

        // [Constraint] the narrow pre-issuance route's result: Failed, and its observations report no provider start,
        //   delivery or completion (consistency conditions, not evidence of no effect; the Admitted stage decides).
        private static bool FailedBeforeIssuance(ObjectiveResult result)
        {
            CommandObservations observed = result.Observations;
            return result.Kind == ObjectiveResultKind.Failed && observed.EffectStarted == null && !observed.EffectObserved && !observed.CompletionObserved;
        }

        // [Constraint] the read-only browser intents: a verification or wait performs no effect, so it has no attempt
        //   and no issuance; local configuration (SetOperationTimeout, ResetOperationTimeout) is not a provider
        //   operation and is not among them.
        private static bool IsReadOnlyBrowser(CommandIntent intent)
        {
            return intent == CommandIntent.WaitCondition || intent == CommandIntent.VerifyProperty || intent == CommandIntent.VerifyCollection;
        }

        // [Constraint] execution, sequence and admission must all name the recorded command.
        private static CommandFact Find(CommandsView commands, CommandReference command)
        {
            if (command == null || !string.Equals(command.ExecutionId, commands.ExecutionId, StringComparison.OrdinalIgnoreCase)) return null;
            CommandFact fact = commands.Candidate;
            CommandReference recorded = fact == null || fact.Admission == null ? null : fact.Admission.Reference;
            if (recorded != null && string.Equals(recorded.AdmissionId, command.AdmissionId) && recorded.Sequence == command.Sequence
                && string.Equals(recorded.ExecutionId, command.ExecutionId, StringComparison.OrdinalIgnoreCase)) return fact;
            return null;
        }

        // [Constraint] a reference naming another execution or another sequence of a known admission is Foreign; an
        //   unknown admission or a missing reference is Invalid.
        private static RefusalExplanation Unmatched(CommandsView commands, CommandReference command)
        {
            if (command == null) return RefusalExplanation.Invalid;
            if (!string.Equals(command.ExecutionId, commands.ExecutionId, StringComparison.OrdinalIgnoreCase)) return RefusalExplanation.Foreign;
            CommandFact candidate = commands.Candidate;
            if (candidate != null && candidate.Admission != null && candidate.Admission.Reference != null
                && string.Equals(candidate.Admission.Reference.AdmissionId, command.AdmissionId)) return RefusalExplanation.Foreign;
            if (commands.AdmissionIdRecorded && string.Equals(commands.AdmissionIdProbe, command.AdmissionId)) return RefusalExplanation.Foreign;
            return RefusalExplanation.Invalid;
        }

        private static bool NeedsEffect(CommandIntent intent)
        {
            return intent != CommandIntent.SetOperationTimeout && intent != CommandIntent.ResetOperationTimeout
                && intent != CommandIntent.VerifyProperty && intent != CommandIntent.VerifyCollection
                && intent != CommandIntent.WaitCondition;
        }

        private static bool Matches(ProtectedCommandMeaning admitted, OperationBinding actual)
        {
            return admitted.Intent == actual.Intent
                && string.Equals(admitted.SessionId, actual.SessionId)
                && string.Equals(admitted.OriginalTarget, actual.AuthoredTarget)
                && string.Equals(admitted.ProtectedInputDigest, actual.ProtectedInputDigest);
        }

        private static bool SameMeaning(ProtectedCommandMeaning a, ProtectedCommandMeaning b)
        {
            return string.Equals(a.AuthoredId, b.AuthoredId) && a.Row == b.Row && a.Intent == b.Intent
                && string.Equals(a.OriginalCommand, b.OriginalCommand) && string.Equals(a.OriginalTarget, b.OriginalTarget)
                && string.Equals(a.Group, b.Group) && string.Equals(a.SessionId, b.SessionId)
                && string.Equals(a.ProtectedInputDigest, b.ProtectedInputDigest) && a.WaitIntent == b.WaitIntent
                && string.Equals(a.Page, b.Page) && SameTexts(a.OriginalFields, b.OriginalFields)
                && string.Equals(a.CollectionRowKey, b.CollectionRowKey) && a.EffectiveTimeout.Ticks == b.EffectiveTimeout.Ticks
                && string.Equals(a.TimeoutSource, b.TimeoutSource) && SameSelection(a.ReadSelection, b.ReadSelection);
        }

        private static bool SameSelection(BrowserReadSelection a, BrowserReadSelection b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Kind == b.Kind && string.Equals(a.KeyColumn, b.KeyColumn)
                && string.Equals(a.RowKey, b.RowKey) && SameTexts(a.Columns, b.Columns);
        }

        private static bool ValidSelection(ProtectedCommandMeaning meaning)
        {
            BrowserReadSelection read = meaning.ReadSelection;
            if (read == null || read.Columns.IsDefault) return false;
            if (read.Kind == BrowserReadKind.TableRow)
            {
                if (meaning.Intent != CommandIntent.VerifyCollection || string.IsNullOrEmpty(read.KeyColumn)
                    || read.RowKey == null || !string.Equals(read.RowKey, meaning.CollectionRowKey)
                    || read.Columns.Length == 0) return false;
                for (int at = 0; at < read.Columns.Length; at++)
                {
                    if (string.IsNullOrEmpty(read.Columns[at])) return false;
                    for (int prior = 0; prior < at; prior++)
                        if (string.Equals(read.Columns[prior], read.Columns[at])) return false;
                }
                return true;
            }
            if (read.KeyColumn != null || read.RowKey != null || read.Columns.Length != 0) return false;
            if (meaning.Intent == CommandIntent.VerifyProperty)
                return read.Kind == BrowserReadKind.TextContent || read.Kind == BrowserReadKind.ControlValue;
            if (meaning.Intent == CommandIntent.WaitCondition)
                return read.Kind == BrowserReadKind.TextContent || read.Kind == BrowserReadKind.Visibility;
            return meaning.Intent != CommandIntent.VerifyCollection && read.Kind == BrowserReadKind.None;
        }

        private static bool SameTexts(ImmutableArray<string> a, ImmutableArray<string> b)
        {
            if (a.IsDefault || b.IsDefault) return a.IsDefault && b.IsDefault;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (!string.Equals(a[i], b[i])) return false;
            }
            return true;
        }

        private static bool SameResult(ObjectiveResult a, ObjectiveResult b)
        {
            if (a == b) return true;
            if (a == null || b == null) return false;
            return a.Kind == b.Kind && SameObservations(a.Observations, b.Observations);
        }

        private static bool SameObservations(CommandObservations a, CommandObservations b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.EffectObserved == b.EffectObserved && a.CompletionObserved == b.CompletionObserved
                && string.Equals(a.ProviderCode, b.ProviderCode) && a.DiagnosticsCollection == b.DiagnosticsCollection
                && SameSession(a.Session, b.Session) && SameTime(a.EffectStarted, b.EffectStarted) && SameSpan(a.Elapsed, b.Elapsed)
                && SameTime(a.Observed, b.Observed) && SameDetails(a.Details, b.Details) && SameDiagnostics(a.Diagnostics, b.Diagnostics)
                && SamePolls(a.Polls, b.Polls);
        }

        // [Constraint] an absent duration equals only an absent one; a known zero is a value, not an absence.
        private static bool SameSpan(TimeSpan? a, TimeSpan? b)
        {
            if (!a.HasValue || !b.HasValue) return a.HasValue == b.HasValue;
            return a.Value.Ticks == b.Value.Ticks;
        }

        private static bool SameSession(ObservedSession a, ObservedSession b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.SessionId, b.SessionId) && a.Occurrence == b.Occurrence;
        }

        private static bool SameTime(ObservationTime a, ObservationTime b)
        {
            if (a == null || b == null) return a == null && b == null;
            return string.Equals(a.ClockDomain, b.ClockDomain) && a.SourceKnown == b.SourceKnown && a.SourceTick == b.SourceTick
                && a.ReceiptTick == b.ReceiptTick && a.UtcDisposition == b.UtcDisposition && a.UtcBefore.UtcTicks == b.UtcBefore.UtcTicks
                && a.UtcAfter.UtcTicks == b.UtcAfter.UtcTicks && a.Shape == b.Shape && a.Precision.Ticks == b.Precision.Ticks;
        }

        // [Constraint] total over every admitted value: a missing (default) array equals only a missing one, and a null
        //   element (which the codecs keep) equals only a null element at the same position.
        private static bool SameDetails(ImmutableArray<CommandDetail> a, ImmutableArray<CommandDetail> b)
        {
            if (a.IsDefault || b.IsDefault) return a.IsDefault && b.IsDefault;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                CommandDetail x = a[i];
                CommandDetail y = b[i];
                if (x == null || y == null) { if (x != y) return false; continue; }
                if (!string.Equals(x.Identity, y.Identity) || !string.Equals(x.ParentIdentity, y.ParentIdentity) || !string.Equals(x.Stage, y.Stage)
                    || x.Observation != y.Observation || !SameTime(x.Observed, y.Observed) || !SameCells(x.Cells, y.Cells)) return false;
            }
            return true;
        }

        private static bool SameCells(ImmutableArray<ComparisonCell> a, ImmutableArray<ComparisonCell> b)
        {
            if (a.IsDefault || b.IsDefault) return a.IsDefault && b.IsDefault;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                ComparisonCell x = a[i];
                ComparisonCell y = b[i];
                if (x == null || y == null) { if (x != y) return false; continue; }
                if (x.Row != y.Row || !string.Equals(x.Column, y.Column) || !string.Equals(x.ProtectedExpected, y.ProtectedExpected)
                    || x.Observation != y.Observation || !string.Equals(x.ProtectedObserved, y.ProtectedObserved)
                    || !string.Equals(x.Matcher, y.Matcher) || x.Matched != y.Matched) return false;
            }
            return true;
        }

        private static bool SameDiagnostics(ImmutableArray<ResultDiagnostic> a, ImmutableArray<ResultDiagnostic> b)
        {
            if (a.IsDefault || b.IsDefault) return a.IsDefault && b.IsDefault;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                ResultDiagnostic x = a[i];
                ResultDiagnostic y = b[i];
                if (x == null || y == null) { if (x != y) return false; continue; }
                if (!string.Equals(x.Kind, y.Kind) || !string.Equals(x.Message, y.Message) || x.OmittedBytes != y.OmittedBytes || !SameTime(x.Observed, y.Observed)) return false;
            }
            return true;
        }

        private static bool SamePolls(ImmutableArray<ResultPoll> a, ImmutableArray<ResultPoll> b)
        {
            if (a.IsDefault || b.IsDefault) return a.IsDefault && b.IsDefault;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                ResultPoll x = a[i];
                ResultPoll y = b[i];
                if (x == null || y == null) { if (x != y) return false; continue; }
                if (x.Index != y.Index || x.Satisfied != y.Satisfied || !SameTime(x.Observed, y.Observed)) return false;
            }
            return true;
        }

        private static CommandDecision Replace(CommandsView commands, CommandFact replacement)
        {
            return new CommandDecision(DecisionKind.Proposed, new CommandsProposal(replacement, commands.HighWater), null, RefusalExplanation.None);
        }

        private static CommandDecision Existing(CommandFact fact)
        {
            return new CommandDecision(DecisionKind.NoChange, null, fact, RefusalExplanation.None);
        }

        private static CommandDecision Refuse(RefusalExplanation why)
        {
            return new CommandDecision(DecisionKind.Refused, null, null, why);
        }
    }
}
