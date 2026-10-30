// ◆ Builds the rule views from one committed record and the next record from a rule's proposal, stamping the committing
//   revision; decides nothing.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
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
            return new CutView(record.Terminal != null);
        }

        internal static EndingView Ending(HistoryRecord record)
        {
            return new EndingView(record.Binding.ExecutionId, record.Revision, record.CommandHighWater, PresentEvents(record.Events), record.Terminal, record.RecordingClosure);
        }

        // [Constraint] CommandOutcome is a projection of the committed CommandFact: its Reference and Uncertainty are
        //   the stored ones, unchanged. ResultKind is the stored result's kind, and null without a result (never an
        //   invented success). EndedSession is Result.Observations.Session when the admitted meaning's Intent is
        //   EndSession and the line is Completed with a Succeeded result that named a session, else null. Nothing is
        //   inferred from a boundary fact, its closure scope or any time order.
        internal static CommandOutcomeView Outcomes(HistoryRecord record)
        {
            ImmutableArray<CommandFact> commands = Present(record.Commands);
            CommandOutcome[] outcomes = new CommandOutcome[commands.Length];
            for (int i = 0; i < commands.Length; i++)
            {
                CommandFact fact = commands[i];
                ProtectedCommandMeaning meaning = fact.Admission.Meaning;
                bool ended = meaning != null && meaning.Intent == CommandIntent.EndSession && fact.Stage == CommandStage.Completed && fact.Result != null && fact.Result.Kind == ObjectiveResultKind.Succeeded;
                outcomes[i] = new CommandOutcome(fact.Admission.Reference, fact.Admission.Classification, fact.Stage, fact.Result == null ? (ObjectiveResultKind?)null : fact.Result.Kind, fact.SoftFailureCount, ended ? fact.Result.Observations.Session : null, fact.Uncertainty);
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
            return new CommandFact(admission, proposed.Stage, issuance, proposed.Result, proposed.Uncertainty, proposed.Observations, endingTaken ? continuation : proposed.Continuation, endingTaken ? softFailures : proposed.SoftFailureCount, revision);
        }

        internal static LifecycleFact Stamp(LifecycleFact fact, long revision)
        {
            return new LifecycleFact(fact.Identity, fact.Kind, fact.Boundary, fact.Observation, fact.Effect, fact.Delivery, fact.ParticipantId, fact.Participant, fact.Command, fact.Observed, fact.Source, fact.OwnClosureBegan, fact.ClosureScope, fact.ClosureTarget, fact.Session, fact.AuthorityEnd, revision);
        }

        internal static TerminalSnapshot Stamp(TerminalSnapshot terminal, long revision)
        {
            return new TerminalSnapshot(terminal.Identity, terminal.Outcome, terminal.AdmittedThroughSequence, revision, terminal.Observed, terminal.Basis);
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

        // [Constraint] the one fold of a delta onto the prior record, used by the writer to build its next record and
        //   by every reader to rebuild a committed revision: the activation from revision 1; the command replacing the
        //   committed fact of its sequence or appended after the others; the high water never lowered; the event
        //   appended; the terminal and the closure only where none is committed. record is null only before revision 1.
        internal static HistoryRecord Apply(HistoryRecord record, ExecutionBinding binding, long revision, HistoryDelta delta)
        {
            ActivationSnapshot activation = record == null ? delta.Activation : record.Activation;
            ImmutableArray<CommandFact> commands = record == null ? ImmutableArray.Create<CommandFact>() : Present(record.Commands);
            if (delta.Command != null)
            {
                int at = -1;
                for (int i = 0; i < commands.Length; i++) if (commands[i].Admission.Reference.Sequence == delta.Command.Admission.Reference.Sequence) at = i;
                CommandFact[] next = new CommandFact[at < 0 ? commands.Length + 1 : commands.Length];
                for (int i = 0; i < commands.Length; i++) next[i] = commands[i];
                next[at < 0 ? commands.Length : at] = delta.Command;
                commands = ImmutableArray.Create(next);
            }
            ImmutableArray<LifecycleFact> events = record == null ? ImmutableArray.Create<LifecycleFact>() : PresentEvents(record.Events);
            if (delta.Appended != null)
            {
                LifecycleFact[] next = new LifecycleFact[events.Length + 1];
                for (int i = 0; i < events.Length; i++) next[i] = events[i];
                next[events.Length] = delta.Appended;
                events = ImmutableArray.Create(next);
            }
            long highWater = Math.Max(record == null ? 0 : record.CommandHighWater, delta.HighWater);
            TerminalSnapshot terminal = record == null || record.Terminal == null ? delta.Terminal : record.Terminal;
            CommandRecordingClosure closure = record == null || record.RecordingClosure == null ? delta.Closure : record.RecordingClosure;
            return new HistoryRecord(binding, revision, activation, commands, highWater, events, terminal, closure);
        }

        // [Constraint] the delta of an ending decision taken on record, each part stamped with revision: the appended
        //   fact, the elected terminal only where none is committed, the closure only where none is; command and high
        //   water as given.
        internal static HistoryDelta EndingDelta(HistoryRecord record, EndingProposal proposal, CommandFact command, long highWater, long revision)
        {
            LifecycleFact appended = proposal == null || proposal.Appended == null ? null : Stamp(proposal.Appended, revision);
            TerminalSnapshot elected = proposal == null || proposal.Elected == null || record.Terminal != null ? null : Stamp(proposal.Elected, revision);
            CommandRecordingClosure closure = proposal == null || proposal.Closure == null || record.RecordingClosure != null ? null : Stamp(proposal.Closure, revision);
            return new HistoryDelta(null, command, highWater, appended, elected, closure);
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
