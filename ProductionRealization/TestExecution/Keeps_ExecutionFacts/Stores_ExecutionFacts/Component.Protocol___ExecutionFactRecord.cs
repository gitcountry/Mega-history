//◆ Scope: Appends and serves two independent fact streams, latches the first terminal and verifies staged copies.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal sealed class ExecutionFactRecord : IRecordControl,
            IRecordCommands,
            IRecordCapture,
            IRecordWork,
            IRecordRead
    {
        private readonly IRecordFiles _files;
        private readonly RecordCourseState _state;
        private readonly TimeProvider _time;
        private readonly long _maximumRowBytes;
        private IRecordFile _commandsFile;
        //◆ Invariant:    Evidence owns no handle or close obligation before an actual Evidence operation acquires it.
        private IRecordFile _evidenceFile;
        //◆ Invariant:    Lazy Evidence acquisition uses this tenure's accepted Open purpose.
        private RecordOpenPurpose _purpose;
        //◆ Invariant:    The accepted binding is immutable for this tenure and is published before Opened. Evidence can
        //◆               validate command ownership from it without Commands I/O.
        private ExecutionBinding _binding;
        //◆ Invariant:    Evidence append and locator readback use the stream's stated format.
        private RecordFormat _evidenceFormat = RecordFactPayloads.WriteFormat;
        //◆ Invariant:    Commands locator readback uses the stated format. Authored command writes require the current
        //◆               format and live admission.
        private RecordFormat _commandsFormat = RecordFactPayloads.WriteFormat;

        internal ExecutionFactRecord(IRecordFiles files, RecordCourseState state, TimeProvider time,
            long maximumRowBytes)
        {
            _files = files;
            _state = state;
            _time = time;
            _maximumRowBytes = maximumRowBytes;
        }

        //◆ Invariant:    Open authenticates Commands and restores accepted locators, activation and terminal before
        //◆               append. New Commands gets a head. Exclusive recovery can repair only an authenticated torn
        //◆               tail. Evidence acquisition stays lazy and independent.
        public RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (binding == null || binding.Root == null || string.IsNullOrEmpty(binding.Root.Identity)
                || !RecordNames.ValidExecutionId(binding.ExecutionId)
                || string.IsNullOrEmpty(binding.ActivationId))
                return Unopened(RecordOpenStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Unopened(RecordOpenStatus.Busy, RecordFault.Busy);
            try { return Acquire(binding, purpose, cut, cancellation); }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Invariant:    Close needs both slots and ends actual Evidence and owed custody before releasing Commands
        //◆               exclusion. Busy releases nothing. A never-established Evidence handle owes no close.
        public RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_state.TryBegin(RecordStream.Commands))
                return new RecordCloseAnswer(false, false, RecordFault.Busy);
            try
            {
                if (!_state.TryBegin(RecordStream.Evidence))
                    return new RecordCloseAnswer(false, false, RecordFault.Busy);
                try
                {
                    ReaderCloseAnswer owed = Drain(cut, cancellation);
                    if (owed.Status != ReaderCloseStatus.Retired)
                        return new RecordCloseAnswer(false, false, owed.Fault);
                    RecordCloseAnswer answer = Retire(_commandsFile, _evidenceFile, cut, cancellation);
                    if (!answer.CommandsClosed || !answer.EvidenceClosed) return answer;
                    _commandsFile = null;
                    _evidenceFile = null;
                    _evidenceFormat = RecordFactPayloads.WriteFormat;
                    _commandsFormat = RecordFactPayloads.WriteFormat;
                    _binding = null;
                    _state.MarkRetired();
                    return answer;
                }
                finally { _state.EndOperation(RecordStream.Evidence); }
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Duty:
        //◆   Actor:      The Record course.
        //◆   Do:         Close Evidence and establish the end of its native custody before releasing Commands
        //◆               exclusion.
        //◆ BoundInference:
        //◆   From:       Owed native work.
        //◆   Warrants:   The still-acting file remains owned and no further handle is released. A file never opened
        //◆               needs no close.
        private RecordCloseAnswer Retire(IRecordFile commands, IRecordFile evidence, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ReaderCloseAnswer evidenceClose = evidence == null
                ? new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None)
                : evidence.Close(cut, cancellation);
            if (evidenceClose.Status != ReaderCloseStatus.Retired)
                return new RecordCloseAnswer(false, false, evidenceClose.Fault);
            ReaderCloseAnswer commandsClose = commands == null
                ? new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None)
                : commands.Close(cut, cancellation);
            bool commandsClosed = commandsClose.Status == ReaderCloseStatus.Retired;
            return new RecordCloseAnswer(commandsClosed, true,
                commandsClosed ? RecordFault.None : commandsClose.Fault);
        }

        public FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null) return Answer(FactWriteStatus.Refused,
                RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return ready;
                return WriteRow(CommandFactKind.Activation, null,
                    RecordFactPayloads.BuildActivation(activation), null, cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut, CancellationToken cancellation)
        {
            if (command == null || command.Reference == null
                || string.IsNullOrEmpty(command.Reference.AdmissionId) || command.Meaning == null)
                return Rejected(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Rejected(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return new CommandWriteAnswer(ready, null, _state.Terminal);
                var fact = new CommandFact(command, CommandStage.Admitted, null, null, UncertaintyKind.None, null,
                    ContinuationKind.Continue, 0, command.Revision);
                FactWriteAnswer write = WriteRow(CommandFactKind.Admission, command.Reference.AdmissionId,
                    RecordFactPayloads.BuildCommand(CommandFactKind.Admission, fact, null), null, cut, cancellation);
                //◆ BoundInference:
                //◆   From:       Existing after an exact admission retry.
                //◆   Warrants:   The canonical digest matches the accepted row, so the rebuilt value can answer without
                //◆               another read.
                return new CommandWriteAnswer(write, Settled(write) ? fact : null, _state.Terminal);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ BoundInference:
        //◆   From:       FreshIssued.
        //◆   Warrants:   The first exact issuance was durably flushed and permits this attempt only.
        public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
            EffectReason reason, string justification,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (command == null || string.IsNullOrEmpty(command.AdmissionId) || operation == null
                || string.IsNullOrEmpty(attemptId))
                return Unissued(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Unissued(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return new IssueAnswer(Unpermitted(ready.Status), null, null, ready);
                CommandRows rows = _state.Command(command.AdmissionId);
                if (rows == null || rows.Admission == null)
                    return Unissued(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                FileIoStanding standing;
                RecordFault fault;
                //◆ Precondition: Match this execution, accepted admission, and operation before returning any
                //◆               established fact.
                CommandFact admitted = Materialize(rows.Admission, cut, cancellation, out standing, out fault);
                if (admitted == null)
                    return Unissued(WriteStatusOf(standing, fault), fault);
                if (!Names(admitted, command, operation) || !BindsThisCourse(operation.Binding))
                    return Unissued(FactWriteStatus.Refused, RecordFault.ForeignBinding);
                if (rows.Result != null)
                {
                    CommandFact settled = Materialize(rows.Result, cut, cancellation, out standing, out fault);
                    if (settled == null) return Unissued(WriteStatusOf(standing, fault), fault);
                    return new IssueAnswer(IssueStatus.ExistingResult, settled.Issuance, settled.Result,
                        Answer(FactWriteStatus.Existing, RecordFault.None));
                }
                if (rows.Issuance != null)
                {
                    CommandFact issuedEarlier = Materialize(rows.Issuance, cut, cancellation, out standing, out fault);
                    if (issuedEarlier == null) return Unissued(WriteStatusOf(standing, fault), fault);
                    return new IssueAnswer(IssueStatus.ExistingIssuance, issuedEarlier.Issuance, null,
                        Answer(FactWriteStatus.Existing, RecordFault.None));
                }
                //◆ BoundInference:
                //◆   From:       Retained uncertainty without recorded issuance.
                //◆   Warrants:   It denies fresh issuance because actual dispatch may remain unknown.
                if (rows.Uncertainty != null)
                    return new IssueAnswer(IssueStatus.Uncertain, null, null,
                        Answer(FactWriteStatus.Existing, RecordFault.None));
                var issuance = new EffectIssuance(attemptId, reason, justification, admitted.Revision);
                var fact = new CommandFact(admitted.Admission, CommandStage.Issued, issuance, null,
                    UncertaintyKind.None, null, ContinuationKind.Continue, admitted.SoftFailureCount,
                    admitted.Revision);
                FactWriteAnswer write = WriteRow(CommandFactKind.Issuance, command.AdmissionId,
                    RecordFactPayloads.BuildCommand(CommandFactKind.Issuance, fact, null), null, cut, cancellation);
                if (write.Status == FactWriteStatus.Existing)
                    return new IssueAnswer(IssueStatus.ExistingIssuance, issuance, null, write);
                if (write.Status != FactWriteStatus.Committed)
                    return new IssueAnswer(Unpermitted(write.Status), null, null, write);
                if (Lapsed(cut, cancellation)) return new IssueAnswer(IssueStatus.Expired, issuance, null, write);
                return new IssueAnswer(IssueStatus.FreshIssued, issuance, null, write);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Invariant:    A result and its proposed terminal occupy one frame. The first accepted terminal remains the
        //◆               latch.
        public CommandWriteAnswer RecordResult(CommandReference command, string attemptId, ObjectiveResult result,
            ContinuationKind continuation,
            int softFailureCount,
            TerminalProposal terminal,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (command == null || string.IsNullOrEmpty(command.AdmissionId) || result == null)
                return Rejected(FactWriteStatus.Refused, RecordFault.Invalid);
            if (terminal != null && terminal.Basis == null)
                return Rejected(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Rejected(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return new CommandWriteAnswer(ready, null, _state.Terminal);
                CommandRows rows = _state.Command(command.AdmissionId);
                if (rows == null || rows.Admission == null)
                    return Rejected(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                FileIoStanding standing;
                RecordFault fault;
                RecordRow source = rows.Issuance ?? rows.Admission;
                CommandFact accepted = Materialize(source, cut, cancellation, out standing, out fault);
                if (accepted == null) return Rejected(WriteStatusOf(standing, fault), fault);
                //◆ Precondition: Use the exact admitted command and recorded attempt if any. The terminal proposal must
                //◆               name this command's result basis.
                FactWriteAnswer named = NamesAttempt(accepted, rows, command, attemptId);
                if (named != null) return new CommandWriteAnswer(named, null, _state.Terminal);
                var fact = new CommandFact(accepted.Admission, CommandStage.Completed,
                    rows.Issuance != null ? accepted.Issuance : null, result,
                    UncertaintyKind.None, result.Observations, continuation, softFailureCount, accepted.Revision);
                TerminalSnapshot proposed = Proposed(terminal, accepted.Revision);
                FactWriteAnswer write = WriteRow(CommandFactKind.Result, command.AdmissionId,
                    RecordFactPayloads.BuildCommand(CommandFactKind.Result, fact, proposed), proposed, cut,
                    cancellation);
                return new CommandWriteAnswer(write, Settled(write) ? fact : null, _state.Terminal);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Invariant:    Uncertainty has its own slot. A later observed result can coexist, and a retained unknown
        //◆               authorizes no replay.
        public CommandWriteAnswer RecordUncertainty(CommandReference command,
            string attemptId,
            UncertaintyKind uncertainty,
            CommandObservations observations,
            ContinuationKind continuation,
            int softFailureCount,
            TerminalProposal terminal,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (command == null || string.IsNullOrEmpty(command.AdmissionId)
                || uncertainty == UncertaintyKind.None)
                return Rejected(FactWriteStatus.Refused, RecordFault.Invalid);
            if (terminal != null && terminal.Basis == null)
                return Rejected(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Rejected(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return new CommandWriteAnswer(ready, null, _state.Terminal);
                CommandRows rows = _state.Command(command.AdmissionId);
                if (rows == null || rows.Admission == null)
                    return Rejected(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                //◆ Invariant:    A new uncertainty cannot replace an accepted result. An exact retry of an existing
                //◆               uncertainty still converges.
                if (rows.Uncertainty == null && rows.Result != null)
                    return Rejected(FactWriteStatus.Conflict, RecordFault.Invalid);
                FileIoStanding standing;
                RecordFault fault;
                CommandFact accepted = Materialize(rows.Issuance ?? rows.Admission, cut, cancellation, out standing,
                    out fault);
                if (accepted == null) return Rejected(WriteStatusOf(standing, fault), fault);
                FactWriteAnswer named = NamesAttempt(accepted, rows, command, attemptId);
                if (named != null) return new CommandWriteAnswer(named, null, _state.Terminal);
                var fact = new CommandFact(accepted.Admission, CommandStage.Uncertain,
                    rows.Issuance != null ? accepted.Issuance : null, null, uncertainty, observations, continuation,
                    softFailureCount, accepted.Revision);
                TerminalSnapshot proposed = Proposed(terminal, accepted.Revision);
                FactWriteAnswer write = WriteRow(CommandFactKind.Uncertainty, command.AdmissionId,
                    RecordFactPayloads.BuildCommand(CommandFactKind.Uncertainty, fact, proposed), proposed, cut,
                    cancellation);
                return new CommandWriteAnswer(write, Settled(write) ? fact : null, _state.Terminal);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Invariant:    Lifecycle keys use their own identity. A supplied command reference must name an actual
        //◆               accepted admission.
        public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        {
            return RecordLifecycle(fact, terminal, false, cut, cancellation);
        }

        //◆ Precondition: Only the recovery entry may supply an operational Participant shape.
        private FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal, bool operational,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (fact == null || string.IsNullOrEmpty(fact.Identity))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (terminal != null && terminal.Basis == null)
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return ready;
                if (fact.Command != null)
                {
                    CommandRows rows = _state.Command(fact.Command.AdmissionId);
                    if (rows == null || rows.Admission == null)
                        return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                    FileIoStanding standing;
                    RecordFault fault;
                    CommandFact admitted = Materialize(rows.Admission, cut, cancellation, out standing, out fault);
                    if (admitted == null) return Answer(WriteStatusOf(standing, fault), fault);
                    if (!SameCommand(admitted.Admission.Reference, fact.Command))
                        return Answer(FactWriteStatus.Refused, RecordFault.ForeignBinding);
                }
                TerminalSnapshot proposed = Proposed(terminal, fact.Revision);
                FactWriteAnswer written = WriteRow(CommandFactKind.Lifecycle, fact.Identity,
                    RecordFactPayloads.BuildLifecycle(fact, proposed), proposed, operational, cut, cancellation);
                //◆ Invariant:    Read the latch under this write's own Commands slot. Ready settled every earlier
                //◆               unproved flush, so an accepted answer's latch is durable. Only that answer carries it.
                return Settled(written)
                    ? new FactWriteAnswer(written.Status, written.Fault, written.Prefix, _state.Terminal) : written;
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }


        //◆ Invariant:    Recording closure refuses new live keys and preserves exact convergence for accepted keys.
        public FactWriteAnswer CloseRecording(RecordingClosure closure,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (closure == null || string.IsNullOrEmpty(closure.Identity))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return ready;
                return WriteRow(CommandFactKind.RecordingClosed, closure.Identity,
                    RecordFactPayloads.BuildRecordingClosed(closure, null), null, cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Invariant:    A live handoff binds the Evidence result Record selects, or the caller's disclosure of an
        //◆               unestablished capture end. A recorded handoff does not establish writer release.
        public FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!LiveHandoff(handoff)) return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return ready;
                RecordRow accepted = AcceptedRow(CommandFactKind.Handoff, handoff.Identity);
                if (accepted != null) return RetriedHandoff(accepted, handoff, cut, cancellation);
                if (handoff.EvidenceFault == RecordFault.Unestablished)
                    return WriteRow(CommandFactKind.Handoff, handoff.Identity,
                        RecordFactPayloads.BuildHandoff(handoff), null, cut, cancellation);
                //◆ Invariant:    A new selection observes Evidence under its own slot, taken after Commands. Busy
                //◆               leaves the attempt owed and writes no row.
                if (!_state.TryBegin(RecordStream.Evidence))
                    return Answer(FactWriteStatus.Refused, RecordFault.Busy);
                try
                {
                    return WriteRow(CommandFactKind.Handoff, handoff.Identity,
                        RecordFactPayloads.BuildHandoff(SelectedEvidence(handoff)), null, cut, cancellation);
                }
                finally { _state.EndOperation(RecordStream.Evidence); }
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Precondition: The live caller supplies no Evidence extent. Fault None delegates the selection to Record.
        //◆               Unestablished discloses an unestablished capture end and claims no capture closure.
        private static bool LiveHandoff(HandoffFact handoff)
        {
            if (handoff == null || string.IsNullOrEmpty(handoff.Identity) || handoff.Terminal == null
                || handoff.Evidence != null)
                return false;
            return handoff.EvidenceFault == RecordFault.None
                || (handoff.EvidenceFault == RecordFault.Unestablished && handoff.Capture == null);
        }

        //◆ Invariant:    Bind the held prefix only from an established handle whose end is known and whose flush
        //◆               settled through the normal Evidence route. Otherwise bind null with Unestablished, with no
        //◆               file probe, flush or wait, and leave the Evidence standing and its debts as they were.
        private HandoffFact SelectedEvidence(HandoffFact handoff)
        {
            bool settled = _evidenceFile != null && !_state.Unestablished(RecordStream.Evidence)
                && _state.UncertainEnd(RecordStream.Evidence) == 0;
            return WithEvidence(handoff, settled ? _state.Prefix(RecordStream.Evidence) : null,
                settled ? RecordFault.None : RecordFault.Unestablished);
        }

        //◆ Invariant:    An accepted handoff answers from its own authenticated row, never from current Evidence. A
        //◆               disclosure matches only a stored null with Unestablished. A selection keeps the stored
        //◆               result. Every caller-owned field must still match. An unreadable row answers neither.
        private FactWriteAnswer RetriedHandoff(RecordRow accepted, HandoffFact handoff, MonotonicCut cut,
            CancellationToken cancellation)
        {
            FileIoStanding standing;
            RecordFault fault;
            RecordedCommand stored = MaterializeRow(accepted, cut, cancellation, out standing, out fault);
            if (stored == null) return Answer(WriteStatusOf(standing, fault), fault);
            HandoffFact bound = stored.Handoff;
            if (bound == null) return Answer(FactWriteStatus.Refused, RecordFault.Corrupt);
            if (handoff.EvidenceFault == RecordFault.Unestablished
                && (bound.Evidence != null || bound.EvidenceFault != RecordFault.Unestablished))
                return Answer(FactWriteStatus.Conflict, RecordFault.Invalid);
            return WriteRow(CommandFactKind.Handoff, handoff.Identity,
                RecordFactPayloads.BuildHandoff(WithEvidence(handoff, bound.Evidence, bound.EvidenceFault)), null,
                cut, cancellation);
        }

        private static HandoffFact WithEvidence(HandoffFact handoff, RecordPrefix evidence, RecordFault fault)
        {
            return new HandoffFact(handoff.Identity, handoff.Terminal, handoff.ForegroundCleanup, handoff.Delivery,
                handoff.Capture, evidence, fault, handoff.Host, handoff.Observed);
        }

        //◆ Scope:
        //◆   Covers:     Preserve the supplied window, frame order and declared bounds.
        //◆   Excludes:   Media verification, frame union, re-cadencing or a second catalogue.
        //◆ Precondition: A window must fit one legal row. Oversize yields Capacity; the capture owner decides any
        //◆               split.
        public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
        {
            if (window == null || string.IsNullOrEmpty(window.WindowId))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
                if (window.Command != null && !ThisExecution(window.Command))
                    return Answer(FactWriteStatus.Refused, RecordFault.ForeignBinding);
                ImmutableArray<byte> payload = RecordFactPayloads.BuildWindow(window, _maximumRowBytes);
                if (payload.IsDefault) return Answer(FactWriteStatus.Refused, RecordFault.Capacity);
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                return WriteEvidenceRow(EvidenceFactKind.Window, window.WindowId, payload, cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        //◆ Invariant:    Preserve the supplied still, its command, obligation and one frame as recorded.
        public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
        {
            if (still == null || string.IsNullOrEmpty(still.StillId))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
                if (still.Command != null && !ThisExecution(still.Command))
                    return Answer(FactWriteStatus.Refused, RecordFault.ForeignBinding);
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                return WriteEvidenceRow(EvidenceFactKind.Still, still.StillId,
                    RecordFactPayloads.BuildStill(still), cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        //◆ Invariant:    Resource measurements preserve their own dispositions and supplied quantities. Busy and
        //◆               capacity remain distinct. Process identity includes PID and birth.
        public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut, CancellationToken cancellation)
        {
            if (sample == null || string.IsNullOrEmpty(sample.TickId))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                return WriteEvidenceRow(EvidenceFactKind.ResourceSample, sample.TickId,
                    RecordFactPayloads.BuildSample(sample), cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        public bool IsEvidenceEndUnestablished()
        {
            return _state.Opened && _state.Unestablished(RecordStream.Evidence);
        }

        //◆ Invariant:    A Gap preserves its supplied kind, reason, extent and obligation without classifying opaque
        //◆               source text or inventing a command. A stated command must belong to the immutable execution
        //◆               binding. Origin may be absent or a declared source.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Validate Gap attribution against the course binding.
        //◇   Because:    The Evidence slot can refuse foreign execution without a Commands read or admission lookup.
        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        {
            if (gap == null || string.IsNullOrEmpty(gap.Identity) || !StatedOrigin(gap.Origin))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
                if (gap.Command != null && !ThisExecution(gap.Command))
                    return Answer(FactWriteStatus.Refused, RecordFault.ForeignBinding);
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                return WriteEvidenceRow(EvidenceFactKind.Gap, gap.Identity,
                    RecordFactPayloads.BuildGap(gap, _evidenceFormat), cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        private static bool StatedOrigin(EvidenceSourceKind? origin)
        {
            return !origin.HasValue || (origin.Value >= EvidenceSourceKind.BrowserFrames
                && origin.Value <= EvidenceSourceKind.FailureVideo);
        }

        //◆ Invariant:    Session diagnostics belongs to Evidence and carries no command. Capture closure leaves
        //◆               diagnostics, resource samples and ordinary gaps writable. Negative diagnostic counts are
        //◆               refused.
        public FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (diagnostics == null || string.IsNullOrEmpty(diagnostics.Identity))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (diagnostics.Received < 0 || diagnostics.Dropped < 0 || diagnostics.DroppedBytes < 0
                || diagnostics.CallbacksActing < 0)
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                return WriteEvidenceRow(EvidenceFactKind.SessionDiagnostics, diagnostics.Identity,
                    RecordFactPayloads.BuildSessionDiagnostics(diagnostics), cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        //◆ Invariant:    Capture closure keeps its supplied window, still and gap sets exactly. Every identity must
        //◆               already be accepted. The immutable seal refuses new frame-producing promises and a differing
        //◆               closure, while exact retries and later resource or generic gap observations remain eligible.
        public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation)
        {
            if (closure == null || string.IsNullOrEmpty(closure.Identity))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                if (!Recorded(EvidenceFactKind.Window, closure.WindowIds)
                    || !Recorded(EvidenceFactKind.Still, closure.StillIds)
                    || !Recorded(EvidenceFactKind.Gap, closure.GapIds))
                    return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                return WriteEvidenceRow(EvidenceFactKind.CaptureClosed, closure.Identity,
                    RecordFactPayloads.BuildCaptureClosed(closure), cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        private bool Recorded(EvidenceFactKind kind, ImmutableArray<string> identities)
        {
            if (identities.IsDefault) return true;
            for (int i = 0; i < identities.Length; i++)
            {
                string key = EvidenceKey(kind, identities[i]);
                if (key == null || string.IsNullOrEmpty(identities[i])) return false;
                if (_state.EvidenceRow(key) == null) return false;
            }
            return true;
        }

        //◆ Invariant:    Persist one supplied canonical job definition after capture closure. Its declared membership
        //◆               stays in the supplied order and Record does not recompute the union.
        private FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        {
            if (job == null || string.IsNullOrEmpty(job.JobId))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            //◆ Precondition: Every job window must be in this execution's accepted closed capture.
            if (job.WindowIds.IsDefault || job.WindowIds.Length == 0)
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                RecordRow closureRow = _state.CaptureClosureRow;
                if (closureRow == null)
                    return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                FileIoStanding standing;
                RecordFault fault;
                RecordedEvidence closed = MaterializeEvidence(closureRow, cut, cancellation, out standing, out fault);
                if (closed == null) return Answer(WriteStatusOf(standing, fault), fault);
                if (closed.Kind != EvidenceFactKind.CaptureClosed || closed.CaptureClosed == null)
                    return Answer(FactWriteStatus.Unavailable, RecordFault.Corrupt);
                ImmutableArray<string> members = closed.CaptureClosed.WindowIds;
                if (members.IsDefault) return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                for (int i = 0; i < job.WindowIds.Length; i++)
                {
                    string identity = job.WindowIds[i];
                    if (string.IsNullOrEmpty(identity))
                        return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                    int member = 0;
                    while (member < members.Length && !string.Equals(members[member], identity, StringComparison.Ordinal))
                        member++;
                    if (member == members.Length)
                        return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                }
                return WriteEvidenceRow(EvidenceFactKind.Job, job.JobId, RecordFactPayloads.BuildJob(job), cut,
                    cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        //◆ Invariant:    Each nonterminal progress observation has its own key. A job has one terminal slot across
        //◆               attempts, so a differing terminal conflicts.
        public FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut, CancellationToken cancellation)
        {
            if (progress == null || string.IsNullOrEmpty(progress.JobId))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                if (_state.EvidenceRow(EvidenceKey(EvidenceFactKind.Job, progress.JobId)) == null)
                    return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                return WriteEvidenceRow(EvidenceFactKind.JobProgress,
                    RecordFactPayloads.ProgressIdentity(progress), RecordFactPayloads.BuildProgress(progress), cut,
                    cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        //◆ Invariant:    Preserve qualified output and its content and source bindings under its own key. A named job
        //◆               must already be defined. A still can name no job.
        public FactWriteAnswer RecordArtifact(QualifiedArtifact artifact,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (artifact == null || string.IsNullOrEmpty(artifact.ArtifactId))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
                if (artifact.Command != null && !ThisExecution(artifact.Command))
                    return Answer(FactWriteStatus.Refused, RecordFault.ForeignBinding);
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                if (artifact.JobId != null
                    && _state.EvidenceRow(EvidenceKey(EvidenceFactKind.Job, artifact.JobId)) == null)
                    return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                return WriteEvidenceRow(EvidenceFactKind.QualifiedArtifact, artifact.ArtifactId,
                    RecordFactPayloads.BuildArtifact(artifact), cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        //◆ Precondition: A new frame absence must be established and name a completed job. Existing facts retain their
        //◆               original absence or failure meaning.
        public FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut, CancellationToken cancellation)
        {
            if (absence == null || string.IsNullOrEmpty(absence.FrameId)
                || string.IsNullOrEmpty(absence.CompletedJobId))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
                FactWriteAnswer ready = EvidenceReady(cut, cancellation);
                if (ready != null) return ready;
                RecordRow terminal = _state.EvidenceRow(
                    ProgressKey("t" + absence.CompletedJobId, null));
                if (terminal == null) return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                FileIoStanding standing;
                RecordFault fault;
                RecordedEvidence settled = MaterializeEvidence(terminal, cut, cancellation, out standing, out fault);
                if (settled == null) return Answer(WriteStatusOf(standing, fault), fault);
                if (settled.JobProgress == null || settled.JobProgress.Standing != JobStanding.Completed)
                    return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                if (absence.Absence != Disposition.Absent
                    && _state.EvidenceRow(EvidenceKey(EvidenceFactKind.InputAbsence, absence.FrameId)) == null)
                    return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
                return WriteEvidenceRow(EvidenceFactKind.InputAbsence, absence.FrameId,
                    RecordFactPayloads.BuildAbsence(absence), cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        //◆ Invariant:    Authenticate the accepted Evidence row with two bounded reads at its locator and decode it
        //◆               under the stream's stated format.
        //◆ Precondition: The caller holds the Evidence write handle through EvidenceReady. An accepted locator
        //◆               established by a read-only seal does not establish that handle.
        private RecordedEvidence MaterializeEvidence(RecordRow row, MonotonicCut cut, CancellationToken cancellation,
            out FileIoStanding standing, out RecordFault fault)
        {
            standing = FileIoStanding.Completed;
            fault = RecordFault.None;
            FileReadAnswer head = _evidenceFile.ReadAt(row.Offset, RecordFraming.HeadBytes, cut, cancellation);
            if (head.Standing != FileIoStanding.Completed) { standing = ReadStop(head, out fault); return null; }
            FileReadAnswer tail = _evidenceFile.ReadAt(row.Offset + RecordFraming.HeadBytes,
                row.PayloadLength + RecordFraming.DigestBytes, cut, cancellation);
            if (tail.Standing != FileIoStanding.Completed) { standing = ReadStop(tail, out fault); return null; }
            FrameScan frame = RecordFraming.AuthenticateRow(head.Bytes, tail.Bytes, row, _maximumRowBytes);
            if (frame.Outcome != FrameScanOutcome.Frame)
            { standing = FileIoStanding.Failed; fault = DamageFault(frame.Outcome); return null; }
            RecordedEvidenceDecode decoded = RecordFactPayloads.DecodeEvidence(frame.Payload, frame.Sequence,
                _evidenceFormat);
            if (!decoded.Valid) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
            return decoded.Fact;
        }

        //◆ Precondition: Recovered writes require the tenure's accepted recovery purpose and actual single-writer
        //◆               exclusion.
        //◆ BoundInference:
        //◆   From:       Accepted recovery authority.
        //◆   Warrants:   This tenure owns writer exclusion at the accepted binding.
        //◆               No authority is inferred from a timeout, heartbeat or missing reply.
        private FactWriteAnswer Recovering()
        {
            if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (_purpose != RecordOpenPurpose.Recovery)
                return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
            return null;
        }

        //◆ Invariant:    Existing-only acquisition shares this course's Evidence establishment and differs only by
        //◆               refusing to create and by refusing a stream with no authenticated head. The caller's
        //◆               exclusion and pre-Close law is the offer's; this owner checks its own purpose and end state
        //◆               and answers from state alone while it already holds the handle.
        public RecordOpenStatus EstablishExistingEvidence(MonotonicCut cut, CancellationToken cancellation,
            out RecordFault fault)
        {
            fault = RecordFault.None;
            if (!_state.TryBegin(RecordStream.Evidence)) return Unacquired(RecordFault.Busy, out fault);
            try
            {
                if (!_state.Opened) return Unacquired(RecordFault.Closed, out fault);
                if (_purpose != RecordOpenPurpose.Recovery)
                    return Unacquired(RecordFault.PrerequisiteMissing, out fault);
                if (_state.Finalized && _evidenceFile == null) return Unacquired(RecordFault.Closed, out fault);
                if (_state.Unestablished(RecordStream.Evidence)
                    || _state.UncertainEnd(RecordStream.Evidence) != 0)
                    return Unacquired(RecordFault.Unestablished, out fault);
                if (_evidenceFile != null) return RecordOpenStatus.Opened;
                FileIoStanding standing = Acquired(false, cut, cancellation, out fault);
                return standing == FileIoStanding.Completed
                    ? RecordOpenStatus.Opened
                    : OpenStatusOf(standing, fault);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        private static RecordOpenStatus Unacquired(RecordFault refused, out RecordFault fault)
        {
            fault = refused;
            return OpenStatusOf(FileIoStanding.Failed, refused);
        }

        //◆ Invariant:    A recovered lifecycle observation retains its own proposal. Exact retry converges, changed
        //◆               payload conflicts, and the accepted first terminal remains latched.
        public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? RecordLifecycle(fact, terminal, InertParticipantObservation(fact, terminal), cut,
                cancellation);
        }

        //◆ Precondition: An operational Participant names the runtime host or shared video worker with its own
        //◆               identity, exit or absence. It carries no command, effect, delivery, own closure, terminal or
        //◆               session. An absence carries no source coordinate.
        private static bool InertParticipantObservation(LifecycleFact fact, TerminalProposal terminal)
        {
            if (fact == null || terminal != null || fact.Kind != LifecycleFactKind.Participant) return false;
            if (fact.Boundary != BoundaryKind.RuntimeHost && fact.Boundary != BoundaryKind.SharedVideoWorker)
                return false;
            if (fact.Observation != BoundaryObservationKind.ProcessIdentityObserved
                && fact.Observation != BoundaryObservationKind.ProcessExitObserved
                && fact.Observation != BoundaryObservationKind.ProcessNotPresent)
                return false;
            if (fact.Participant == null || fact.Participant.Pid <= 0
                || fact.Participant.StartTime == default(DateTimeOffset))
                return false;
            if (fact.Command != null || fact.Effect != ObservedEffect.None
                || fact.Delivery != TerminalDeliveryStanding.None)
                return false;
            if (fact.OwnClosureBegan != null || fact.ClosureScope != OwnClosureScope.None
                || fact.ClosureTarget != null || fact.Session != null)
                return false;
            return fact.Observation != BoundaryObservationKind.ProcessNotPresent || fact.Source == null;
        }

        public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? CloseCapture(closure, cut, cancellation);
        }

        public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? CloseRecording(closure, cut, cancellation);
        }

        public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? DefineJob(job, cut, cancellation);
        }

        public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? BindSuppliedHandoff(handoff, cut, cancellation);
        }

        //◆ Invariant:    The recovered handoff binds the supplied Evidence extent only when it is the accepted one.
        //◆               Null requires an honest Evidence fault or the lawful absent shape, as applicable. A recorded
        //◆               handoff does not establish writer release.
        private FactWriteAnswer BindSuppliedHandoff(HandoffFact handoff, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (handoff == null || string.IsNullOrEmpty(handoff.Identity) || handoff.Terminal == null)
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (handoff.Evidence != null && handoff.Evidence.Stream != RecordStream.Evidence)
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return ready;
                //◆ Invariant:    An exact handoff retry converges before judging the presently held Evidence extent.
                if (AcceptedRow(CommandFactKind.Handoff, handoff.Identity) == null && handoff.Evidence != null
                    && !SamePrefix(_state.Prefix(RecordStream.Evidence), handoff.Evidence))
                    return Answer(FactWriteStatus.Conflict, RecordFault.ForeignBinding);
                return WriteRow(CommandFactKind.Handoff, handoff.Identity,
                    RecordFactPayloads.BuildHandoff(handoff), null, cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Invariant:    Finalize holds both slots and fixes the stable Evidence extent against later appends. The
        //◆               acknowledgment is the current Commands prefix; readers bind to ReadSources.FinalizedCommands.
        //◆ Invariant:    Finalize names the accepted terminal basis without proposing another outcome. Evidence
        //◆               completeness remains independent of automation outcome.
        public FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut, CancellationToken cancellation)
        {
            if (finalized == null || string.IsNullOrEmpty(finalized.Identity) || finalized.Terminal == null
                || (finalized.Evidence != null && finalized.Evidence.Stream != RecordStream.Evidence))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                if (!_state.TryBegin(RecordStream.Evidence)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
                try
                {
                    FactWriteAnswer ready = Ready(cut, cancellation);
                    if (ready != null) return ready;
                    //◆ Invariant:    Settle any unproved Evidence flush without creating a stream before binding a
                    //◆               durable extent.
                    if (_state.Unestablished(RecordStream.Evidence))
                        return Answer(FactWriteStatus.Unavailable, RecordFault.Unestablished);
                    if (_evidenceFile != null)
                    {
                        FactWriteAnswer settled = Settle(RecordStream.Evidence, _evidenceFile, cut, cancellation);
                        if (settled != null) return settled;
                    }
                    //◆ Invariant:    Exact Finalize retry answers from the accepted row before any seal read, including
                    //◆               when the origin Evidence was removed afterward.
                    if (AcceptedRow(CommandFactKind.Finalized, finalized.Identity) == null)
                    {
                        FactWriteAnswer bound = SealExistingEvidence(finalized.Evidence, cut, cancellation);
                        if (bound != null) return bound;
                        FactWriteAnswer owed = Finalizable(finalized);
                        if (owed != null) return owed;
                    }
                    return WriteRow(CommandFactKind.Finalized, finalized.Identity,
                        RecordFactPayloads.BuildFinalized(finalized), null, cut, cancellation);
                }
                finally { _state.EndOperation(RecordStream.Evidence); }
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Precondition: Finalization requires closed recording, the exact accepted terminal basis and matching
        //◆               accepted Evidence or lawful absence. Complete additionally requires an Evidence prefix and
        //◆               accepted capture closure.
        //◆ Scope:
        //◆   Covers:     Refuse a Finalized fact contradicted by the Record's bytes.
        //◆   Excludes:   The separate pure coverage policy decision.
        private FactWriteAnswer Finalizable(FinalizedFact finalized)
        {
            if (_state.Finalized) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (!_state.RecordingClosed) return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
            TerminalSnapshot accepted = _state.Terminal;
            if (accepted == null || accepted.Basis == null)
                return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
            if (finalized.Terminal.Kind != accepted.Basis.Kind
                || !string.Equals(finalized.Terminal.FactId, accepted.Basis.FactId))
                return Answer(FactWriteStatus.Refused, RecordFault.ForeignBinding);
            //◆ Invariant:    The supplied Evidence extent must match the accepted course extent before that extent can
            //◆               populate the finalized latch.
            RecordPrefix evidence = _state.Prefix(RecordStream.Evidence);
            if (evidence == null
                ? finalized.Evidence != null
                : !SamePrefix(evidence, finalized.Evidence))
                return Answer(FactWriteStatus.Conflict, RecordFault.ForeignBinding);
            if (finalized.Completeness == EvidenceCompleteness.Complete && (evidence == null
                || !_state.CaptureClosed))
                return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
            return null;
        }

        //◆ Scope:        Authenticate the whole current Evidence extent through a drained read-only acquisition denying
        //◆               writers. It creates no file, appends no bytes and repairs no torn tail.
        //◆ Precondition: The supplied extent must equal the whole current physical extent. A historical shorter prefix
        //◆               cannot seal later committed Evidence.
        //◆ Invariant:    A release that remains owed blocks the seal and retains the exact handle for a later drain.
        private FactWriteAnswer SealExistingEvidence(RecordPrefix supplied, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (supplied == null || _evidenceFile != null || _state.Prefix(RecordStream.Evidence) != null)
                return null;
            CutEnd ending = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (ending != CutEnd.None)
                return Answer(ending == CutEnd.Expired ? FactWriteStatus.Expired : FactWriteStatus.Cancelled,
                    RecordFault.None);
            if (Drain(cut, cancellation).Status != ReaderCloseStatus.Retired)
                return Answer(FactWriteStatus.Unavailable, RecordFault.Unestablished);
            ExecutionBinding binding = _binding;
            IRecordFile file;
            FileOpenAnswer opened = _files.OpenRead(binding.Root, binding, RecordStream.Evidence, true, cut,
                cancellation, out file);
            if (opened.Standing != FileIoStanding.Completed)
                return Answer(WriteStatusOf(opened.Standing, opened.Fault), opened.Fault);
            if (opened.Length != supplied.End)
            {
                Release(file, cut, cancellation);
                return Answer(FactWriteStatus.Conflict, RecordFault.ForeignBinding);
            }
            FileIoStanding standing;
            RecordFault fault;
            RecordPrefix actual = Scan(file, binding, RecordStream.Evidence, supplied.End, true, cut,
                cancellation, out standing, out fault, out _, out _, out _);
            ReaderCloseAnswer released = Release(file, cut, cancellation);
            if (actual == null) return Answer(WriteStatusOf(standing, fault), fault);
            if (released.Status != ReaderCloseStatus.Retired)
                return Answer(FactWriteStatus.Unavailable, RecordFault.Unestablished);
            if (!SamePrefix(actual, supplied))
                return Answer(FactWriteStatus.Conflict, RecordFault.ForeignBinding);
            _state.AcceptPrefix(actual);
            return null;
        }

        //◆ Invariant:    Keep publication reports by their own identities and scopes. A configured copy cannot replace
        //◆               local standing.
        //◆ Scope:
        //◆   Covers:     Record a reported publication.
        //◆   Excludes:   Copying or verifying destination bytes.
        public FactWriteAnswer RecordPublication(PublicationFact publication,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (publication == null || string.IsNullOrEmpty(publication.Identity)
                || publication.Commands == null || publication.Commands.Stream != RecordStream.Commands
                || (publication.Evidence != null && publication.Evidence.Stream != RecordStream.Evidence))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            if (!_state.TryBegin(RecordStream.Commands)) return Answer(FactWriteStatus.Refused, RecordFault.Busy);
            try
            {
                FactWriteAnswer ready = Ready(cut, cancellation);
                if (ready != null) return ready;
                if (AcceptedRow(CommandFactKind.Publication, publication.Identity) == null)
                {
                    if (!_state.Finalized) return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                    if (!SamePrefix(_state.FinalizedCommands, publication.Commands))
                        return Answer(FactWriteStatus.Conflict, RecordFault.ForeignBinding);
                    //◆ Invariant:    Publication compares against both extents latched from the finalized row,
                    //◆               including its lawful null Evidence. A reopened course's lazy Evidence prefix is
                    //◆               not authority.
                    RecordPrefix evidence = _state.FinalizedEvidence;
                    if (evidence == null
                        ? publication.Evidence != null
                        : !SamePrefix(evidence, publication.Evidence))
                        return Answer(FactWriteStatus.Conflict, RecordFault.ForeignBinding);
                }
                return WriteRow(CommandFactKind.Publication, publication.Identity,
                    RecordFactPayloads.BuildPublication(publication), null, cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Scope:
        //◆   Covers:     Copy one binding's accepted pair at a caller-owned stage and revalidate the exact bytes. Hold
        //◆               both course slots while the copy acts.
        //◆   Excludes:   Artifact membership and payload copying.
        public SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (!Stageable(commands, evidence, stage))
                return new SourceRead(RecordReadStatus.Refused, RecordFault.Invalid, null, null, null, null);
            if (!_state.TryBegin(RecordStream.Commands))
                return new SourceRead(RecordReadStatus.Unavailable, RecordFault.Busy, null, null, null, null);
            try
            {
                if (!_state.TryBegin(RecordStream.Evidence))
                    return new SourceRead(RecordReadStatus.Unavailable, RecordFault.Busy, null, null, null, null);
                try
                {
                    RecordFault fault;
                    RecordReadStatus status;
                    RecordPrefix copiedCommands = Staged(commands, RecordStream.Commands, stage, cut, cancellation,
                        out status, out fault);
                    if (copiedCommands == null) return new SourceRead(status, fault, null, null, null, null);
                    if (evidence == null)
                        return new SourceRead(RecordReadStatus.Read, RecordFault.Missing, copiedCommands, null, null,
                            null);
                    RecordPrefix copiedEvidence = Staged(evidence, RecordStream.Evidence, stage, cut, cancellation,
                        out status, out fault);
                    if (copiedEvidence == null)
                        return new SourceRead(status, fault, copiedCommands, null, null, null);
                    //◆ BoundInference:
                    //◆   From:       A successful raw copy.
                    //◆   Warrants:   It proves the requested extents at the stage. A caller needing Finalized derives
                    //◆               it through ReadSources at that root.
                    return new SourceRead(RecordReadStatus.Read, RecordFault.None, copiedCommands, copiedEvidence,
                        null, null);
                }
                finally { _state.EndOperation(RecordStream.Evidence); }
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Precondition: Commands and optional Evidence must belong to one accepted original binding, compared as the
        //◆               reader binds a head: origin root and activation exactly, execution with ASCII case aliasing.
        //◆               Equal identity strings under two different origins are two bindings, not one. The caller
        //◆               names a stage distinct from the origin.
        private static bool Stageable(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage)
        {
            if (stage == null || string.IsNullOrEmpty(stage.Identity)) return false;
            if (commands == null || commands.Stream != RecordStream.Commands || commands.Binding == null
                || commands.Binding.Root == null || string.IsNullOrEmpty(commands.Binding.Root.Identity)
                || !RecordNames.ValidExecutionId(commands.Binding.ExecutionId)) return false;
            if (string.Equals(stage.Identity, commands.Binding.Root.Identity,
                StringComparison.OrdinalIgnoreCase)) return false;
            if (evidence == null) return true;
            return evidence.Stream == RecordStream.Evidence
                && SameBinding(evidence.Binding, commands.Binding);
        }

        //◆ Invariant:    Validate the supplied prefix at the origin, copy exactly its bytes and verify the result at
        //◆               the stage. An existing exact file is reused untouched.
        private RecordPrefix Staged(RecordPrefix prefix, RecordStream stream, StorageRoot stage, MonotonicCut cut,
            CancellationToken cancellation, out RecordReadStatus status, out RecordFault fault)
        {
            fault = RecordFault.None;
            IRecordFile source;
            status = Bind(prefix.Binding.Root, prefix, stream, cut, cancellation, out source, out fault, out _);
            if (status != RecordReadStatus.Read) return null;
            try
            {
                var staged = new ExecutionBinding(stage, prefix.Binding.ExecutionId, prefix.Binding.ActivationId);
                IRecordFile destination;
                FileOpenAnswer opened = _files.Open(staged, stream, _purpose, true, cut, cancellation,
                    out destination);
                if (opened.Standing != FileIoStanding.Completed)
                {
                    fault = opened.Fault;
                    status = ReadStatusOf(opened.Standing, opened.Fault);
                    return null;
                }
                try
                {
                    if (opened.Length != 0 && opened.Length != prefix.End)
                    {
                        //◆ Duty:
                        //◆   Actor:      The stage owner.
                        //◆   Do:         Remove the incomplete or foreign stage before retrying. Record neither extends
                        //◆               nor truncates it.
                        fault = RecordFault.ForeignBinding;
                        status = RecordReadStatus.Changed;
                        return null;
                    }
                    if (opened.Length == 0 && !Transcribe(source, destination, prefix.End, cut, cancellation,
                        out status, out fault)) return null;
                }
                finally { Release(destination, cut, cancellation); }
            }
            finally { Release(source, cut, cancellation); }
            IRecordFile verifying;
            RecordFault verifyFault;
            RecordReadStatus verified = Bind(stage, prefix, stream, cut, cancellation, out verifying,
                out verifyFault, out _);
            if (verified != RecordReadStatus.Read)
            {
                status = verified;
                fault = verifyFault;
                return null;
            }
            Release(verifying, cut, cancellation);
            status = RecordReadStatus.Read;
            fault = RecordFault.None;
            return prefix;
        }

        //◆ Invariant:    Copy exactly [0, End) one frame at a time under the original cut. Never stage a newer source
        //◆               tail.
        private bool Transcribe(IRecordFile source, IRecordFile destination, long end, MonotonicCut cut,
            CancellationToken cancellation, out RecordReadStatus status, out RecordFault fault)
        {
            status = RecordReadStatus.Read;
            fault = RecordFault.None;
            long at = 0;
            while (at < end)
            {
                FileReadAnswer head = source.ReadAt(at, RecordFraming.HeadBytes, cut, cancellation);
                if (head.Standing != FileIoStanding.Completed)
                { status = StoppedRead(head, out fault); return false; }
                FrameHeadScan scan = RecordFraming.ScanHead(head.Bytes, _maximumRowBytes);
                if (scan.Outcome != FrameScanOutcome.Frame || at + RecordFraming.FrameBytes(scan.PayloadLength) > end)
                {
                    fault = scan.Outcome == FrameScanOutcome.Incomplete
                        ? RecordFault.IncompleteTail : RecordFault.Corrupt;
                    status = ReadStatusOf(FileIoStanding.Failed, fault);
                    return false;
                }
                FileReadAnswer tail = source.ReadAt(at + RecordFraming.HeadBytes,
                    scan.PayloadLength + RecordFraming.DigestBytes, cut, cancellation);
                if (tail.Standing != FileIoStanding.Completed)
                { status = StoppedRead(tail, out fault); return false; }
                FileWriteAnswer appended = destination.Append(Framed(head.Bytes, tail.Bytes), cut, cancellation);
                if (appended.Standing != FileIoStanding.Completed)
                {
                    fault = appended.Standing == FileIoStanding.Failed ? appended.Fault : RecordFault.None;
                    status = appended.Standing == FileIoStanding.Expired ? RecordReadStatus.Expired
                        : appended.Standing == FileIoStanding.Cancelled ? RecordReadStatus.Cancelled
                        : RecordReadStatus.Unavailable;
                    return false;
                }
                at = at + RecordFraming.FrameBytes(scan.PayloadLength);
            }
            FileWriteAnswer flushed = destination.FlushThrough(end, cut, cancellation);
            if (flushed.Flushed) return true;
            fault = flushed.Fault == RecordFault.None ? RecordFault.IoFailure : flushed.Fault;
            status = RecordReadStatus.Unavailable;
            return false;
        }

        private static ImmutableArray<byte> Framed(ImmutableArray<byte> head, ImmutableArray<byte> tail)
        {
            byte[] frame = new byte[head.Length + tail.Length];
            for (int i = 0; i < head.Length; i++) frame[i] = head[i];
            for (int i = 0; i < tail.Length; i++) frame[head.Length + i] = tail[i];
            return ImmutableArray.Create(frame);
        }

        //◆ Invariant:    Expiry and withdrawal remain distinct and carry no additional read fault. File failure keeps
        //◆               its own fault.
        private static RecordReadStatus StoppedRead(FileReadAnswer read, out RecordFault fault)
        {
            if (read.Standing == FileIoStanding.Expired) { fault = RecordFault.None; return RecordReadStatus.Expired; }
            if (read.Standing == FileIoStanding.Cancelled)
            { fault = RecordFault.None; return RecordReadStatus.Cancelled; }
            fault = read.Fault == RecordFault.None ? RecordFault.IoFailure : read.Fault;
            return RecordReadStatus.Unavailable;
        }

        public ActivationRead ReadActivation(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (binding == null) return new ActivationRead(RecordReadStatus.Refused, RecordFault.Invalid, null, null);
            return ReadHeader(readRoot, binding, binding.ExecutionId, cut, cancellation);
        }

        //◆ Invariant:    Discover the authenticated binding for the requested execution folder without creating a
        //◆               header. The source retains its original provenance.
        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        {
            return ReadHeader(root, null, executionId, cut, cancellation);
        }

        public string ExecutionFolderKey(string executionId)
        {
            return RecordNames.ValidExecutionId(executionId) ? RecordNames.FolderName(executionId) : null;
        }

        //◆ Invariant:    The combined read preserves valid Commands beside missing or damaged Evidence and
        //◆               distinguishes absence from an empty source. The same Commands walk derives the Finalized fact
        //◆               and its stable post-row extent, independent of later operational tail.
        public SourceRead ReadSources(StorageRoot readRoot,
            ExecutionBinding binding,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (binding == null) return new SourceRead(RecordReadStatus.Refused, RecordFault.Invalid, null, null,
                null, null);
            FileIoStanding commandsStanding;
            RecordFault commandsFault;
            ScanFacts settled;
            RecordPrefix commands = ReadPrefix(readRoot, binding, RecordStream.Commands, cut, cancellation,
                out commandsStanding, out commandsFault, out settled, out ReaderCloseAnswer commandsClose);
            if (commands == null)
                return new SourceRead(ReadStatusOf(commandsStanding, commandsFault), commandsFault,
                    null, null, null, null, commandsClose);
            FinalizedFact finalized = settled.Finalized;
            RecordPrefix boundary = settled.FinalizedCommands;
            FileIoStanding evidenceStanding;
            RecordFault evidenceFault;
            ScanFacts ignored;
            RecordPrefix evidence = ReadPrefix(readRoot, binding, RecordStream.Evidence, cut, cancellation,
                out evidenceStanding, out evidenceFault, out ignored, out ReaderCloseAnswer evidenceClose);
            if (evidence != null)
                return new SourceRead(RecordReadStatus.Read, RecordFault.None, commands, evidence, finalized,
                    boundary, evidenceClose);
            if (evidenceStanding == FileIoStanding.Expired || evidenceStanding == FileIoStanding.Cancelled)
                return new SourceRead(ReadStatusOf(evidenceStanding, evidenceFault), evidenceFault, commands, null,
                    finalized, boundary, evidenceClose);
            if (evidenceFault == RecordFault.Missing)
                return new SourceRead(RecordReadStatus.Read, RecordFault.Missing, commands, null, finalized,
                    boundary, evidenceClose);
            if (evidenceFault == RecordFault.IncompleteTail)
                return new SourceRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, commands, null,
                    finalized, boundary, evidenceClose);
            return new SourceRead(RecordReadStatus.Unavailable, evidenceFault, commands, null, finalized, boundary, evidenceClose);
        }

        //◆ BoundInference:
        //◆   From:       WriterExcluded at the original Commands path.
        //◆   Warrants:   Actual deny-writer exclusion was acquired. PrerequisiteMissing means that verified prefix
        //◆               carries no handoff. Either answer names that extent's first accepted terminal, if any.
        //◆               Release is never inferred from a report or copied bytes.
        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (binding == null || binding.Root == null || commands == null || commands.Binding == null
                || commands.Stream != RecordStream.Commands || commands.End < 0)
                return new ReleaseRead(ReleaseReadStatus.Refused, RecordFault.Invalid, null, null);
            if (Drain(cut, cancellation).Status != ReaderCloseStatus.Retired)
                return new ReleaseRead(ReleaseReadStatus.Unavailable, RecordFault.Unestablished, null, null);
            IRecordFile file;
            FileOpenAnswer opened = _files.OpenRead(binding.Root, binding, RecordStream.Commands, true, cut,
                cancellation, out file);
            if (opened.Standing != FileIoStanding.Completed)
                return new ReleaseRead(ReleaseStatusOf(opened.Standing, opened.Fault), opened.Fault, null, null);
            FileIoStanding standing;
            RecordFault fault;
            ScanFacts facts;
            RecordPrefix actual = Scan(file, binding, RecordStream.Commands, commands.End, false, cut,
                cancellation, out standing, out fault, out facts, out _, out _);
            Release(file, cut, cancellation);
            if (actual == null) return new ReleaseRead(ReleaseStatusOf(standing, fault), fault, null, null);
            if (!SamePrefix(actual, commands))
                return new ReleaseRead(ReleaseReadStatus.Refused, RecordFault.ForeignBinding, null, actual);
            if (facts.Handoff == null)
                return new ReleaseRead(ReleaseReadStatus.WriterExcluded, RecordFault.PrerequisiteMissing, null,
                    actual, facts.AcceptedTerminal);
            return new ReleaseRead(ReleaseReadStatus.WriterExcluded, RecordFault.None, facts.Handoff, actual,
                facts.AcceptedTerminal);
        }

        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix, out ICommandFactReader reader,
            MonotonicCut cut, CancellationToken cancellation)
        {
            reader = null;
            IRecordFile file;
            RecordFault ignoredFault;
            RecordReadStatus bound = Bind(readRoot, prefix, RecordStream.Commands, cut, cancellation, out file,
                out ignoredFault, out _);
            if (bound != RecordReadStatus.Read) return bound;
            reader = new CommandReader(file, prefix, _maximumRowBytes);
            return RecordReadStatus.Read;
        }

        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix, out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close,
            MonotonicCut cut, CancellationToken cancellation)
        {
            reader = null;
            IRecordFile file;
            RecordReadStatus bound = Bind(readRoot, prefix, RecordStream.Evidence, cut, cancellation, out file,
                out fault, out close);
            if (bound != RecordReadStatus.Read) return bound;
            reader = new EvidenceReader(file, prefix, _maximumRowBytes);
            return RecordReadStatus.Read;
        }

        private RecordOpenAnswer Acquire(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (_state.Opened) return Unopened(RecordOpenStatus.Refused, RecordFault.Invalid);
            if (Drain(cut, cancellation).Status != ReaderCloseStatus.Retired)
                return Unopened(RecordOpenStatus.Unavailable, RecordFault.Unestablished);
            IRecordFile commandsFile;
            FileOpenAnswer commandsOpen = _files.Open(binding, RecordStream.Commands, purpose, true, cut,
                cancellation, out commandsFile);
            if (commandsOpen.Standing != FileIoStanding.Completed)
                return Unopened(OpenStatusOf(commandsOpen.Standing, commandsOpen.Fault), commandsOpen.Fault);
            FileIoStanding standing;
            RecordFault fault;
            ScanFacts facts;
            RecordPrefix trusted = null;
            bool unsupportedFormat = false;
            RecordPrefix commandsPrefix;
            //◆ Invariant:    This open holds the writer exclusion, so a stream it observed empty gets its head here.
            //◆               Every other length is walked, and the walk writes nothing.
            if (commandsOpen.Length == 0)
                commandsPrefix = Created(commandsFile, binding, RecordStream.Commands, cut, cancellation,
                    out standing, out fault, out facts);
            else
                commandsPrefix = Scan(commandsFile, binding, RecordStream.Commands, -1, true, cut, cancellation,
                    out standing, out fault, out facts, out trusted, out unsupportedFormat);
            //◆ Invariant:    Only the exclusive recovery course may repair a proven torn tail. Other stops retain their
            //◆               existing standing.
            if (commandsPrefix == null)
            {
                FileIoStanding repairStanding;
                RecordFault repairFault;
                commandsPrefix = Repaired(commandsFile, purpose, commandsOpen.Length, trusted, fault, cut,
                    cancellation, out repairStanding, out repairFault);
                if (commandsPrefix == null)
                {
                    Release(commandsFile, cut, cancellation);
                    return Unopened(OpenStatusOf(repairStanding, repairFault), repairFault,
                        unsupportedFormat);
                }
            }
            //◆ Invariant:    Live append requires the current Commands format. Recovery may open a retained stream and
            //◆               must extend it in its own shape.
            if (purpose == RecordOpenPurpose.Live && facts.Format != RecordFactPayloads.WriteFormat)
            {
                Release(commandsFile, cut, cancellation);
                return Unopened(RecordOpenStatus.Refused, RecordFault.Invalid, true);
            }
            _commandsFile = commandsFile;
            _purpose = purpose;
            _commandsFormat = facts.Format;
            _binding = commandsPrefix.Binding;
            _state.AcceptPrefix(commandsPrefix);
            _state.MarkOpened();
            return new RecordOpenAnswer(RecordOpenStatus.Opened, RecordFault.None, facts.Activation, commandsPrefix,
                null);
        }

        //◆ Invariant:    The first actual Evidence operation establishes Evidence under its own slot with the accepted
        //◆               binding and purpose. Failure there leaves Commands independent.
        private FactWriteAnswer Establish(MonotonicCut cut, CancellationToken cancellation)
        {
            if (_evidenceFile != null) return null;
            RecordFault fault;
            FileIoStanding standing = Acquired(true, cut, cancellation, out fault);
            return standing == FileIoStanding.Completed ? null : Answer(WriteStatusOf(standing, fault), fault);
        }

        //◆ Precondition: Acquisition needs no owed native custody. Only create mode may give an empty stream its
        //◆               head; existing-only walks whatever is there and never creates or appends.
        //◆ BoundInference:
        //◆   From:       Completed.
        //◆   Warrants:   This course now holds the Evidence writer handle, the stream's stated format and its
        //◆               authenticated prefix. Every other standing released the handle the port transferred, or
        //◆               left that close owed, and installed nothing.
        private FileIoStanding Acquired(bool createMissing, MonotonicCut cut, CancellationToken cancellation,
            out RecordFault fault)
        {
            fault = RecordFault.Unestablished;
            if (Drain(cut, cancellation).Status != ReaderCloseStatus.Retired) return FileIoStanding.Failed;
            ExecutionBinding binding = _binding;
            IRecordFile file;
            FileOpenAnswer opened = _files.Open(binding, RecordStream.Evidence, _purpose, createMissing, cut,
                cancellation, out file);
            if (opened.Standing != FileIoStanding.Completed)
            {
                fault = opened.Fault;
                return opened.Standing;
            }
            FileIoStanding standing;
            ScanFacts stated;
            RecordPrefix trusted = null;
            RecordPrefix prefix;
            if (createMissing && opened.Length == 0)
                prefix = Created(file, binding, RecordStream.Evidence, cut, cancellation, out standing, out fault,
                    out stated);
            else
                prefix = Scan(file, binding, RecordStream.Evidence, -1, true, cut, cancellation, out standing,
                    out fault, out stated, out trusted, out _);
            if (prefix == null)
            {
                //◆ Invariant:    An existing-only walk that ended on this operation's own cut keeps that exact
                //◆               standing. No stop but a proven torn tail can authorize a repair, so asking for one
                //◆               here could only restate a known elapsed or cancelled walk as unestablished.
                bool cutEnded = standing == FileIoStanding.Expired || standing == FileIoStanding.Cancelled;
                if (createMissing || !cutEnded)
                    prefix = Repaired(file, _purpose, opened.Length, trusted, fault, cut, cancellation,
                        out standing, out fault);
                if (prefix == null)
                {
                    Release(file, cut, cancellation);
                    return standing;
                }
            }
            _evidenceFormat = stated.Format;
            _evidenceFile = file;
            _state.AcceptPrefix(prefix);
            fault = RecordFault.None;
            return FileIoStanding.Completed;
        }

        //◆ Precondition: Repair needs recovery purpose, exclusive ownership, an authenticated retained prefix, a proven
        //◆               torn tail and the same observed file length.
        //◆ BoundInference:
        //◆   From:       A settled repair.
        //◆   Warrants:   Native truncate and through-flush reached the exact retained end. The previous authenticated
        //◆               walk still supplies that prefix.
        //◆ Invariant:    Live refusal, complete damage, foreign binding and read failure never authorize repair. Failed
        //◆               repair keeps its own standing.
        private RecordPrefix Repaired(IRecordFile file, RecordOpenPurpose purpose, long observedLength,
            RecordPrefix trusted, RecordFault stopped, MonotonicCut cut, CancellationToken cancellation,
            out FileIoStanding standing, out RecordFault fault)
        {
            standing = FileIoStanding.Failed;
            fault = stopped;
            if (purpose != RecordOpenPurpose.Recovery || stopped != RecordFault.IncompleteTail || trusted == null)
                return null;
            FileWriteAnswer dropped = file.TruncateIncomplete(observedLength, trusted.End, cut, cancellation);
            if (dropped.Standing == FileIoStanding.Expired || dropped.Standing == FileIoStanding.Cancelled)
            {
                standing = dropped.Standing;
                fault = RecordFault.None;
                return null;
            }
            if (dropped.Standing != FileIoStanding.Completed || !dropped.Flushed
                || dropped.ObservedEnd != trusted.End)
            {
                fault = dropped.Fault != RecordFault.None ? dropped.Fault : RecordFault.IoFailure;
                return null;
            }
            standing = FileIoStanding.Completed;
            fault = RecordFault.None;
            return trusted;
        }

        //◆ Invariant:    Walk the stream forward from its genesis chain to the requested bound or current end. Only
        //◆               acquiring open folds accepted locators. The authenticated head must name the expected stream.
        //◆ Invariant:    The walk submits no file mutation. Only the acquiring writer creates a head, on its
        //◆               separate path for a stream observed empty.
        //◆ BoundInference:
        //◆   From:       A trusted retained extent on a stopped scan.
        //◆   Warrants:   The walk reached a torn tail after authenticating the head while scanning to the current end.
        //◆               Complete corruption, foreign binding, read failure and a fixed reader bound are
        //◆               each excluded by that walk.
        private RecordPrefix Scan(IRecordFile file, ExecutionBinding binding, RecordStream stream,
            long limit, bool fold, MonotonicCut cut, CancellationToken cancellation,
            out FileIoStanding standing, out RecordFault fault, out ScanFacts facts, out RecordPrefix trusted,
            out bool unsupportedFormat)
        {
            unsupportedFormat = false;
            standing = FileIoStanding.Completed;
            fault = RecordFault.None;
            facts = null;
            trusted = null;
            ActivationSnapshot activation = null;
            HandoffFact handoff = null;
            TerminalSnapshot accepted = null;
            FinalizedFact finalized = null;
            RecordPrefix finalizedCommands = null;
            RecordPrefix finalizedEvidence = null;
            RecordFormat format = RecordFactPayloads.WriteFormat;
            long at = 0;
            string chain = RecordFraming.GenesisChainDigest;
            long lastSequence = -1;
            string sourceId = null;
            ExecutionBinding bound = binding;
            while (limit < 0 || at < limit)
            {
                FileReadAnswer head = file.ReadAt(at, RecordFraming.HeadBytes, cut, cancellation);
                if (head.Standing != FileIoStanding.Completed) { standing = ReadStop(head, out fault); return null; }
                FrameHeadScan scan = RecordFraming.ScanHead(head.Bytes, _maximumRowBytes);
                if (scan.Outcome == FrameScanOutcome.End) break;
                if (scan.Outcome != FrameScanOutcome.Frame)
                {
                    standing = FileIoStanding.Failed;
                    fault = DamageFault(scan.Outcome);
                    trusted = Retained(scan.Outcome, limit, bound, stream, sourceId, at, lastSequence, chain);
                    if (trusted != null)
                        facts = new ScanFacts(format, activation, handoff, finalized, finalizedCommands, accepted);
                    return null;
                }
                if (limit >= 0 && at + RecordFraming.FrameBytes(scan.PayloadLength) > limit)
                { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
                FileReadAnswer tail = file.ReadAt(at + RecordFraming.HeadBytes,
                    scan.PayloadLength + RecordFraming.DigestBytes, cut, cancellation);
                if (tail.Standing != FileIoStanding.Completed) { standing = ReadStop(tail, out fault); return null; }
                FrameScan frame = RecordFraming.Authenticate(chain, head.Bytes, tail.Bytes, scan.PayloadLength);
                if (frame.Outcome != FrameScanOutcome.Frame)
                {
                    standing = FileIoStanding.Failed;
                    fault = DamageFault(frame.Outcome);
                    trusted = Retained(frame.Outcome, limit, bound, stream, sourceId, at, lastSequence, chain);
                    if (trusted != null)
                        facts = new ScanFacts(format, activation, handoff, finalized, finalizedCommands, accepted);
                    return null;
                }
                if (frame.Sequence != lastSequence + 1) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
                if (frame.Sequence == 0)
                {
                    StreamHeadDecode stated = RecordFactPayloads.DecodeStreamHead(frame.Payload);
                    if (!stated.Valid)
                    {
                        unsupportedFormat = stated.UnsupportedFormat;
                        standing = FileIoStanding.Failed;
                        fault = RecordFault.Corrupt;
                        return null;
                    }
                    if (stated.Stream != stream) { standing = FileIoStanding.Failed; fault = RecordFault.ForeignBinding; return null; }
                    bound = Named(stated, binding, out bool agrees);
                    if (!agrees) { standing = FileIoStanding.Failed; fault = RecordFault.ForeignBinding; return null; }
                    format = stated.Format;
                    sourceId = frame.PayloadDigest;
                }
                else if (stream == RecordStream.Commands)
                {
                    RowIdentityDecode stated = RecordFactPayloads.DecodeRowIdentity(frame.Payload);
                    if (!stated.Valid) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
                    var row = new RecordRow(at, scan.PayloadLength, frame.Sequence, frame.PayloadDigest);
                    //◆ Invariant:    Decode the activation body when needed for the Open answer. Other ordinary rows
                    //◆               contribute locators without materializing result or diagnostic bodies.
                    if (stated.Kind == CommandFactKind.Activation)
                    {
                        RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(frame.Payload,
                            frame.Sequence, format);
                        if (!decoded.Valid) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
                        activation = decoded.Fact.Activation;
                    }
                    else if (stated.Kind == CommandFactKind.Handoff)
                    {
                        RecordedCommandDecode release = RecordFactPayloads.DecodeCommand(frame.Payload,
                            frame.Sequence, format);
                        if (!release.Valid)
                        { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
                        handoff = release.Fact.Handoff;
                    }
                    //◆ Invariant:    Decode Finalized during the walk. Its own Evidence and post-frame Commands extent
                    //◆               remain the stable pair even when an operational tail follows.
                    else if (stated.Kind == CommandFactKind.Finalized)
                    {
                        RecordedCommandDecode settled = RecordFactPayloads.DecodeCommand(frame.Payload,
                            frame.Sequence, format);
                        if (!settled.Valid)
                        { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
                        finalized = settled.Fact.Finalized;
                        finalizedCommands = new RecordPrefix(bound, stream, sourceId,
                            at + RecordFraming.FrameBytes(scan.PayloadLength), frame.Sequence, frame.ChainDigest);
                        finalizedEvidence = finalized.Evidence;
                    }
                    if (accepted == null) accepted = stated.Terminal;
                    if (fold)
                    {
                        AcceptRow(stated.Kind, stated.Identity, row, finalizedCommands, finalizedEvidence);
                        if (stated.Terminal != null) _state.TryLatchTerminal(stated.Terminal);
                    }
                }
                else
                {
                    EvidenceRowDecode stated = RecordFactPayloads.DecodeEvidenceIdentity(frame.Payload);
                    if (!stated.Valid) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
                    string key = stated.Kind == EvidenceFactKind.JobProgress
                        ? ProgressKey(stated.Identity, frame.PayloadDigest)
                        : EvidenceKey(stated.Kind, stated.Identity);
                    if (key == null) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
                    if (fold)
                        AcceptEvidenceRow(stated.Kind, key,
                            new RecordRow(at, scan.PayloadLength, frame.Sequence, frame.PayloadDigest));
                }
                chain = frame.ChainDigest;
                lastSequence = frame.Sequence;
                at = at + RecordFraming.FrameBytes(scan.PayloadLength);
            }
            //◆ BoundInference:
            //◆   From:       An end reached with no authenticated head.
            //◆   Warrants:   These bytes carry no source identity, so nothing here can be read, bound or repaired.
            //◆   LeavesOpen: Whether the stream is damaged. A reader shares the file with its writer, so an empty
            //◆               stream may equally be one whose owner has not appended its head yet. This answer is
            //◆               never latched: a later read can establish a valid head if one has since appeared.
            if (sourceId == null) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
            if (limit >= 0 && at != limit) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
            facts = new ScanFacts(format, activation, handoff, finalized, finalizedCommands, accepted);
            return new RecordPrefix(bound, stream, sourceId, at, lastSequence, chain);
        }

        //◆ Invariant:    Repair eligibility requires a torn tail in a current-end walk after an authenticated retained
        //◆               head. Corruption, foreign identity and read failure cannot qualify.
        private static RecordPrefix Retained(FrameScanOutcome outcome, long limit, ExecutionBinding bound,
            RecordStream stream, string sourceId, long at, long lastSequence, string chain)
        {
            return outcome == FrameScanOutcome.Incomplete && limit < 0 && sourceId != null && lastSequence >= 0
                ? new RecordPrefix(bound, stream, sourceId, at, lastSequence, chain)
                : null;
        }

        private static string IdentityKey(CommandFactKind kind, string identity)
        {
            if (kind == CommandFactKind.Lifecycle) return "lifecycle|" + identity;
            if (kind == CommandFactKind.Handoff) return "handoff|" + identity;
            if (kind == CommandFactKind.Finalized) return "finalized|" + identity;
            if (kind == CommandFactKind.Publication) return "publication|" + identity;
            return "recordingClosed|" + identity;
        }

        private static string EvidenceKey(EvidenceFactKind kind, string identity)
        {
            if (kind == EvidenceFactKind.ResourceSample) return "sample|" + identity;
            if (kind == EvidenceFactKind.Gap) return "gap|" + identity;
            if (kind == EvidenceFactKind.Window) return "window|" + identity;
            if (kind == EvidenceFactKind.Still) return "still|" + identity;
            if (kind == EvidenceFactKind.CaptureClosed) return "captureClosed|" + identity;
            if (kind == EvidenceFactKind.Job) return "job|" + identity;
            if (kind == EvidenceFactKind.QualifiedArtifact) return "artifact|" + identity;
            if (kind == EvidenceFactKind.InputAbsence) return "absence|" + identity;
            if (kind == EvidenceFactKind.SessionDiagnostics) return "session|" + identity;
            return null;
        }

        //◆ Invariant:    Terminal progress is keyed by job. Nonterminal progress is keyed by its own observation and
        //◆               canonical payload.
        private static string ProgressKey(string identity, string payloadDigest)
        {
            return identity != null && identity.Length > 0 && identity[0] == 't'
                ? "progress|" + identity
                : "progress|n" + payloadDigest;
        }

        //◆ Invariant:    CaptureClosed seals new window and still promises and its own immutable closure. Jobs follow
        //◆               it. Resource samples, generic gaps and session diagnostics remain eligible.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep later gaps outside the seal.
        //◇   Because:    They may disclose lost required resource observations under REQ-016/O75 without changing the
        //◇               accepted GapIds or implying completeness.
        private static bool Captured(EvidenceFactKind kind)
        {
            return kind == EvidenceFactKind.Window || kind == EvidenceFactKind.Still
                || kind == EvidenceFactKind.CaptureClosed;
        }

        private RecordRow AcceptedRow(CommandFactKind kind, string identity)
        {
            if (kind == CommandFactKind.Activation) return _state.ActivationRow;
            if (!RecordFactPayloads.Commanded(kind)) return _state.IdentifiedRow(IdentityKey(kind, identity));
            CommandRows rows = _state.Command(identity);
            if (rows == null) return null;
            if (kind == CommandFactKind.Admission) return rows.Admission;
            if (kind == CommandFactKind.Issuance) return rows.Issuance;
            return kind == CommandFactKind.Uncertainty ? rows.Uncertainty : rows.Result;
        }

        private void AcceptEvidenceRow(EvidenceFactKind kind, string key, RecordRow row)
        {
            _state.AcceptEvidenceRow(key, row);
            if (kind == EvidenceFactKind.CaptureClosed) _state.MarkCaptureClosed(row);
        }

        private void AcceptRow(CommandFactKind kind, string identity, RecordRow row,
            RecordPrefix finalizedCommands, RecordPrefix finalizedEvidence)
        {
            if (kind == CommandFactKind.Activation) { _state.AcceptActivationRow(row); return; }
            if (RecordFactPayloads.Commanded(kind)) { _state.AcceptCommandRow(identity, kind, row); return; }
            _state.AcceptIdentifiedRow(IdentityKey(kind, identity), row);
            if (kind == CommandFactKind.RecordingClosed) _state.MarkRecordingClosed();
            if (kind == CommandFactKind.Finalized)
                _state.MarkFinalized(finalizedCommands, finalizedEvidence);
        }

        private CommandFact Materialize(RecordRow row, MonotonicCut cut, CancellationToken cancellation,
            out FileIoStanding standing, out RecordFault fault)
        {
            RecordedCommand recorded = MaterializeRow(row, cut, cancellation, out standing, out fault);
            if (recorded == null) return null;
            if (recorded.Command != null) return recorded.Command;
            standing = FileIoStanding.Failed;
            fault = RecordFault.Corrupt;
            return null;
        }

        //◆ Invariant:    Read one accepted Commands row through its bounded locator and authenticate it against that
        //◆               locator before decoding it.
        private RecordedCommand MaterializeRow(RecordRow row, MonotonicCut cut, CancellationToken cancellation,
            out FileIoStanding standing, out RecordFault fault)
        {
            standing = FileIoStanding.Completed;
            fault = RecordFault.None;
            FileReadAnswer head = _commandsFile.ReadAt(row.Offset, RecordFraming.HeadBytes, cut, cancellation);
            if (head.Standing != FileIoStanding.Completed) { standing = ReadStop(head, out fault); return null; }
            FileReadAnswer tail = _commandsFile.ReadAt(row.Offset + RecordFraming.HeadBytes,
                row.PayloadLength + RecordFraming.DigestBytes, cut, cancellation);
            if (tail.Standing != FileIoStanding.Completed) { standing = ReadStop(tail, out fault); return null; }
            FrameScan frame = RecordFraming.AuthenticateRow(head.Bytes, tail.Bytes, row, _maximumRowBytes);
            if (frame.Outcome != FrameScanOutcome.Frame) { standing = FileIoStanding.Failed; fault = DamageFault(frame.Outcome); return null; }
            RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(frame.Payload, frame.Sequence,
                _commandsFormat);
            if (!decoded.Valid) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
            return decoded.Fact;
        }

        //◆ Precondition: Only an acquiring writer holding this stream's exclusion creates its head, and only for the
        //◆               zero length its own open observed. No read entry reaches this.
        //◆ BoundInference:
        //◆   From:       No prefix from this acquisition.
        //◆   Warrants:   Head creation stopped, and it answers in the walk's own out shape, so the caller's existing
        //◆               refusal tail restates the standing and releases the handle exactly as it always has.
        private RecordPrefix Created(IRecordFile file, ExecutionBinding binding, RecordStream stream,
            MonotonicCut cut, CancellationToken cancellation, out FileIoStanding standing, out RecordFault fault,
            out ScanFacts facts)
        {
            facts = null;
            RecordPrefix head = AppendHead(file, binding, stream, cut, cancellation, out standing, out fault);
            if (head != null) facts = new ScanFacts(RecordFactPayloads.WriteFormat, null, null, null, null, null);
            return head;
        }

        private RecordPrefix AppendHead(IRecordFile file, ExecutionBinding binding, RecordStream stream,
            MonotonicCut cut, CancellationToken cancellation, out FileIoStanding standing, out RecordFault fault)
        {
            standing = FileIoStanding.Completed;
            fault = RecordFault.None;
            ImmutableArray<byte> payload = RecordFactPayloads.BuildStreamHead(binding, stream);
            if (RecordFraming.FrameBytes(payload.Length) > _maximumRowBytes)
            { standing = FileIoStanding.Failed; fault = RecordFault.Capacity; return null; }
            BuiltFrame frame = RecordFraming.Build(RecordFraming.GenesisChainDigest, 0, payload);
            FileWriteAnswer appended = file.Append(frame.Bytes, cut, cancellation);
            if (appended.Standing != FileIoStanding.Completed)
            {
                standing = appended.Standing;
                fault = appended.Standing == FileIoStanding.Failed ? appended.Fault : RecordFault.None;
                return null;
            }
            FileWriteAnswer flushed = file.FlushThrough(appended.ObservedEnd, cut, cancellation);
            if (!flushed.Flushed) { standing = FileIoStanding.Failed; fault = RecordFault.IoFailure; return null; }
            return new RecordPrefix(binding, stream, RecordFraming.PayloadDigest(payload), appended.ObservedEnd, 0,
                frame.ChainDigest);
        }

        //◆ Invariant:    An accepted key converges or conflicts on canonical payload. A new key appends one frame and
        //◆               observes the flush before acknowledgment.
        private FactWriteAnswer WriteRow(CommandFactKind kind, string identity, ImmutableArray<byte> payload,
            TerminalSnapshot terminal, MonotonicCut cut, CancellationToken cancellation)
        {
            return WriteRow(kind, identity, payload, terminal, false, cut, cancellation);
        }

        private FactWriteAnswer WriteRow(CommandFactKind kind, string identity, ImmutableArray<byte> payload,
            TerminalSnapshot terminal, bool operational, MonotonicCut cut, CancellationToken cancellation)
        {
            string digest = RecordFraming.PayloadDigest(payload);
            RecordRow accepted = AcceptedRow(kind, identity);
            if (accepted != null)
                return string.Equals(accepted.PayloadDigest, digest)
                    ? new FactWriteAnswer(FactWriteStatus.Existing, RecordFault.None,
                        _state.Prefix(RecordStream.Commands))
                    : Answer(FactWriteStatus.Conflict, RecordFault.Invalid);
            //◆ Invariant:    Closing recording forbids new live facts and a differing closure. Handoff, Finalized and
            //◆               Publication remain eligible. A validated inert recovery Participant is eligible only
            //◆               before Finalized.
            if (_state.RecordingClosed && kind != CommandFactKind.Handoff
                && kind != CommandFactKind.Finalized && kind != CommandFactKind.Publication
                && (!operational || _state.Finalized))
                return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            //◆ Precondition: A retained-format Commands stream takes no authored command row. The stated format is
            //◆               this tenure's own, so an accepted key still converges or conflicts first and a closed
            //◆               recording still answers Closed. Open purpose is not the test: a repaired
            //◆               current-format recovery course still writes these kinds.
            if (Authored(kind) && _commandsFormat != RecordFactPayloads.WriteFormat)
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            RecordRow row;
            FactWriteAnswer appended = AppendRow(RecordStream.Commands, _commandsFile, payload, digest, terminal, cut,
                cancellation, out row);
            //◆ Invariant:    Latch the finalized row's exact post-append Commands and accepted Evidence extents
            //◆               together, including known-end unproved flush. Only Finalize reads both under both slots.
            if (row != null)
                AcceptRow(kind, identity, row, _state.Prefix(RecordStream.Commands),
                    kind == CommandFactKind.Finalized ? _state.Prefix(RecordStream.Evidence) : null);
            return appended;
        }

        private FactWriteAnswer WriteEvidenceRow(EvidenceFactKind kind, string identity,
            ImmutableArray<byte> payload, MonotonicCut cut, CancellationToken cancellation)
        {
            string digest = RecordFraming.PayloadDigest(payload);
            string key = kind == EvidenceFactKind.JobProgress
                ? ProgressKey(identity, digest)
                : EvidenceKey(kind, identity);
            if (key == null) return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            RecordRow accepted = _state.EvidenceRow(key);
            if (accepted != null)
                return string.Equals(accepted.PayloadDigest, digest)
                    ? new FactWriteAnswer(FactWriteStatus.Existing, RecordFault.None,
                        _state.Prefix(RecordStream.Evidence))
                    : Answer(FactWriteStatus.Conflict, RecordFault.Invalid);
            //◆ Invariant:    Finalized forbids every new Evidence family while exact accepted keys retain convergence.
            if (_state.Finalized) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (_state.CaptureClosed && Captured(kind)) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            RecordRow row;
            FactWriteAnswer appended = AppendRow(RecordStream.Evidence, _evidenceFile, payload, digest, null, cut,
                cancellation, out row);
            if (row != null) AcceptEvidenceRow(kind, key, row);
            return appended;
        }

        //◆ Invariant:    A known-end append accepts the row and proposed terminal together even if durability is
        //◆               uncertain. Retry reflushes the same extent without another append. Unknown-end and pending
        //◆               flush state are per stream.
        private FactWriteAnswer AppendRow(RecordStream stream, IRecordFile file, ImmutableArray<byte> payload,
            string digest, TerminalSnapshot terminal, MonotonicCut cut, CancellationToken cancellation,
            out RecordRow row)
        {
            row = null;
            if (RecordFraming.FrameBytes(payload.Length) > _maximumRowBytes)
                return Answer(FactWriteStatus.Refused, RecordFault.Capacity);
            RecordPrefix prefix = _state.Prefix(stream);
            long sequence = prefix.LastSequence + 1;
            BuiltFrame frame = RecordFraming.Build(prefix.ChainDigest, sequence, payload);
            FileWriteAnswer appended = file.Append(frame.Bytes, cut, cancellation);
            if (appended.Standing == FileIoStanding.Expired) return Answer(FactWriteStatus.Expired, RecordFault.None);
            if (appended.Standing == FileIoStanding.Cancelled)
                return Answer(FactWriteStatus.Cancelled, RecordFault.None);
            if (appended.Standing != FileIoStanding.Completed)
            {
                _state.MarkUnestablished(stream);
                return Answer(FactWriteStatus.Uncertain, appended.Fault);
            }
            FileWriteAnswer flushed = file.FlushThrough(appended.ObservedEnd, cut, cancellation);
            _state.AcceptPrefix(new RecordPrefix(prefix.Binding, stream, prefix.SourceId, appended.ObservedEnd,
                sequence, frame.ChainDigest));
            row = new RecordRow(prefix.End, payload.Length, sequence, digest);
            if (terminal != null) _state.TryLatchTerminal(terminal);
            if (!flushed.Flushed)
            {
                _state.MarkUncertain(stream, appended.ObservedEnd);
                return Answer(FactWriteStatus.Uncertain, flushed.Fault);
            }
            _state.ClearUncertain(stream);
            return new FactWriteAnswer(FactWriteStatus.Committed, RecordFault.None, _state.Prefix(stream));
        }

        private FactWriteAnswer Settle(RecordStream stream, IRecordFile file, MonotonicCut cut,
            CancellationToken cancellation)
        {
            long uncertain = _state.UncertainEnd(stream);
            if (uncertain == 0) return null;
            FileWriteAnswer flushed = file.FlushThrough(uncertain, cut, cancellation);
            if (!flushed.Flushed) return Answer(FactWriteStatus.Uncertain, flushed.Fault);
            _state.ClearUncertain(stream);
            return null;
        }

        //◆ Precondition: Commands requires open tenure and an established stream end. Settle any unproved flush before
        //◆               acknowledging Existing.
        private FactWriteAnswer Ready(MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (_state.Unestablished(RecordStream.Commands))
                return Answer(FactWriteStatus.Unavailable, RecordFault.Unestablished);
            return Settle(RecordStream.Commands, _commandsFile, cut, cancellation);
        }

        //◆ Precondition: Evidence requires open tenure, its own established stream end and settled unproved flush.
        //◆               Acquire it lazily before use.
        //◆ Invariant:    A finalized tenure with no Evidence handle cannot acquire one. A tenure already holding it can
        //◆               still converge an accepted key.
        private FactWriteAnswer EvidenceReady(MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (_state.Finalized && _evidenceFile == null)
                return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (_state.Unestablished(RecordStream.Evidence))
                return Answer(FactWriteStatus.Unavailable, RecordFault.Unestablished);
            FactWriteAnswer established = Establish(cut, cancellation);
            if (established != null) return established;
            return Settle(RecordStream.Evidence, _evidenceFile, cut, cancellation);
        }

        //◆ Precondition: The requested executionId names the physical folder being opened, and the authenticated head
        //◆               must state that same execution under the folder's own ASCII case aliasing. The head's stated
        //◆               origin root is not compared with readRoot, so a lawful copy still reads.
        private ActivationRead ReadHeader(StorageRoot readRoot, ExecutionBinding binding, string executionId,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (Drain(cut, cancellation).Status != ReaderCloseStatus.Retired)
                return new ActivationRead(RecordReadStatus.Unavailable, RecordFault.Unestablished, null, null);
            var probe = binding ?? new ExecutionBinding(readRoot, executionId, null);
            IRecordFile file;
            FileOpenAnswer opened = _files.OpenRead(readRoot, probe, RecordStream.Commands, false, cut, cancellation,
                out file);
            if (opened.Standing != FileIoStanding.Completed)
                return new ActivationRead(ReadStatusOf(opened.Standing, opened.Fault), opened.Fault, null, null);
            FileIoStanding standing;
            RecordFault fault;
            ScanFacts facts;
            RecordPrefix prefix = Scan(file, binding, RecordStream.Commands, -1, false, cut,
                cancellation, out standing, out fault, out facts, out _, out bool unsupportedFormat);
            Release(file, cut, cancellation);
            if (prefix == null) return new ActivationRead(ReadStatusOf(standing, fault), fault, null, null, unsupportedFormat);
            //◆ Invariant:    Discovery supplies no binding, so the scan authenticates the head against itself. This is
            //◆               the one place a requested folder is bound to the execution its own bytes name.
            if (!string.Equals(prefix.Binding.ExecutionId, executionId, StringComparison.OrdinalIgnoreCase))
                return new ActivationRead(RecordReadStatus.Refused, RecordFault.ForeignBinding, null, null);
            if (facts.Activation == null)
                return new ActivationRead(RecordReadStatus.NoActivation, RecordFault.None, null, prefix);
            return new ActivationRead(RecordReadStatus.Read, RecordFault.None, facts.Activation, prefix,
                acceptedTerminal: facts.AcceptedTerminal);
        }

        private RecordPrefix ReadPrefix(StorageRoot readRoot, ExecutionBinding binding, RecordStream stream,
            MonotonicCut cut, CancellationToken cancellation, out FileIoStanding standing, out RecordFault fault,
            out ScanFacts facts, out ReaderCloseAnswer close)
        {
            facts = null;
            close = Drain(cut, cancellation);
            if (close.Status != ReaderCloseStatus.Retired)
            { standing = FileIoStanding.Failed; fault = RecordFault.Unestablished; return null; }
            IRecordFile file;
            FileOpenAnswer opened = _files.OpenRead(readRoot, binding, stream, false, cut, cancellation, out file);
            if (opened.Standing != FileIoStanding.Completed)
            { standing = opened.Standing; fault = opened.Fault; return null; }
            RecordPrefix prefix = Scan(file, binding, stream, -1, false, cut, cancellation,
                out standing, out fault, out facts, out _, out _);
            close = Release(file, cut, cancellation);
            return prefix;
        }

        //◆ Precondition: Bind only the exact authenticated fixed prefix. A changed source identity, sequence or digest
        //◆               is Changed.
        private RecordReadStatus Bind(StorageRoot readRoot, RecordPrefix prefix, RecordStream stream,
            MonotonicCut cut, CancellationToken cancellation, out IRecordFile file, out RecordFault bindFault, out ReaderCloseAnswer close)
        {
            file = null;
            close = null;
            bindFault = RecordFault.None;
            if (prefix == null || prefix.Binding == null || prefix.Stream != stream
                || prefix.ChainDigest == null || prefix.End < 0)
            { bindFault = RecordFault.Invalid; return RecordReadStatus.Refused; }
            close = Drain(cut, cancellation);
            if (close.Status != ReaderCloseStatus.Retired)
            { bindFault = RecordFault.Unestablished; return RecordReadStatus.Unavailable; }
            IRecordFile opening;
            FileOpenAnswer opened = _files.OpenRead(readRoot, prefix.Binding, stream, false, cut, cancellation,
                out opening);
            if (opened.Standing != FileIoStanding.Completed)
            { bindFault = opened.Fault; return ReadStatusOf(opened.Standing, opened.Fault); }
            if (opened.Length < prefix.End)
            {
                close = Release(opening, cut, cancellation);
                bindFault = RecordFault.IncompleteTail;
                return RecordReadStatus.Changed;
            }
            FileIoStanding standing;
            RecordFault fault;
            ScanFacts ignored;
            RecordPrefix actual = Scan(opening, prefix.Binding, stream, prefix.End, false, cut,
                cancellation, out standing, out fault, out ignored, out _, out _);
            if (actual == null)
            {
                close = Release(opening, cut, cancellation);
                bindFault = fault;
                return ReadStatusOf(standing, fault);
            }
            if (!string.Equals(actual.SourceId, prefix.SourceId)
                || !string.Equals(actual.ChainDigest, prefix.ChainDigest)
                || actual.LastSequence != prefix.LastSequence)
            {
                close = Release(opening, cut, cancellation);
                bindFault = RecordFault.ForeignBinding;
                return RecordReadStatus.Changed;
            }
            file = opening;
            return RecordReadStatus.Read;
        }

        //◆ Duty:
        //◆   Actor:      The Record course.
        //◆   Do:         Retain the exact handle while close is owed and drain it before acquiring another native
        //◆               probe.
        private ReaderCloseAnswer Release(IRecordFile file, MonotonicCut cut, CancellationToken cancellation)
        {
            if (file == null) return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
            ReaderCloseAnswer answer = file.Close(cut, cancellation);
            if (answer.Status != ReaderCloseStatus.Retired) _state.RetainOwed(file);
            return answer;
        }

        //◆ Duty:
        //◆   Actor:      The Record course.
        //◆   Do:         Retry actual close for retained handles from either stream. Unobserved custody stays owed.
        private ReaderCloseAnswer Drain(MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_state.TryBeginCleanup()) return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Busy);
            try
            {
                IRecordFile[] taken = _state.TakeOwed();
                ReaderCloseAnswer owed = new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
                for (int i = 0; i < taken.Length; i++)
                {
                    ReaderCloseAnswer answer = taken[i].Close(cut, cancellation);
                    if (answer.Status == ReaderCloseStatus.Retired) continue;
                    _state.RetainOwed(taken[i]);
                    owed = answer;
                }
                return owed;
            }
            finally { _state.EndCleanup(); }
        }

        //◆ Precondition: A supplied binding must match the head's execution with ASCII case aliasing, and activation
        //◆               and origin root exactly.
        private static ExecutionBinding Named(StreamHeadDecode stated, ExecutionBinding binding, out bool agrees)
        {
            var bound = new ExecutionBinding(new StorageRoot(stated.RootIdentity), stated.ExecutionId,
                stated.ActivationId);
            if (binding == null) { agrees = stated.ExecutionId != null && stated.ActivationId != null; return bound; }
            agrees = string.Equals(stated.ExecutionId, binding.ExecutionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(stated.ActivationId, binding.ActivationId)
                && binding.Root != null && string.Equals(stated.RootIdentity, binding.Root.Identity);
            return binding;
        }

        private static FactWriteAnswer NamesAttempt(CommandFact accepted, CommandRows rows, CommandReference command,
            string attemptId)
        {
            if (!SameCommand(accepted.Admission.Reference, command))
                return Answer(FactWriteStatus.Refused, RecordFault.ForeignBinding);
            if (rows.Issuance != null)
                return accepted.Issuance != null && !string.IsNullOrEmpty(attemptId)
                    && string.Equals(accepted.Issuance.AttemptId, attemptId)
                    ? null : Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
            return string.IsNullOrEmpty(attemptId) ? null
                : Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
        }

        //◆ Invariant:    A terminal proposal keeps its originating fact identity and revision so exact retry rebuilds
        //◆               the same payload.
        private static TerminalSnapshot Proposed(TerminalProposal terminal, long revision)
        {
            return terminal == null ? null
                : new TerminalSnapshot(terminal.Basis.FactId, terminal.Outcome, terminal.AdmittedThroughSequence,
                    revision, terminal.Observed, terminal.Basis);
        }

        //◆ Invariant:    Stable prefix comparison uses the logical binding, stream, source identity, extent,
        //◆               sequence and chain digest.
        //◆ Precondition: A supplied descriptor names the exact original logical binding with a valid execution id,
        //◆               because every later read binds through the one it carries. A descriptor naming any other
        //◆               binding is refused as foreign and is never rewritten to the accepted one.
        private static bool SamePrefix(RecordPrefix accepted, RecordPrefix supplied)
        {
            return accepted != null && supplied != null && accepted.Stream == supplied.Stream
                && SameBinding(accepted.Binding, supplied.Binding)
                && RecordNames.ValidExecutionId(supplied.Binding.ExecutionId)
                && string.Equals(accepted.SourceId, supplied.SourceId)
                && string.Equals(accepted.ChainDigest, supplied.ChainDigest)
                && accepted.End == supplied.End && accepted.LastSequence == supplied.LastSequence;
        }

        //◆ Invariant:    One logical binding is the same origin root and activation exactly, with the same execution
        //◆               under the folder's own ASCII case aliasing.
        private static bool SameBinding(ExecutionBinding first, ExecutionBinding second)
        {
            return first != null && second != null && first.Root != null && second.Root != null
                && string.Equals(first.ExecutionId, second.ExecutionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(first.ActivationId, second.ActivationId)
                && string.Equals(first.Root.Identity, second.Root.Identity);
        }

        private static ReleaseReadStatus ReleaseStatusOf(FileIoStanding standing, RecordFault fault)
        {
            if (standing == FileIoStanding.Expired) return ReleaseReadStatus.Expired;
            if (standing == FileIoStanding.Cancelled) return ReleaseReadStatus.Cancelled;
            if (fault == RecordFault.Busy) return ReleaseReadStatus.Busy;
            return Rejected(fault) ? ReleaseReadStatus.Refused : ReleaseReadStatus.Unavailable;
        }

        private bool ThisExecution(CommandReference command)
        {
            return !string.IsNullOrEmpty(command.ExecutionId) && _binding != null
                && string.Equals(command.ExecutionId, _binding.ExecutionId, StringComparison.OrdinalIgnoreCase);
        }

        private bool BindsThisCourse(ExecutionBinding binding)
        {
            return SameBinding(binding, _binding);
        }

        //◆ Precondition: Exact command identity includes execution, admission identity and sequence.
        private static bool SameCommand(CommandReference accepted, CommandReference supplied)
        {
            return string.Equals(accepted.ExecutionId, supplied.ExecutionId)
                && string.Equals(accepted.AdmissionId, supplied.AdmissionId)
                && accepted.Sequence == supplied.Sequence;
        }

        private static bool Names(CommandFact admitted, CommandReference command, OperationBinding operation)
        {
            ProtectedCommandMeaning meaning = admitted.Admission.Meaning;
            return SameCommand(admitted.Admission.Reference, command)
                && operation.Intent == meaning.Intent
                && string.Equals(operation.SessionId, meaning.SessionId)
                && string.Equals(operation.AuthoredTarget, meaning.OriginalTarget)
                && string.Equals(operation.ProtectedInputDigest, meaning.ProtectedInputDigest);
        }

        private bool Lapsed(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested)
                != CutEnd.None;
        }

        private static bool Settled(FactWriteAnswer write)
        {
            return write.Status == FactWriteStatus.Committed || write.Status == FactWriteStatus.Existing;
        }

        //◆ Invariant:    These four kinds are exactly the rows RecordFactPayloads.BuildCommand emits, carrying the
        //◆               current command meaning layout. Every other kind has its own builder and is judged
        //◆               elsewhere.
        private static bool Authored(CommandFactKind kind)
        {
            return kind == CommandFactKind.Admission || kind == CommandFactKind.Issuance
                || kind == CommandFactKind.Result || kind == CommandFactKind.Uncertainty;
        }

        private static FactWriteAnswer Answer(FactWriteStatus status, RecordFault fault)
        {
            return new FactWriteAnswer(status, fault, null);
        }

        private static CommandWriteAnswer Rejected(FactWriteStatus status, RecordFault fault)
        {
            return new CommandWriteAnswer(Answer(status, fault), null, null);
        }

        private static IssueAnswer Unissued(FactWriteStatus status, RecordFault fault)
        {
            return new IssueAnswer(Unpermitted(status), null, null, Answer(status, fault));
        }

        private static IssueStatus Unpermitted(FactWriteStatus status)
        {
            if (status == FactWriteStatus.Expired) return IssueStatus.Expired;
            if (status == FactWriteStatus.Cancelled) return IssueStatus.Cancelled;
            if (status == FactWriteStatus.Uncertain) return IssueStatus.Uncertain;
            if (status == FactWriteStatus.Unavailable) return IssueStatus.Unavailable;
            return IssueStatus.Refused;
        }

        private static RecordOpenAnswer Unopened(RecordOpenStatus status, RecordFault fault,
            bool unsupportedFormat = false)
        {
            return new RecordOpenAnswer(status, fault, null, null, null, unsupportedFormat);
        }

        //◆ BoundInference:
        //◆   From:       A rejection.
        //◆   Warrants:   The requested identity, source bytes or operation state is invalid. I/O failure, missing data
        //◆               and unknown standing instead mean unavailable. Busy identifies a competing holder separately.
        private static bool Rejected(RecordFault fault)
        {
            return fault == RecordFault.Invalid || fault == RecordFault.ForeignBinding
                || fault == RecordFault.Corrupt || fault == RecordFault.IncompleteTail
                || fault == RecordFault.Capacity || fault == RecordFault.Closed
                || fault == RecordFault.PrerequisiteMissing;
        }

        private static RecordOpenStatus OpenStatusOf(FileIoStanding standing, RecordFault fault)
        {
            if (standing == FileIoStanding.Expired) return RecordOpenStatus.Expired;
            if (standing == FileIoStanding.Cancelled) return RecordOpenStatus.Cancelled;
            if (fault == RecordFault.Busy) return RecordOpenStatus.Busy;
            return Rejected(fault) ? RecordOpenStatus.Refused : RecordOpenStatus.Unavailable;
        }

        private static RecordReadStatus ReadStatusOf(FileIoStanding standing, RecordFault fault)
        {
            if (standing == FileIoStanding.Expired) return RecordReadStatus.Expired;
            if (standing == FileIoStanding.Cancelled) return RecordReadStatus.Cancelled;
            if (fault == RecordFault.IncompleteTail) return RecordReadStatus.Incomplete;
            if (fault == RecordFault.Missing) return RecordReadStatus.Absent;
            if (fault == RecordFault.Corrupt) return RecordReadStatus.Unavailable;
            return Rejected(fault) ? RecordReadStatus.Refused : RecordReadStatus.Unavailable;
        }

        private static FactWriteStatus WriteStatusOf(FileIoStanding standing, RecordFault fault)
        {
            if (standing == FileIoStanding.Expired) return FactWriteStatus.Expired;
            if (standing == FileIoStanding.Cancelled) return FactWriteStatus.Cancelled;
            return Rejected(fault) ? FactWriteStatus.Refused : FactWriteStatus.Unavailable;
        }

        private static RecordFault DamageFault(FrameScanOutcome outcome)
        {
            return outcome == FrameScanOutcome.Incomplete ? RecordFault.IncompleteTail : RecordFault.Corrupt;
        }

        private static FileIoStanding ReadStop(FileReadAnswer read, out RecordFault fault)
        {
            if (read.Standing == FileIoStanding.Expired || read.Standing == FileIoStanding.Cancelled)
            {
                fault = RecordFault.None;
                return read.Standing;
            }
            fault = read.Fault == RecordFault.None ? RecordFault.IoFailure : read.Fault;
            return FileIoStanding.Failed;
        }

        //◆ Invariant:    Read forward over the exact Commands prefix under each ask's fact and byte limits.
        private sealed class CommandReader : ICommandFactReader
        {
            private readonly IRecordFile _file;
            private readonly RecordPrefix _prefix;
            private readonly long _maximumRowBytes;
            private long _at;
            private string _chain;
            private long _sequence;
            private RecordFormat? _format;

            internal CommandReader(IRecordFile file, RecordPrefix prefix, long maximumRowBytes)
            {
                _file = file;
                _prefix = prefix;
                _maximumRowBytes = maximumRowBytes;
                _chain = RecordFraming.GenesisChainDigest;
                _sequence = -1;
            }

            public CommandPage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (maximumFacts <= 0 || maximumBytes <= 0)
                    return new CommandPage(RecordReadStatus.Refused, RecordFault.Invalid, _prefix, _sequence + 1,
                        ImmutableArray.Create(new RecordedCommand[0]));
                long room = (_prefix.End - _at) / RecordFraming.OverheadBytes + 1;
                var page = new RecordedCommand[(int)Math.Min((long)maximumFacts, room)];
                int held = 0;
                long bytes = 0;
                while (held < page.Length && _at < _prefix.End)
                {
                    FileReadAnswer head = _file.ReadAt(_at, RecordFraming.HeadBytes, cut, cancellation);
                    if (head.Standing != FileIoStanding.Completed) return Stopped(head, page, held);
                    FrameHeadScan scan = RecordFraming.ScanHead(head.Bytes, _maximumRowBytes);
                    if (scan.Outcome != FrameScanOutcome.Frame) return Damaged(scan.Outcome, page, held);
                    long frameBytes = RecordFraming.FrameBytes(scan.PayloadLength);
                    if (_at + frameBytes > _prefix.End) return Damaged(FrameScanOutcome.Corrupt, page, held);
                    if (bytes + frameBytes > maximumBytes)
                    {
                        if (held > 0) break;
                        return new CommandPage(RecordReadStatus.Refused, RecordFault.Capacity, _prefix,
                            _sequence + 1, ImmutableArray.Create(new RecordedCommand[0]));
                    }
                    FileReadAnswer tail = _file.ReadAt(_at + RecordFraming.HeadBytes,
                        scan.PayloadLength + RecordFraming.DigestBytes, cut, cancellation);
                    if (tail.Standing != FileIoStanding.Completed) return Stopped(tail, page, held);
                    FrameScan frame = RecordFraming.Authenticate(_chain, head.Bytes, tail.Bytes, scan.PayloadLength);
                    if (frame.Outcome != FrameScanOutcome.Frame) return Damaged(frame.Outcome, page, held);
                    if (frame.Sequence != _sequence + 1) return Damaged(FrameScanOutcome.Corrupt, page, held);
                    _chain = frame.ChainDigest;
                    _sequence = frame.Sequence;
                    _at = _at + frameBytes;
                    bytes = bytes + frameBytes;
                    if (frame.Sequence == 0)
                    {
                        //◆ Invariant:    Authenticate the stated stream format before decoding any row body.
                        StreamHeadDecode stated = RecordFactPayloads.DecodeStreamHead(frame.Payload);
                        if (!stated.Valid) return Damaged(FrameScanOutcome.Corrupt, page, held);
                        _format = stated.Format;
                        continue;
                    }
                    if (!_format.HasValue) return Damaged(FrameScanOutcome.Corrupt, page, held);
                    RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(frame.Payload, frame.Sequence,
                        _format.Value);
                    if (!decoded.Valid) return Damaged(FrameScanOutcome.Corrupt, page, held);
                    page[held] = decoded.Fact;
                    held++;
                }
                return new CommandPage(held == 0 ? RecordReadStatus.End : RecordReadStatus.Read, RecordFault.None,
                    _prefix, _sequence + 1, Trimmed(page, held));
            }

            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            {
                return _file.Close(cut, cancellation);
            }

            private CommandPage Stopped(FileReadAnswer read, RecordedCommand[] page, int held)
            {
                if (read.Standing == FileIoStanding.Expired)
                    return new CommandPage(RecordReadStatus.Expired, RecordFault.None, _prefix, _sequence + 1,
                        Trimmed(page, held));
                if (read.Standing == FileIoStanding.Cancelled)
                    return new CommandPage(RecordReadStatus.Cancelled, RecordFault.None, _prefix, _sequence + 1,
                        Trimmed(page, held));
                return new CommandPage(RecordReadStatus.Unavailable,
                    read.Fault == RecordFault.None ? RecordFault.IoFailure : read.Fault, _prefix, _sequence + 1,
                    Trimmed(page, held));
            }

            private CommandPage Damaged(FrameScanOutcome outcome, RecordedCommand[] page, int held)
            {
                bool torn = outcome == FrameScanOutcome.Incomplete;
                return new CommandPage(torn ? RecordReadStatus.Incomplete : RecordReadStatus.Unavailable,
                    torn ? RecordFault.IncompleteTail : RecordFault.Corrupt, _prefix, _sequence + 1,
                    Trimmed(page, held));
            }

            private static ImmutableArray<RecordedCommand> Trimmed(RecordedCommand[] page, int held)
            {
                var exact = new RecordedCommand[held];
                for (int i = 0; i < held; i++) exact[i] = page[i];
                return ImmutableArray.Create(exact);
            }
        }

        //◆ Invariant:    Read forward over the exact Evidence prefix under each ask's fact and byte limits.
        private sealed class EvidenceReader : IEvidenceFactReader
        {
            private readonly IRecordFile _file;
            private readonly RecordPrefix _prefix;
            private readonly long _maximumRowBytes;
            private long _at;
            private string _chain;
            private long _sequence;
            private RecordFormat? _format;

            internal EvidenceReader(IRecordFile file, RecordPrefix prefix, long maximumRowBytes)
            {
                _file = file;
                _prefix = prefix;
                _maximumRowBytes = maximumRowBytes;
                _chain = RecordFraming.GenesisChainDigest;
                _sequence = -1;
            }

            public EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (maximumFacts <= 0 || maximumBytes <= 0)
                    return new EvidencePage(RecordReadStatus.Refused, RecordFault.Invalid, _prefix, _sequence + 1,
                        ImmutableArray.Create(new RecordedEvidence[0]));
                long room = (_prefix.End - _at) / RecordFraming.OverheadBytes + 1;
                var page = new RecordedEvidence[(int)Math.Min((long)maximumFacts, room)];
                int held = 0;
                long bytes = 0;
                while (held < page.Length && _at < _prefix.End)
                {
                    FileReadAnswer head = _file.ReadAt(_at, RecordFraming.HeadBytes, cut, cancellation);
                    if (head.Standing != FileIoStanding.Completed) return Stopped(head, page, held);
                    FrameHeadScan scan = RecordFraming.ScanHead(head.Bytes, _maximumRowBytes);
                    if (scan.Outcome != FrameScanOutcome.Frame) return Damaged(scan.Outcome, page, held);
                    long frameBytes = RecordFraming.FrameBytes(scan.PayloadLength);
                    if (_at + frameBytes > _prefix.End) return Damaged(FrameScanOutcome.Corrupt, page, held);
                    if (bytes + frameBytes > maximumBytes)
                    {
                        if (held > 0) break;
                        return new EvidencePage(RecordReadStatus.Refused, RecordFault.Capacity, _prefix,
                            _sequence + 1, ImmutableArray.Create(new RecordedEvidence[0]));
                    }
                    FileReadAnswer tail = _file.ReadAt(_at + RecordFraming.HeadBytes,
                        scan.PayloadLength + RecordFraming.DigestBytes, cut, cancellation);
                    if (tail.Standing != FileIoStanding.Completed) return Stopped(tail, page, held);
                    FrameScan frame = RecordFraming.Authenticate(_chain, head.Bytes, tail.Bytes, scan.PayloadLength);
                    if (frame.Outcome != FrameScanOutcome.Frame) return Damaged(frame.Outcome, page, held);
                    if (frame.Sequence != _sequence + 1) return Damaged(FrameScanOutcome.Corrupt, page, held);
                    _chain = frame.ChainDigest;
                    _sequence = frame.Sequence;
                    _at = _at + frameBytes;
                    bytes = bytes + frameBytes;
                    if (frame.Sequence == 0)
                    {
                        //◆ Invariant:    Authenticate the stated Evidence format before decoding any row body.
                        StreamHeadDecode stated = RecordFactPayloads.DecodeStreamHead(frame.Payload);
                        if (!stated.Valid) return Damaged(FrameScanOutcome.Corrupt, page, held);
                        _format = stated.Format;
                        continue;
                    }
                    if (!_format.HasValue) return Damaged(FrameScanOutcome.Corrupt, page, held);
                    RecordedEvidenceDecode decoded = RecordFactPayloads.DecodeEvidence(frame.Payload, frame.Sequence,
                        _format.Value);
                    if (!decoded.Valid) return Damaged(FrameScanOutcome.Corrupt, page, held);
                    page[held] = decoded.Fact;
                    held++;
                }
                return new EvidencePage(held == 0 ? RecordReadStatus.End : RecordReadStatus.Read, RecordFault.None,
                    _prefix, _sequence + 1, Trimmed(page, held));
            }

            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            {
                return _file.Close(cut, cancellation);
            }

            private EvidencePage Stopped(FileReadAnswer read, RecordedEvidence[] page, int held)
            {
                if (read.Standing == FileIoStanding.Expired)
                    return new EvidencePage(RecordReadStatus.Expired, RecordFault.None, _prefix, _sequence + 1,
                        Trimmed(page, held));
                if (read.Standing == FileIoStanding.Cancelled)
                    return new EvidencePage(RecordReadStatus.Cancelled, RecordFault.None, _prefix, _sequence + 1,
                        Trimmed(page, held));
                return new EvidencePage(RecordReadStatus.Unavailable,
                    read.Fault == RecordFault.None ? RecordFault.IoFailure : read.Fault, _prefix, _sequence + 1,
                    Trimmed(page, held));
            }

            private EvidencePage Damaged(FrameScanOutcome outcome, RecordedEvidence[] page, int held)
            {
                bool torn = outcome == FrameScanOutcome.Incomplete;
                return new EvidencePage(torn ? RecordReadStatus.Incomplete : RecordReadStatus.Unavailable,
                    torn ? RecordFault.IncompleteTail : RecordFault.Corrupt, _prefix, _sequence + 1,
                    Trimmed(page, held));
            }

            private static ImmutableArray<RecordedEvidence> Trimmed(RecordedEvidence[] page, int held)
            {
                var exact = new RecordedEvidence[held];
                for (int i = 0; i < held; i++) exact[i] = page[i];
                return ImmutableArray.Create(exact);
            }
        }
    }
}
