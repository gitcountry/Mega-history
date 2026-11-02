//◆ Records the facts this line submits and scripts the fact owner's write answers, continuation and terminal.
//◆ Best-known arts: recording test double; single policy owner kept outside the subject.
//◇ Minimal sufficiency: one scripted sink replaces a real record, outcome rule and whole lifecycle.
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◆ Scripted sink only: it proves what this line protocol submits and in what order. It is not the real
    //◆ lifecycle, record or outcome rule, so no accepted summary, soft count or durable terminal claim follows
    //◆ from it. The continuation and terminal it answers are this arrangement's literals, never computed from the
    //◆ submitted facts, so the subject cannot derive its own expectation from them.
    internal sealed class ScriptedLineFactRecording : ILineFactRecording
    {
        private readonly List<RecordedAdmission> _admissions = new List<RecordedAdmission>();
        private readonly List<RecordedResult> _results = new List<RecordedResult>();
        private readonly List<RecordedUncertainty> _uncertainties = new List<RecordedUncertainty>();
        private readonly List<RecordedParticipant> _participants = new List<RecordedParticipant>();
        private readonly List<RecordedFault> _faults = new List<RecordedFault>();
        private readonly Queue<FactWriteStatus> _admitStatuses = new Queue<FactWriteStatus>();
        private readonly Queue<FactWriteStatus> _commandStatuses = new Queue<FactWriteStatus>();
        private readonly Queue<FactWriteStatus> _participantStatuses = new Queue<FactWriteStatus>();
        private readonly List<CommandAdmission> _stored = new List<CommandAdmission>();
        private readonly System.TimeProvider _time;
        private CommandAdmission _admitted;
        private int _order;

        //◆ The clock is required, not optional: this sink answers elapsed-first on the supplied cut exactly as the
        //◆ real append port does, so a submission under a lapsed cut is refused rather than quietly accepted.
        internal ScriptedLineFactRecording(System.TimeProvider time)
        {
            _time = time;
            Continuation = ContinuationKind.Continue;
            SoftFailureCount = 0;
        }

        private bool Lapsed(MonotonicCut cut)
        {
            return cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp));
        }

        //◆ What this arrangement's fact owner elects for every accepted command fact.
        internal ContinuationKind Continuation { get; set; }
        internal TerminalSnapshot Terminal { get; set; }
        internal int SoftFailureCount { get; set; }

        //◆ Set to the subject to model the real sink draining known attributed losses from inside Admit; the owed
        //◆ answer of that reentrant call is kept with the admission it preceded.
        internal ILineExecution DrainOnAdmit { get; set; }

        internal void ScriptAdmit(FactWriteStatus status) { _admitStatuses.Enqueue(status); }
        internal void ScriptCommandFact(FactWriteStatus status) { _commandStatuses.Enqueue(status); }
        internal void ScriptParticipant(FactWriteStatus status) { _participantStatuses.Enqueue(status); }

        internal RecordedAdmission[] Admissions() { return _admissions.ToArray(); }
        internal RecordedResult[] Results() { return _results.ToArray(); }
        internal RecordedUncertainty[] Uncertainties() { return _uncertainties.ToArray(); }
        internal RecordedParticipant[] Participants() { return _participants.ToArray(); }
        internal RecordedFault[] Faults() { return _faults.ToArray(); }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        {
            OwedLineFacts drained = DrainOnAdmit == null
                ? OwedLineFacts.None : DrainOnAdmit.SettleOwed(cut, cancellation);
            _order++;
            _admissions.Add(new RecordedAdmission(command, cut, drained));
            if (Lapsed(cut)) return Written(FactWriteStatus.Expired, null);
            CommandAdmission stored = Stored(command);
            //◆ A second proposal under an admission identity already stored with different canonical values
            //◆ conflicts, as a real record must. This substitute greens no submission it has not converged with.
            if (stored != null && !SameCanonicalAdmission(stored, command))
                return Written(FactWriteStatus.Conflict, null);
            FactWriteStatus status = stored != null ? FactWriteStatus.Existing : Next(_admitStatuses);
            //◆ Uncertain models a write that actually landed while its acknowledgement was lost, so an identical
            //◆ resubmission converges on Existing rather than being taken for a new admission.
            if (status == FactWriteStatus.Committed || status == FactWriteStatus.Existing
                || status == FactWriteStatus.Uncertain)
            {
                if (stored == null) _stored.Add(command);
                _admitted = command;
            }
            if (!Accepted(status)) return Written(status, null);
            return new CommandWriteAnswer(new FactWriteAnswer(status, RecordFault.None, null),
                Fact(command, CommandStage.Admitted, null, UncertaintyKind.None, null), Terminal);
        }

        private CommandAdmission Stored(CommandAdmission command)
        {
            for (int at = 0; at < _stored.Count; at++)
                if (string.Equals(_stored[at].Reference.AdmissionId, command.Reference.AdmissionId))
                    return _stored[at];
            return null;
        }

        //◆ The canonical fields a second proposal of the same authored line would change: its allocated sequence,
        //◆ its observed start, its revision, its classification and its frozen authored meaning. Compared field by
        //◆ field here so this control's expectation stays independent of the production comparison rule.
        private static bool SameCanonicalAdmission(CommandAdmission accepted, CommandAdmission proposed)
        {
            return accepted.Reference.Sequence == proposed.Reference.Sequence
                && string.Equals(accepted.Reference.ExecutionId, proposed.Reference.ExecutionId)
                && accepted.Revision == proposed.Revision
                && accepted.Classification == proposed.Classification
                && SameStart(accepted.Started, proposed.Started)
                && accepted.Meaning.Row == proposed.Meaning.Row
                && string.Equals(accepted.Meaning.AuthoredId, proposed.Meaning.AuthoredId)
                && accepted.Meaning.Intent == proposed.Meaning.Intent
                && string.Equals(accepted.Meaning.OriginalCommand, proposed.Meaning.OriginalCommand)
                && string.Equals(accepted.Meaning.OriginalTarget, proposed.Meaning.OriginalTarget)
                && string.Equals(accepted.Meaning.SessionId, proposed.Meaning.SessionId)
                && string.Equals(accepted.Meaning.ProtectedInputDigest, proposed.Meaning.ProtectedInputDigest)
                && accepted.Meaning.EffectiveTimeout == proposed.Meaning.EffectiveTimeout
                && string.Equals(accepted.Meaning.TimeoutSource, proposed.Meaning.TimeoutSource);
        }

        private static bool SameStart(ObservationTime accepted, ObservationTime proposed)
        {
            if (accepted == null || proposed == null) return accepted == proposed;
            return accepted.ReceiptTick == proposed.ReceiptTick
                && string.Equals(accepted.ClockDomain, proposed.ClockDomain);
        }

        public CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            MonotonicCut cut, CancellationToken cancellation)
        {
            _order++;
            _results.Add(new RecordedResult(command, attemptId, result, cut, _order));
            if (Lapsed(cut)) return Written(FactWriteStatus.Expired, null);
            FactWriteStatus status = Next(_commandStatuses);
            if (!Accepted(status)) return Written(status, null);
            return new CommandWriteAnswer(new FactWriteAnswer(status, RecordFault.None, null),
                Fact(_admitted, CommandStage.Completed, result, UncertaintyKind.None,
                    result == null ? null : result.Observations), Terminal);
        }

        public CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId,
            UncertaintyKind uncertainty, CommandObservations observations, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _order++;
            _uncertainties.Add(new RecordedUncertainty(command, attemptId, uncertainty, observations, cut, _order));
            if (Lapsed(cut)) return Written(FactWriteStatus.Expired, null);
            FactWriteStatus status = Next(_commandStatuses);
            if (!Accepted(status)) return Written(status, null);
            return new CommandWriteAnswer(new FactWriteAnswer(status, RecordFault.None, null),
                Fact(_admitted, CommandStage.Uncertain, null, uncertainty, observations), Terminal);
        }

        public FactWriteAnswer RecordParticipant(LifecycleFact participant, MonotonicCut cut,
            CancellationToken cancellation)
        {
            _order++;
            _participants.Add(new RecordedParticipant(participant, cut, _order));
            if (Lapsed(cut)) return new FactWriteAnswer(FactWriteStatus.Expired, RecordFault.None, null);
            return new FactWriteAnswer(Next(_participantStatuses), RecordFault.None, null);
        }

        //◆ The notification is kept exactly as received, in the submission order of this sink's other calls. The
        //◆ real owner classifies the error into a category and keeps one transient snapshot; this records every
        //◆ notification instead, so a lost or repeated one is visible, and derives no category of its own.
        public void RememberFault(System.Exception error, LifecycleFaultStep? step)
        {
            _order++;
            _faults.Add(new RecordedFault(error, step, _order));
        }

        private CommandFact Fact(CommandAdmission admission, CommandStage stage, ObjectiveResult result,
            UncertaintyKind uncertainty, CommandObservations observations)
        {
            return new CommandFact(admission, stage, null, result, uncertainty, observations, Continuation,
                SoftFailureCount, _order);
        }

        private static CommandWriteAnswer Written(FactWriteStatus status, CommandFact fact)
        {
            return new CommandWriteAnswer(new FactWriteAnswer(status, RecordFault.None, null), fact, null);
        }

        private static FactWriteStatus Next(Queue<FactWriteStatus> scripted)
        {
            return scripted.Count == 0 ? FactWriteStatus.Committed : scripted.Dequeue();
        }

        private static bool Accepted(FactWriteStatus status)
        {
            return status == FactWriteStatus.Committed || status == FactWriteStatus.Existing;
        }
    }
}
