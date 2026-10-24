// ◆ Builds the rule views from one committed record and the next record from a rule's proposal, stamping the committing
//   revision; decides nothing.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_CommandTransitions;
using Mega.TestExecution.Maintains_ExecutionRecord.Decides_ContinuationAndExecutionOutcome;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] the writer stamps every revision it commits: a new or replaced command fact's Revision, a new
    //   admission's Revision, a new issuance's IssuedRevision, an appended lifecycle fact's Revision (any caller value
    //   is ignored), an elected terminal's Revision and the closure's Revision. Facts already committed keep theirs.
    internal static class HistoryRevision
    {
        // [Constraint] the supported-command bound handed to the command rules (PRODUCT Bounds, inspected profile:
        //   10,000 commands per execution); fixed for every execution this format version records.
        internal const int CommandBound = 10000;

        internal static CommandsView Commands(HistoryRecord record)
        {
            return new CommandsView(record.Binding.ExecutionId, record.Revision, Present(record.Commands), record.CommandHighWater, CommandBound, record.RecordingClosure != null);
        }

        internal static CutView Cut(HistoryRecord record)
        {
            return new CutView(record.Terminal != null, record.Terminal == null ? 0 : record.Terminal.CommandCut);
        }

        internal static EndingView Ending(HistoryRecord record)
        {
            return new EndingView(record.Binding.ExecutionId, record.Revision, record.CommandHighWater, PresentEvents(record.Events), record.Terminal, record.RecordingClosure);
        }

        internal static CommandOutcomeView Outcomes(HistoryRecord record)
        {
            ImmutableArray<CommandFact> commands = Present(record.Commands);
            CommandOutcome[] outcomes = new CommandOutcome[commands.Length];
            for (int i = 0; i < commands.Length; i++)
            {
                CommandFact fact = commands[i];
                outcomes[i] = new CommandOutcome(fact.Admission.Reference.Sequence, fact.Admission.Classification, fact.Stage, fact.Result == null ? ObjectiveResultKind.Succeeded : fact.Result.Kind, fact.SoftFailureCount);
            }
            return new CommandOutcomeView(ImmutableArray.Create(outcomes));
        }

        // [Constraint] the committed fact at the reference's sequence, or null.
        internal static CommandFact Find(HistoryRecord record, CommandReference reference)
        {
            if (reference == null) return null;
            foreach (CommandFact fact in Present(record.Commands))
                if (fact.Admission.Reference.Sequence == reference.Sequence) return fact;
            return null;
        }

        // [Constraint] the proposed replacement as committed at revision: continuation and soft-failure count come
        //   from the ending decision when one was taken (RecordCommandResult), otherwise from the proposal.
        internal static CommandFact Stamp(CommandFact proposed, CommandFact previous, long revision, bool endingTaken, ContinuationKind continuation, int softFailures)
        {
            CommandAdmission admission = proposed.Admission;
            if (previous == null) admission = new CommandAdmission(admission.Reference, admission.Meaning, admission.Classification, admission.Started, revision);
            EffectIssuance issuance = proposed.Issuance;
            bool freshIssuance = issuance != null && (previous == null || previous.Issuance == null || !string.Equals(previous.Issuance.AttemptId, issuance.AttemptId));
            if (freshIssuance) issuance = new EffectIssuance(issuance.AttemptId, issuance.Reason, issuance.Justification, revision);
            return new CommandFact(admission, proposed.Stage, issuance, proposed.Result, proposed.Uncertainty, endingTaken ? continuation : proposed.Continuation, endingTaken ? softFailures : proposed.SoftFailureCount, revision);
        }

        internal static LifecycleFact Stamp(LifecycleFact fact, long revision)
        {
            return new LifecycleFact(fact.Identity, fact.Kind, fact.Boundary, fact.Observation, fact.Effect, fact.Delivery, fact.ParticipantId, fact.Participant, fact.Command, fact.Observed, fact.Source, fact.OwnClosureBegan, fact.ClosureScope, fact.ClosureTarget, fact.AuthorityEnd, revision);
        }

        internal static TerminalSnapshot Stamp(TerminalSnapshot terminal, long revision)
        {
            return new TerminalSnapshot(terminal.Identity, terminal.Outcome, terminal.CommandCut, revision, terminal.Observed, terminal.Basis);
        }

        internal static CommandRecordingClosure Stamp(CommandRecordingClosure closure, long revision)
        {
            return new CommandRecordingClosure(revision, closure.Observed);
        }

        // [Constraint] the last committed lifecycle fact with this identity, or null; a lookup for the answer only.
        internal static LifecycleFact FindEvent(HistoryRecord record, string identity)
        {
            LifecycleFact found = null;
            foreach (LifecycleFact fact in PresentEvents(record.Events))
                if (fact != null && string.Equals(fact.Identity, identity)) found = fact;
            return found;
        }

        // [Constraint] the next record with fact replacing the committed fact of its sequence, or appended after the
        //   others in sequence order, at revision.
        internal static HistoryRecord WithCommand(HistoryRecord record, CommandFact fact, long highWater, long revision)
        {
            ImmutableArray<CommandFact> commands = Present(record.Commands);
            int at = -1;
            for (int i = 0; i < commands.Length; i++) if (commands[i].Admission.Reference.Sequence == fact.Admission.Reference.Sequence) at = i;
            CommandFact[] next = new CommandFact[at < 0 ? commands.Length + 1 : commands.Length];
            for (int i = 0; i < commands.Length; i++) next[i] = commands[i];
            next[at < 0 ? commands.Length : at] = fact;
            return new HistoryRecord(record.Binding, revision, record.Activation, ImmutableArray.Create(next), Math.Max(record.CommandHighWater, highWater), record.Events, record.Terminal, record.RecordingClosure);
        }

        // [Constraint] the next record with an ending proposal's parts, each already stamped or null: the appended fact
        //   after the committed ones, the elected terminal only where none is committed, the closure likewise.
        internal static HistoryRecord WithEnding(HistoryRecord record, LifecycleFact appended, TerminalSnapshot elected, CommandRecordingClosure closure, long revision)
        {
            ImmutableArray<LifecycleFact> events = PresentEvents(record.Events);
            if (appended != null)
            {
                LifecycleFact[] next = new LifecycleFact[events.Length + 1];
                for (int i = 0; i < events.Length; i++) next[i] = events[i];
                next[events.Length] = appended;
                events = ImmutableArray.Create(next);
            }
            TerminalSnapshot terminal = record.Terminal ?? elected;
            CommandRecordingClosure recorded = record.RecordingClosure ?? closure;
            return new HistoryRecord(record.Binding, revision, record.Activation, Present(record.Commands), record.CommandHighWater, events, terminal, recorded);
        }

        private static ImmutableArray<CommandFact> Present(ImmutableArray<CommandFact> commands)
        {
            return commands.IsDefault ? ImmutableArray.Create<CommandFact>() : commands;
        }

        private static ImmutableArray<LifecycleFact> PresentEvents(ImmutableArray<LifecycleFact> events)
        {
            return events.IsDefault ? ImmutableArray.Create<LifecycleFact>() : events;
        }
    }
}
