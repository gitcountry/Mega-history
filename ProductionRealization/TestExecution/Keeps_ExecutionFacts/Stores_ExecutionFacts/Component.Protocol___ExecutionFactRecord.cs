//◆ Preserve typed execution facts in two independent append courses and latch the first proposed terminal.
//◆ Best-known arts: append-only log; single-writer exclusion; atomic first-writer-wins terminal.
//◇ Minimal sufficiency: ordinary owned file handles replace grants, catalogs and a transaction framework.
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
        private readonly IRecordRetirement _retirement;
        private readonly RecordCourseState _state;
        private readonly TimeProvider _time;
        private readonly long _maximumRowBytes;
        private IRecordFile _commandsFile;
        //◆ Null until an actual Evidence operation establishes it, and null again after retirement. A course that
        //◆  records no Evidence therefore holds no second handle and owes no second close.
        private IRecordFile _evidenceFile;
        //◆ The purpose this course's own accepted Open was given, so a later Evidence acquisition opens under that
        //◆  exact purpose rather than inventing one for a recovery course.
        private RecordOpenPurpose _purpose;
        //◆ The binding this course's own accepted Open established, immutable for its whole tenure. Evidence reads it
        //◆  instead of the Commands stream's prefix field, so establishing Evidence touches no Commands state, and an
        //◆  Evidence fact that names a command is judged against it without any Commands read or row lookup.
        //◇ Published, like the prefixes and handles, before the atomic exchange that marks this course open.
        private ExecutionBinding _binding;
        //◆ The format this course's Evidence stream states, set alongside the Evidence handle by the acquisition
        //◆  that established it. Every Evidence append and every Evidence row read back at its locator uses it.
        private RecordFormat _evidenceFormat = RecordFactPayloads.WriteFormat;
        //◆ The format this course's Commands stream states, set alongside the Commands handle by the accepted Open
        //◆  that established it. A command row read back at its own locator is decoded by it, because the command
        //◆  meaning's layout differs between formats. Appends need no such choice: only a live course appends a
        //◆  command fact, and the Live gate below admits only a stream stating the format this cut writes.
        private RecordFormat _commandsFormat = RecordFactPayloads.WriteFormat;

        internal ExecutionFactRecord(IRecordFiles files, IRecordRetirement retirement, RecordCourseState state,
            TimeProvider time, long maximumRowBytes)
        {
            _files = files;
            _retirement = retirement;
            _state = state;
            _time = time;
            _maximumRowBytes = maximumRowBytes;
        }

        //◆ Acquire Commands under its own slot and establish that one stream's authenticated prefix: a new stream
        //◆  receives its own head frame, an existing one is replayed so every accepted fact, the accepted activation
        //◆  and the latched terminal are restored before any new append. A torn or damaged stream refuses the open and
        //◆  leaves the bytes untouched; repair is owed and never happens here.
        //◆ Open never touches Evidence: it opens no second handle and writes no second head; the first actual
        //◆  Evidence operation establishes it under the Evidence slot. An unreachable or damaged Evidence stream
        //◆  therefore cannot refuse an open, and ordinary Commands never waits for Evidence I/O.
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

        //◆ Retire through the one retirement course: Evidence and every acting native operation end before Commands
        //◆  exclusion is released, and the course is only marked retired once both files actually closed.
        //◆ Close takes both slots, so an Evidence operation still acting refuses this close Busy and releases nothing,
        //◆  and an Evidence handle whose end this course has not observed keeps it from reporting itself retired. An
        //◆  Evidence stream that was never established has no handle to close and is closed vacuously: that is an
        //◆  absent obligation, not a hidden one.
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
                    //◆ Owned cleanup first: this course cannot report itself retired, or release Commands
                    //◆  exclusion, while a handle it already asked to close is still held.
                    ReaderCloseAnswer owed = Drain(cut, cancellation);
                    if (owed.Status != ReaderCloseStatus.Retired)
                        return new RecordCloseAnswer(false, false, owed.Fault);
                    RecordCloseAnswer answer = _retirement.Close(_commandsFile, _evidenceFile, cut, cancellation);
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
                //◆ Existing means this retry's canonical payload equals the accepted row's byte for byte, so the fact
                //◆  just rebuilt from the caller's own request is that accepted admission; no row has to be read back.
                return new CommandWriteAnswer(write, Settled(write) ? fact : null, _state.Terminal);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ FreshIssued is returned only for a durably flushed first issuance of this exact admission under the
        //◆  caller's original cut. An already issued attempt, an already recorded result, an uncertain append and a
        //◆  lapsed cut all answer without dispatch permission, so no second external effect can follow.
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
                //◆ Authority is established before any accepted fact is borrowed: the admission row this course holds
                //◆  must name the supplied execution, sequence and admission, and the supplied operation must be the
                //◆  one that admission authored, bound to this course's own root, execution and activation. A foreign
                //◆  or changed reference, operation or operation binding is refused here, so it
                //◆  can never read a valid course's issuance or result out of a row it does not own.
                CommandFact admitted = Materialize(rows.Admission, cut, cancellation, out standing, out fault);
                if (admitted == null)
                    return Unissued(WriteStatusOf(standing, fault), fault);
                if (!Names(admitted, command, operation) || !BindsThisCourse(operation.Binding))
                    return Unissued(FactWriteStatus.Refused, RecordFault.ForeignBinding);
                //◆ Only then is an already settled attempt answered from its own accepted row, so the caller receives
                //◆  the exact issuance or result that was committed. A changed attemptId is a legitimate retry of the
                //◆  same documented operation: it still receives the original accepted issuance or result and never a
                //◆  second FreshIssued.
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
                //◆ A retained unknown with no recorded issuance still denies a fresh effect: the command may in fact
                //◆  have completed, so nothing new is authorized and the answer names that standing.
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

        //◆ The completed fact and the terminal this fact proposes land in one frame, so no accepted terminal can exist
        //◆  without its supporting fact. The accepted terminal stays the first latched one; a later proposal is
        //◆  preserved as that fact's own proposal and never replaces it.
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
                //◆ An admission is always required: a result for a command this course never admitted has nothing to
                //◆  name. An issuance is required only when one was recorded.
                if (rows == null || rows.Admission == null)
                    return Rejected(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                FileIoStanding standing;
                RecordFault fault;
                RecordRow source = rows.Issuance ?? rows.Admission;
                CommandFact accepted = Materialize(source, cut, cancellation, out standing, out fault);
                if (accepted == null) return Rejected(WriteStatusOf(standing, fault), fault);
                //◆ The accepted row must name this exact command and the attempt must name the issuance actually
                //◆  recorded; the same law governs a retained unknown, so the two cannot drift.
                //◇ A null issuance says no state-changing effect issuance was recorded. It does not say nothing was
                //◇ performed: a read-only verification or wait performs real provider reads and polls with no
                //◇ attempt (Surface.Offered___BrowserEffects.cs, and PageLifecycle.Valid requires Attempt null for
                //◇ those intents), and a pure settings command or a definite pre-dispatch failure has none either.
                //◇ Whatever observations the caller supplies are stored exactly as given.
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

        //◆ A retained unknown occupies its own slot, never the completed-result slot, so a later observed result for
        //◆  the same command is a second accepted fact rather than a conflict. A result already accepted is the
        //◆  command's settled outcome, so an uncertainty cannot be recorded after it.
        //◆ Record keeps the raw unknown exactly as given: the typed uncertainty kind, the supplied observations and
        //◆  the caller's own continuation and soft-failure count. It classifies nothing and counts nothing.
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
                //◆ The completed result is immutable, so a new unknown cannot be recorded against a command whose
                //◆  outcome this course already accepted. An unknown already in its own slot still converges on an
                //◆  exact retry, so a reply lost after the result landed is answered from the row, never conflicted.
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

        //◆ A lifecycle fact is keyed by its own identity, not by a command, so it needs no admission. When it does
        //◆  name a command, that command must be one this course admitted and the reference must match exactly, so a
        //◆  lifecycle observation cannot be attributed to a foreign command.
        public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        {
            return RecordLifecycle(fact, terminal, false, cut, cancellation);
        }

        //◆ The live and the recovery entry share this one body. Only the recovery entry may pass an operational
        //◆  observation, and only the closed-recording gate reads it: every other law here judges both entries
        //◆  identically, so a live caller cannot reach the post-closure exception whatever fact it supplies.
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
                return WriteRow(CommandFactKind.Lifecycle, fact.Identity,
                    RecordFactPayloads.BuildLifecycle(fact, proposed), proposed, operational, cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }


        //◆ After closure no new live recording key is accepted, while an exact retry of an already accepted key
        //◆  still converges on its established fact and the handoff this closure hands over stays appendable.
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

        //◆ The handoff binds the Evidence prefix this course actually accepted, so a supplied prefix must match it
        //◆  exactly and a changed one conflicts. A course that has not established Evidence has accepted no Evidence
        //◆  prefix, so any supplied one conflicts and the handoff legitimately owes until Evidence exists. An absent
        //◆  Evidence prefix is admitted only as the caller's declared degradation, carried in the fact's own
        //◆  EvidenceFault. The answer returns the Commands prefix as it stands
        //◆  after this row landed, which is why no Commands digest is ever inside the row that produces it.
        //◆ Accepting a handoff states nothing about writer release: only ReadReleasedHandoff witnesses that.
        public FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation)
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
                //◆ An accepted handoff converges on its own row before a supplied Evidence prefix is judged: a
                //◆  course that has not established Evidence has accepted no prefix, so only a new key is judged
                //◆  against one.
                if (AcceptedRow(CommandFactKind.Handoff, handoff.Identity) == null && handoff.Evidence != null
                    && !SamePrefix(_state.Prefix(RecordStream.Evidence), handoff.Evidence))
                    return Answer(FactWriteStatus.Conflict, RecordFault.ForeignBinding);
                return WriteRow(CommandFactKind.Handoff, handoff.Identity,
                    RecordFactPayloads.BuildHandoff(handoff), null, cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ Preserve one window promise exactly as its producer bound it: the frames it names, in its order, with its
        //◆  own trigger class, obligation, profile digest, times, clamping and declared missing extents. Record
        //◆  serializes the supplied immutable fact and promises nothing else: it forms no second frame catalogue,
        //◆  recalculates no frame union, and opens, decodes or verifies no media behind the declared relative paths,
        //◆  whose bytes the caller owns and has already flushed.
        //◆ A frame set too large for one row is answered Capacity, and encoding stops near the bound rather than
        //◆  running to the caller's frame count to discover that. Splitting or re-cadencing an oversized window is
        //◆  the capture owner's decision, never Record's.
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

        //◆ One promised still, kept whole: its command, obligation and the single frame it names, with that frame's
        //◆  own content binding, session, observed times, representation and sequence exactly as supplied.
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

        //◆ The required resource series, kept exactly as the sampler observed it: each measured quantity carries its
        //◆  own disposition and the number actually supplied, the machine's busy and capacity spans stay two separate
        //◆  quantities, and every own process keeps its exact pid and birth moment. Nothing is derived or defaulted.
        //◆ This is the operation that establishes Evidence when it is the first to need it, under the Evidence slot
        //◆  alone, so it neither borrows the Commands slot nor waits for it.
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

        //◆ An observed degradation, recorded so a consumer keeps its missing or degraded truth rather than reading an
        //◆  absence as completeness. Record classifies nothing: the typed kind, the raw reason, the missing extent and
        //◆  the obligation are stored exactly as given, and nothing invents an owner for an unassigned gap.
        //◆ A gap that does name a command must name one of this execution: that is judged against the immutable
        //◆  binding this course's own open established, folded as the filesystem folds the execution identity. A
        //◆  foreign execution is refused rather than stored, because the caller supplying a reference is not what
        //◆  makes the attribution lawful. A null reference stays null and is never replaced by a current command.
        //◆ A stated origin must be one of the closed set, because a value outside it would encode a code no reader
        //◆  can decode back into a source. An absent origin is lawful and is NOT refused: it is this row's own
        //◆  honest statement that its source was never established, which is what keeps a permanent-refusal
        //◆  disclosure of an invalid row writable rather than permanently refused in turn.
        //◇ The checks read one immutable field and one closed value, so they need no Commands read, no admission map
        //◇ lookup and no lock: Evidence still never waits on Commands I/O.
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

        //◆ Absent, or one declared EvidenceSourceKind. Out of range is refused at this boundary rather than written
        //◆  as a code, and is never quietly folded to the unestablished value: dropping a producer's own statement
        //◆  would hide the defect that produced it.
        private static bool StatedOrigin(EvidenceSourceKind? origin)
        {
            return !origin.HasValue || (origin.Value >= EvidenceSourceKind.BrowserFrames
                && origin.Value <= EvidenceSourceKind.FailureVideo);
        }

        //◆ Activity nobody could attribute to a command, kept exactly as observed, in its own independent Evidence
        //◆  slot: never the mandatory Commands course, and never a command owner invented for it. Like the resource
        //◆  series and the generic gap, this stays writable while this writer is live and is not sealed by an
        //◆  accepted capture closure, because none of the three is a frame-producing promise that closure seals.
        //◇ This carries no command reference at all, so it needs no ThisExecution check: there is nothing foreign
        //◇ to attribute, by the same shape the Commands-side diagnostic fact already had.
        //◇ Received, Dropped, DroppedBytes and CallbacksActing are counts: a negative value is refused before
        //◇  anything is appended, never silently accepted or clamped.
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

        //◆ Seal the capture by binding the exact window, still and gap sets the caller supplied. Every identity named
        //◆  must be one this course actually recorded, checked against the Evidence stream's own accepted row keys
        //◆  alone: a name this course never recorded is refused rather than sealed over. Nothing is added, removed,
        //◆  reordered or deduplicated, and no membership is recalculated, because the frame union and the closed job
        //◆  set belong to the capture and media owners.
        //◆ An accepted closure is an immutable snapshot of what its producer declared. It seals new window and still
        //◆  promises and a second differing closure, all refused Closed, while an exact retry of an already accepted
        //◆  key still converges on its established fact. It does not seal the resource series or the generic gap
        //◆  family: both stay writable while this writer is live, and neither amends the snapshot.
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

        //◆ Every identity in a supplied set names a fact this course actually accepted on the Evidence stream. The
        //◆  check reads this stream's own row keys, which a replay restores, so it needs no payload and no rescan
        //◆  from the stream's genesis. A default set names nothing and is admitted as naming nothing.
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

        //◆ Persist one canonical job definition verbatim, after the capture it unions has closed: the persisted
        //◆  definition itself is what makes the background video owed, so no separate pending marker is written.
        //◆ Every job member must belong to the exact accepted capture closure. A failed closure read preserves
        //◆ its fault and admits no job.
        //◇ Record validates required shape and its own relationships only. Canonical identity, grouping, clock
        //◇  domain, profile and tick extent are IWindowUnion.Merge's own pure decision, never revalidated here
        //◇  -- a second opinion that could disagree with the producer would be worse than none -- and Record
        //◇  forms no frame catalogue, copy or identity of its own.
        private FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        {
            if (job == null || string.IsNullOrEmpty(job.JobId))
                return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
            //◆ A job's meaning is the windows it unions, and every job the merge returns is formed from closed
            //◆  windows, so a definition naming none has no canonical membership for Record to persist. A default
            //◆  and an empty set are both refused here and neither is silently read as the other.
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

        //◆ Preserve one observation of a defined job's own work, verbatim. Exactly one terminal observation is
        //◆  accepted per job: the same frozen terminal converges, a differing one conflicts even from another
        //◆  attempt, and a job whose terminal slot is still empty can be settled later by a real attempt. Pending
        //◆  and Processing are not terminal, so a deferred or failed attempt closes nothing by invention, and an
        //◆  earlier attempt's observation is never rewritten when a later one progresses.
        //◇ Record preserves the producer's standing and reported output; it decides no qualification and verifies
        //◇ no bytes. Neither a deferral nor an absence of observations proves a death or an encoder start.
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

        //◆ Retain the producer's qualified output once under its own identity, with its reported bytes and
        //◆  provenance exactly as given. A still carries no video job, so an absent JobId is lawful and none is
        //◆  invented; a supplied one must name a job this record defined.
        //◇ Accepting this fact retains a report. Record decodes and verifies no image or video, so acceptance is
        //◇ never a claim that the named bytes were checked here.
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

        //◆ Preserve one input frame's established absence, with its own raw reason. The named job must already
        //◆  hold an accepted terminal standing of Completed, because an irrecoverable job never produced the
        //◆  output that stands in for the frame.
        //◇ The worker owns the deletion, the completed-output qualification and the retained-still exclusion.
        //◇ Accepting this observation is not permission to delete anything, and Record rebuilds no catalogue of
        //◇ removed frames to second-guess the frame the worker selected.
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
                //◇ Checked only for a key that does NOT yet stand, so an accepted row — including a historical
                //◇ one of another disposition — still reaches the unchanged convergence and conflict law below.
                if (absence.Absence != Disposition.Absent
                    && _state.EvidenceRow(EvidenceKey(EvidenceFactKind.InputAbsence, absence.FrameId)) == null)
                    return Answer(FactWriteStatus.Refused, RecordFault.Invalid);
                return WriteEvidenceRow(EvidenceFactKind.InputAbsence, absence.FrameId,
                    RecordFactPayloads.BuildAbsence(absence), cut, cancellation);
            }
            finally { _state.EndOperation(RecordStream.Evidence); }
        }

        //◆ Read one accepted Evidence row back at its own locator and authenticate it against that row's canonical
        //◆  identity: two bounded reads of known extents, never a walk from the stream's genesis and never a
        //◆  retained copy of the fact.
        //◆ Precondition: this course holds the Evidence write handle. Its one caller enters through EvidenceReady,
        //◆  which refuses a finalized course holding none and otherwise returns only once Establish has set it.
        //◇ An accepted Evidence locator alone does NOT imply that handle: a read-only seal folds this stream's rows
        //◇ and accepts its prefix while acquiring no writer, so the caller's own gate is the guarantee here.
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

        //◆ The one authority every recovered fact passes: this course's own accepted open both named the recovery
        //◆  purpose and took the same single-writer exclusion every open takes, which the operating system grants
        //◆  only once no other writer holds the stream. That pair is the verified end of live ownership. An ordinary
        //◆  live course is refused here, because a writer guessing at its own owner's end is exactly what may not
        //◆  propose a recovered closure or terminal. Null when this course holds that authority.
        //◇ Opened is the fence the accepted open publishes last, after the purpose and the binding, so reading it
        //◇ true is what makes this course's own purpose visible. Nothing is inferred from a timeout, a heartbeat, a
        //◇ process probe or an absent reply, and no repair is implied: this permits appending facts, nothing else.
        private FactWriteAnswer Recovering()
        {
            if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (_purpose != RecordOpenPurpose.Recovery)
                return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
            return null;
        }

        //◆ The recovery course's own observation of the previous owner's ended life, with the terminal that
        //◆  observation proposes. A recovered fact is not a second kind of fact: it is stored, keyed and judged as
        //◆  the lifecycle fact it is, so an exact retry answers Existing from the original bytes, a changed meaning
        //◆  under that identity conflicts, and the first latched terminal stays latched however a later proposal
        //◆  arrives. The proposal is preserved as this fact's own, never as a replacement of an accepted one.
        //◆ An inert Participant observation of this recovery course is also appendable after the recording closed
        //◆  and before it is finalized, because it names who was present and elects, ends and commands nothing. Its
        //◆  whole shape is validated here, not its kind tag alone, so no closure, effect, command or terminal claim
        //◆  rides a nominally safe fact through the closed gate; any other fact stays refused there as it is today.
        public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
            MonotonicCut cut, CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? RecordLifecycle(fact, terminal, InertParticipantObservation(fact, terminal), cut,
                cancellation);
        }

        //◆ The whole shape an operational Participant observation must hold: the runtime host or the shared video
        //◆  worker it actually identified, that process's own positive identity and real birth, and no second claim
        //◆  of any kind -- no proposed terminal, command attribution, effect, terminal delivery, own closure or
        //◆  session. An absence has no occurrence source: a not-present finding carries none at all, because an
        //◆  unknown tick still leaves a UTC bracket that would claim when the process went. Any other value leaves
        //◆  an ordinary lifecycle fact, which a closed recording refuses.
        //◇ Read as the fourth exception's precondition, stated in code rather than promised in a comment: with only
        //◇ the Kind tag checked, a caller could smuggle a closure or effect claim past the closure gate.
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

        //◆ Seal a capture whose own producer never closed it. Every window, still and gap identity supplied must be
        //◆  one this record actually accepted, exactly as a live closure requires, so a recovery course cannot seal
        //◆  over a name that was never recorded. Record reconstructs no membership: the sets are the caller's.
        public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? CloseCapture(closure, cut, cancellation);
        }

        //◆ Close a recording whose own writer stopped before closing it. An already accepted closure still converges
        //◆  on its established fact, and the handoff a closure hands over stays appendable after it.
        public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? CloseRecording(closure, cut, cancellation);
        }

        //◆ Persist a reconstructed job definition verbatim, after the capture it unions has actually closed, which a
        //◆  recovered closure satisfies exactly as a live one does. The canonical identity, the grouping, the clock
        //◆  domain, the profile and the tick extent stay the pure merge rule's: recovery is not permission to form a
        //◆  second opinion about which windows belong together, so Record validates the supplied job against its own
        //◆  accepted window rows and appends it, deriving no union of its own.
        public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? DefineJob(job, cut, cancellation);
        }

        //◆ Hand over a recording the previous owner left unhanded. The bound Evidence prefix must be the one this
        //◆  recovery course itself accepted, so a prefix from another tenure conflicts rather than being adopted.
        public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff,
            MonotonicCut cut,
            CancellationToken cancellation)
        {
            FactWriteAnswer recovering = Recovering();
            return recovering ?? BindHandoff(handoff, cut, cancellation);
        }

        //◆ Bind this record's own stable Evidence prefix and close the Evidence stream against every later append,
        //◆  so the extent a finalized fact names stays that stream's end. The answer's own Prefix is the
        //◆  submission's acknowledgement, not necessarily the stable boundary (an exact retry's Existing answer
        //◆  may carry a later Publication-grown Commands extent); a reader binds to ReadSources().FinalizedCommands
        //◆  instead.
        //◆ Finalizing proposes no terminal: the accepted outcome is whatever the facts already elected, and this
        //◆  row only names that basis. Evidence completeness is separate from automation failure, so Degraded/Owed
        //◆  leaves the accepted terminal untouched and Complete never retroactively succeeds a failed execution.
        //◆ Both slots are taken because this operation reads and seals Evidence while appending to Commands: no
        //◆  concurrent Evidence append can extend the prefix being bound, and the seal is written where it is read.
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
                    //◆ The Evidence stream's own standing is read but no stream is brought into being here:
                    //◆  finalizing never writes an Evidence byte to find out what this execution recorded, and an
                    //◆  unproved Evidence flush must be settled before its extent may be bound as durable.
                    if (_state.Unestablished(RecordStream.Evidence))
                        return Answer(FactWriteStatus.Unavailable, RecordFault.Unestablished);
                    if (_evidenceFile != null)
                    {
                        FactWriteAnswer settled = Settle(RecordStream.Evidence, _evidenceFile, cut, cancellation);
                        if (settled != null) return settled;
                    }
                    //◆ An accepted finalization converges on its own row before its prerequisites are judged again,
                    //◆  so a lost reply to an exact retry is answered from the row rather than re-litigated. That
                    //◆  convergence stands ahead of the seal read below, so an accepted boundary is answered from
                    //◆  the row alone and never reopens an origin Evidence stream that may since have gone.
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

        //◆ What this record can prove before accepting a finalization: the live recording is closed, an accepted
        //◆  terminal exists and this fact names that exact basis; the supplied Evidence prefix matches the one this
        //◆  course accepted -- a changed extent conflicts, and a course holding no Evidence prefix admits only an
        //◆  absent supplied one (an execution that recorded no Evidence binds no boundary; a fresh course instead
        //◆  reaches that prefix through the read-only seal below). Complete is refused unless an Evidence prefix
        //◆  and an accepted capture closure both exist.
        //◇ Not the completeness rule itself: which obligations a policy required and whether they were met is
        //◇  IEvidenceCompleteness's own pure decision. This refuses only what the record's own bytes contradict --
        //◇  Complete over a nonexistent stream, or over promises never sealed; Owed/Degraded pass through unchanged.
        private FactWriteAnswer Finalizable(FinalizedFact finalized)
        {
            //◆ One finalized boundary per record. An exact retry never reaches here, so this is a second DIFFERING
            //◆  finalization, which would leave a reader two answers about where this record stably ends.
            if (_state.Finalized) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (!_state.RecordingClosed) return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
            TerminalSnapshot accepted = _state.Terminal;
            if (accepted == null || accepted.Basis == null)
                return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
            if (finalized.Terminal.Kind != accepted.Basis.Kind
                || !string.Equals(finalized.Terminal.FactId, accepted.Basis.FactId))
                return Answer(FactWriteStatus.Refused, RecordFault.ForeignBinding);
            //◇ Not a redundant second check of the supplied extent: the accepted row's Evidence latch is filled from
            //◇  this same course prefix, so proving them equal here is what makes that latch the row's own extent.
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

        //◆ A fresh course may have to seal an Evidence stream it never wrote (a previous owner released it, so
        //◆  there is no reason to append, and establishing one just to find out is forbidden). The boundary is
        //◆  therefore READ, never written: one drained acquisition denying writers, one bounded authenticating
        //◆  walk accepting this stream's own rows and prefix, immediate release on every path, and null when
        //◆  there is nothing to bind this way (every existing answer stands).
        //◆ The supplied extent must be the stream's WHOLE current physical extent before the walk runs -- a
        //◆  shorter or longer file conflicts rather than sealing a prefix short of later committed Evidence.
        //◆  This is a fresh seal's own latest-extent law, distinct from a handoff read's historical prefix.
        //◆  Nothing is created or repaired: no truncate, a torn tail stays torn, an absent file is this
        //◆  answer's own refusal rather than an invented empty one.
        //◇ A close request is not an ended custody: a release that did not retire blocks the seal, keeping the
        //◇  handle owed until the next attempt's own drain observes its end.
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
            RecordPrefix actual = Scan(file, binding, RecordStream.Evidence, opened.Length, supplied.End, true, cut,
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

        //◆ Where a copy of this finalized record stands, kept under its own identity. Local readiness and a
        //◆  configured copy's outcome are therefore two separate accepted facts: a later failed configured copy is
        //◆  its own row and erases nothing about the verified local one, and neither can overwrite the other. An
        //◆  exact retry converges on its row and a changed meaning under an accepted identity conflicts.
        //◆ A publication names the stable finalized boundary, not this stream's growing end, which is why these rows
        //◆  are the operational tail a reader sees after FinalizedCommands rather than part of it.
        //◇ Accepting this fact records a report of a copy. Record performs no copy, reads no destination and
        //◇ verifies no bytes there, so acceptance is never a claim that the named destination holds anything.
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
                    //◆ There is nothing to publish until this record is finalized: a published pair whose Commands
                    //◆  extent nobody has fixed would name bytes that are still growing.
                    if (!_state.Finalized) return Answer(FactWriteStatus.Refused, RecordFault.PrerequisiteMissing);
                    if (!SamePrefix(_state.FinalizedCommands, publication.Commands))
                        return Answer(FactWriteStatus.Conflict, RecordFault.ForeignBinding);
                    //◆ The Evidence extent compared is the FINALIZED ROW's own, exactly as the Commands extent above
                    //◆  is, because that stable pair is what a publication names. A course that reopened an already
                    //◆  finalized record holds no Evidence prefix of its own, and reading one there refused the
                    //◆  record's own bound extent as foreign. A foreign, grown, truncated or re-chained extent still
                    //◆  conflicts, and a row that bound no Evidence still admits only an absent one.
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

        //◆ Copy the supplied accepted prefixes into this binding's own two stream files beneath a caller-owned
        //◆  stage, then answer with the pair re-validated from that copy. Both streams are copied under this
        //◆  course's own slots, so a close while the copy acts is refused rather than reporting retirement, and
        //◆  another execution's course is untouched.
        //◆ Each copied stream's own head frame still states the origin it was written for, so only the read root
        //◆  differs from the supplied prefixes. Nothing is reserialized, no whole stream is held in memory, and the
        //◆  authenticated walk is one forward pass per file rather than a scan from genesis per frame.
        //◇ It decides no artifact membership and copies no retained payload.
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
                    //◆ Absent Evidence stays absent: no second file is created so that a later reader cannot find
                    //◆  an empty healthy stream where this execution never had one.
                    if (evidence == null)
                        return new SourceRead(RecordReadStatus.Read, RecordFault.Missing, copiedCommands, null, null,
                            null);
                    RecordPrefix copiedEvidence = Staged(evidence, RecordStream.Evidence, stage, cut, cancellation,
                        out status, out fault);
                    if (copiedEvidence == null)
                        return new SourceRead(status, fault, copiedCommands, null, null, null);
                    //◇ Finalized stays null here even for a finalized execution: this answer is the raw pair this
                    //◇ copy proved, and the bracketing validation binds each prefix to a fixed extent rather than
                    //◇ decoding bodies. A consumer that needs the finalized boundary of the copy reads it with
                    //◇ ReadSources at the stage root, which is one walk that already decodes it; re-deriving it here
                    //◇ would be a second pass over the same bytes for an answer this operation does not promise.
                    return new SourceRead(RecordReadStatus.Read, RecordFault.None, copiedCommands, copiedEvidence,
                        null, null);
                }
                finally { _state.EndOperation(RecordStream.Evidence); }
            }
            finally { _state.EndOperation(RecordStream.Commands); }
        }

        //◆ The scope a staged copy is allowed to touch: a Commands prefix bound to a real origin, an Evidence
        //◆  prefix only of its own stream and own execution/activation when one is supplied, and a named stage that
        //◆  is not the origin root the prefixes were accepted under. No root is defaulted, inferred from a working
        //◆  directory or adopted.
        private static bool Stageable(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage)
        {
            if (stage == null || string.IsNullOrEmpty(stage.Identity)) return false;
            if (commands == null || commands.Stream != RecordStream.Commands || commands.Binding == null
                || commands.Binding.Root == null || string.IsNullOrEmpty(commands.Binding.Root.Identity)
                || !RecordNames.ValidExecutionId(commands.Binding.ExecutionId)) return false;
            if (string.Equals(stage.Identity, commands.Binding.Root.Identity,
                StringComparison.OrdinalIgnoreCase)) return false;
            if (evidence == null) return true;
            return evidence.Stream == RecordStream.Evidence && evidence.Binding != null
                && string.Equals(evidence.Binding.ExecutionId, commands.Binding.ExecutionId,
                    StringComparison.OrdinalIgnoreCase)
                && string.Equals(evidence.Binding.ActivationId, commands.Binding.ActivationId);
        }

        //◆ One stream's staged copy: validate the supplied prefix against its real origin through the ordinary
        //◆  binding path, copy exactly [0,End) frame by frame when the stage file is new, and re-validate the copy
        //◆  at the stage root. A stage file already holding exactly this prefix is reused untouched; one holding
        //◆  anything else is never adopted. Null with its own status and fault on every refusal.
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
                FileOpenAnswer opened = _files.Open(staged, stream, _purpose, cut, cancellation, out destination);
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
                        //◆ A stage file of another extent is someone else's or a partial attempt. It is refused
                        //◆  rather than extended or truncated, so no copy is ever grown onto foreign bytes; the
                        //◆  caller that owns the stage removes it before retrying.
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
            //◆ The answer is derived from the copy itself, at the stage root, so an identical existing stage file
            //◆  and a freshly written one are proved the same way and neither is taken on trust.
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

        //◆ Copy exactly [0,End) one frame at a time: read that frame's fixed head, then its declared payload and
        //◆  digest, and submit the whole frame. The caller's original cut governs every submission, and a frame is
        //◆  never split across submissions, so the stage file only ever holds complete frames. A newer origin tail
        //◆  beyond End is never read.
        //◇ Frame boundaries here are geometric only; the bracketing Bind calls before and after this copy are what
        //◇  authenticate the chain, never a per-frame check inside this loop.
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

        //◆ One frame's bytes as they stood in the source: its fixed head followed by the exact payload and digest
        //◆  that head declared, with nothing re-encoded.
        private static ImmutableArray<byte> Framed(ImmutableArray<byte> head, ImmutableArray<byte> tail)
        {
            byte[] frame = new byte[head.Length + tail.Length];
            for (int i = 0; i < head.Length; i++) frame[i] = head[i];
            for (int i = 0; i < tail.Length; i++) frame[head.Length + i] = tail[i];
            return ImmutableArray.Create(frame);
        }

        //◆ A stopped read keeps its own meaning: a lapsed cut or a withdrawn caller carries no fault, an actual
        //◆  failure carries one.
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

        //◆ Read the existing execution header, never create it: the stream's own head frame states the binding, so a
        //◆  caller holding only a folder identity learns the exact activation it must address.
        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        {
            return ReadHeader(root, null, executionId, cut, cancellation);
        }

        //◆ One combined answer over two streams: a usable Commands prefix with absent Evidence is Read/Missing/null,
        //◆  Evidence damage keeps that Commands prefix with Incomplete or Unavailable and a damage fault, and a
        //◆  Commands failure carries its own status with a null Commands prefix.
        //◆ Finalized and FinalizedCommands both come from that same Commands walk, and are both null for a source
        //◆  that was never finalized, so neither is ever invented. FinalizedCommands ends exactly after the
        //◆  finalized frame, which is why it differs from the current Commands prefix once an operational
        //◆  Publication tail has been appended: the stable boundary a consumer binds to does not move when that
        //◆  tail grows.
        //◆ An execution that recorded no Evidence has no Evidence file, so Read/Missing/null is what lazy absence
        //◆  reads as here. It is the truthful absence of a source, never an empty healthy one.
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
            //◆ A lapsed cut or a withdrawn caller is this read's own end, not a statement about Evidence, so it keeps
            //◆  its elapsed-first meaning rather than being reported as Evidence absence or damage.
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

        //◆ Witness an actual writer release at the original location. The probe opens the origin's own Commands file
        //◆  denying writers, which Windows refuses while any writer holds it, so Busy means a writer is still there
        //◆  and success means none is. A copied root is refused by the port itself, and no returned flag, accepted
        //◆  handoff or readable file is ever treated as release proof.
        //◆ WriterExcluded with PrerequisiteMissing means the writer is provably gone and no handoff was bound.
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
            RecordPrefix actual = Scan(file, binding, RecordStream.Commands, opened.Length, commands.End, false, cut,
                cancellation, out standing, out fault, out facts, out _, out _);
            Release(file, cut, cancellation);
            if (actual == null) return new ReleaseRead(ReleaseStatusOf(standing, fault), fault, null, null);
            if (!SamePrefix(actual, commands))
                return new ReleaseRead(ReleaseReadStatus.Refused, RecordFault.ForeignBinding, null, actual);
            if (facts.Handoff == null)
                return new ReleaseRead(ReleaseReadStatus.WriterExcluded, RecordFault.PrerequisiteMissing, null,
                    actual);
            return new ReleaseRead(ReleaseReadStatus.WriterExcluded, RecordFault.None, facts.Handoff, actual);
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
            FileOpenAnswer commandsOpen = _files.Open(binding, RecordStream.Commands, purpose, cut, cancellation,
                out commandsFile);
            if (commandsOpen.Standing != FileIoStanding.Completed)
                return Unopened(OpenStatusOf(commandsOpen.Standing, commandsOpen.Fault), commandsOpen.Fault);
            FileIoStanding standing;
            RecordFault fault;
            ScanFacts facts;
            RecordPrefix trusted;
            RecordPrefix commandsPrefix = Scan(commandsFile, binding, RecordStream.Commands, commandsOpen.Length,
                -1, true, cut, cancellation, out standing, out fault, out facts, out trusted,
                out bool unsupportedFormat);
            //◆ Only an exclusive recovery open may drop a torn tail, and only the one the walk itself proved. A live
            //◆  open answers exactly as it always has: Repaired leaves the walk's own standing and fault untouched
            //◆  for every stop it may not repair, including every stop of a live course.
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
            //◆ A live course records onto this stream, so it requires the format this cut writes: a retained older
            //◆  stream is completed by recovery instead, which reads and appends in that stream's own shape. The
            //◆  refusal happens before any append and releases the exclusion this attempt took, so the retained
            //◆  bytes are left exactly as they are and no other writer is locked out by the refused attempt.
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

        //◆ Establish Evidence on its first actual Evidence operation, under the Evidence slot the caller already
        //◆  holds: open this execution's own second file, give a new stream its head frame or replay an existing one,
        //◆  and accept that authenticated prefix. Null when Evidence is now established, otherwise this one
        //◆  operation's own refusal.
        //◆ The caller's original cut and withdrawal govern the acquisition, and a handle this attempt acquired stays
        //◆  owned until a close actually retires it, so a failed partial acquisition is cleanup and not a leak. The
        //◆  failure belongs to this operation alone: no whole-course standing is set, so the same course keeps
        //◆  recording Commands and a later attempt may still establish Evidence.
        private FactWriteAnswer Establish(MonotonicCut cut, CancellationToken cancellation)
        {
            if (_evidenceFile != null) return null;
            if (Drain(cut, cancellation).Status != ReaderCloseStatus.Retired)
                return Answer(FactWriteStatus.Unavailable, RecordFault.Unestablished);
            ExecutionBinding binding = _binding;
            IRecordFile file;
            FileOpenAnswer opened = _files.Open(binding, RecordStream.Evidence, _purpose, cut, cancellation, out file);
            if (opened.Standing != FileIoStanding.Completed)
                return Answer(WriteStatusOf(opened.Standing, opened.Fault), opened.Fault);
            FileIoStanding standing;
            RecordFault fault;
            ScanFacts stated;
            RecordPrefix trusted;
            RecordPrefix prefix = Scan(file, binding, RecordStream.Evidence, opened.Length, -1, true, cut,
                cancellation, out standing, out fault, out stated, out trusted, out _);
            //◆ The lazy Evidence acquisition takes the same repair as the Commands open, under the same purpose and
            //◆  the same single-writer exclusion over this execution's own second file, because it is the same
            //◆  acquiring walk of a stream this course exclusively owns.
            if (prefix == null)
            {
                FileIoStanding repairStanding;
                RecordFault repairFault;
                prefix = Repaired(file, _purpose, opened.Length, trusted, fault, cut, cancellation,
                    out repairStanding, out repairFault);
                if (prefix == null)
                {
                    Release(file, cut, cancellation);
                    return Answer(WriteStatusOf(repairStanding, repairFault), repairFault);
                }
            }
            //◆ This stream's own format, taken from the head this acquisition read or appended, and published with
            //◆  the handle it belongs to: a retained older Evidence stream is extended in its own shape.
            _evidenceFormat = stated.Format;
            _evidenceFile = file;
            _state.AcceptPrefix(prefix);
            return null;
        }

        //◆ Drop one proven torn tail on behalf of the walk that proved it, and answer with the exact prefix that walk
        //◆  retained. Four conditions gate it: this course's own open named the recovery purpose, which the operating
        //◆  system granted only because no other writer holds the stream; the walk stopped on a torn tail; that walk
        //◆  retained an authenticated extent; and the port's own coherence check agrees the file is still exactly the
        //◆  length the walk read. Nothing else is repaired, and nothing is read again: the retained prefix was
        //◆  authenticated frame by frame on the way to it, and the truncate's own answer states the file now ends
        //◆  there, so a second pass would re-establish what is already established.
        //◆ A refusal keeps the walk's own stop exactly as it was, so a live course, complete committed damage, a
        //◆  foreign header and a read failure all answer precisely as they did before any repair existed.
        //◆ A native truncate that did not return Completed with a proved flush at that exact end is never reported
        //◆  as a settled repair: its own standing and fault are answered, and the bytes are left as they are.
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

        //◆ Establish one stream's authenticated prefix. A zero-length stream receives its own head frame; an existing
        //◆  stream is read forward from its genesis chain, frame by frame, with no rescan per frame. limit is the fixed
        //◆  end a reader binds to, or negative to read to the stream's current end. fold accepts each row's locator
        //◆  into this course's own memory, which only an acquiring open does. Rows are decoded by the stream they
        //◆  belong to; the head frame's own stated stream must be the one being read.
        //◆ trusted is this walk's own last fully authenticated extent, and is non-null ONLY when the walk stopped on
        //◆  a torn tail of a stream it was reading to its current end, after that stream's own head frame had already
        //◆  established its identity. Complete committed damage, a sequence that does not follow, a head naming
        //◆  another binding, a reader's fixed bound and any read failure all leave it null, because none of them
        //◆  establishes an unacknowledged tail. facts is set alongside it, so an acquiring caller that repairs has
        //◆  the facts of the retained prefix without walking it again.
        private RecordPrefix Scan(IRecordFile file, ExecutionBinding binding, RecordStream stream, long length,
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
            FinalizedFact finalized = null;
            RecordPrefix finalizedCommands = null;
            RecordPrefix finalizedEvidence = null;
            //◆ A new stream genuinely has neither yet; the carrier is non-null so callers read that absence rather
            //◆  than dereference it. AppendHead's own failure leaves facts null, which those same callers already
            //◆  treat as "the prefix itself was not established", never as "the activation happened to be absent".
            if (length == 0 && limit < 0)
            {
                RecordPrefix head = AppendHead(file, binding, stream, cut, cancellation, out standing, out fault);
                if (head != null)
                    facts = new ScanFacts(RecordFactPayloads.WriteFormat, null, null, null, null);
                return head;
            }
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
                    if (trusted != null) facts = new ScanFacts(format, activation, handoff, finalized, finalizedCommands);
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
                    if (trusted != null) facts = new ScanFacts(format, activation, handoff, finalized, finalizedCommands);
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
                    //◆ Only the activation row's body is decoded, because Open must answer with it. Every other row
                    //◆  contributes its locator alone, so replaying a long stream never materialises its result or
                    //◆  diagnostic payloads.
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
                    //◆ The finalized row's body is decoded for the same reason the activation's is: a read must
                    //◆  answer with it. Its own extent is this walk's position immediately after this frame, which
                    //◆  is the stable boundary a later operational Publication row does not move, and it is taken
                    //◆  here rather than by a second pass. The Evidence extent comes from that same decoded body,
                    //◆  so a null one restored here can only be a row that bound no Evidence: DecodeCommand holds a
                    //◆  Finalized payload Valid only when the fact, its identity and its terminal are all present,
                    //◆  and the refusal below ends the whole walk as Corrupt without latching either extent.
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
                    if (fold)
                    {
                        AcceptRow(stated.Kind, stated.Identity, row, finalizedCommands, finalizedEvidence);
                        if (stated.Terminal != null) _state.TryLatchTerminal(stated.Terminal);
                    }
                }
                else
                {
                    //◆ Evidence rows have their own preamble and their own code band, so they are decoded by the
                    //◆  Evidence reader and never by the Commands one: a Commands payload found here, and any
                    //◆  Evidence family this cut does not write, are damage rather than a silently skipped frame.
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
            if (sourceId == null) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
            if (limit >= 0 && at != limit) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
            facts = new ScanFacts(format, activation, handoff, finalized, finalizedCommands);
            return new RecordPrefix(bound, stream, sourceId, at, lastSequence, chain);
        }

        //◆ The extent a stopped walk may hand to its own acquiring caller as repairable, and nothing else. Four
        //◆  things must all hold: the stop was a torn tail rather than complete committed damage, this walk was
        //◆  reading a stream to its current end rather than binding a reader to a fixed extent, the stream's own head
        //◆  frame had already established the identity being read, and at least that head frame is retained.
        //◇ Incomplete means the head declared more bytes than the file holds, so those bytes were never
        //◇ acknowledged. Corrupt means every declared byte is present and the framing or chain digest still does not
        //◇ hold, which is committed damage: it is deliberately absent here, as are a foreign header and a read
        //◇ failure, because dropping bytes on any of those would destroy a record nobody has explained.
        private static RecordPrefix Retained(FrameScanOutcome outcome, long limit, ExecutionBinding bound,
            RecordStream stream, string sourceId, long at, long lastSequence, string chain)
        {
            return outcome == FrameScanOutcome.Incomplete && limit < 0 && sourceId != null && lastSequence >= 0
                ? new RecordPrefix(bound, stream, sourceId, at, lastSequence, chain)
                : null;
        }

        //◆ One activation slot, one slot set per command, and one key space for the families keyed by their own
        //◆  identity. A fact's own kind decides which, so no identity is held in two registries.
        //◇ Written out per family rather than formatted from the enum, because a Protocol resolves no enum text.
        private static string IdentityKey(CommandFactKind kind, string identity)
        {
            if (kind == CommandFactKind.Lifecycle) return "lifecycle|" + identity;
            if (kind == CommandFactKind.Handoff) return "handoff|" + identity;
            if (kind == CommandFactKind.Finalized) return "finalized|" + identity;
            if (kind == CommandFactKind.Publication) return "publication|" + identity;
            return "recordingClosed|" + identity;
        }

        //◆ The Evidence families this cut records, each under its own key in the same identity key space. A family
        //◆  this cut does not record has no key at all rather than silently sharing a neighbour's, so a later
        //◆  window, still, job or artifact cannot converge against something it is not.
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

        //◆ One terminal slot per job, keyed by the job itself, and every nonterminal observation keyed by its own
        //◆  canonical payload, so two genuine observations stay distinct without assuming their clocks differ and an
        //◆  exact retry converges on its row. The frame identity's leading mark says which, so a replay reproduces
        //◆  the same key from the identity and the frame digest it already has, reading no body.
        //◇ No key is ever split back, and every prefix in this space is pairwise non-prefix, so a raw id may carry
        //◇ any punctuation or non-ASCII and still cannot collide with another family or class.
        private static string ProgressKey(string identity, string payloadDigest)
        {
            return identity != null && identity.Length > 0 && identity[0] == 't'
                ? "progress|" + identity
                : "progress|n" + payloadDigest;
        }

        //◆ What an accepted capture closure actually seals: new frame-producing promises, and the closure's own
        //◆  immutable value. Nothing else.
        //◇ Resource series and gap are deliberately absent: a gap is generic (plain-string source, nullable
        //◇  command/window) so it also carries a missing resource sample, which REQ-016/O75 requires to stay an
        //◇  explicit gap while this writer is live -- sealing the family would suppress that, and telling
        //◇  capture gaps from resource gaps needs a classifier this unit must not invent. A later gap therefore
        //◇  never amends the closure's own GapIds snapshot; required-evidence completeness is a separate
        //◇  obligation no closure marker here infers.
        //◇ Job is absent for the opposite reason: a definition is required to FOLLOW the closure, so the seal
        //◇  admits it rather than blocking it. Session diagnostics is absent like the resource series: it
        //◇  carries no window and no frame, so a capture closure has no promise of its own to seal there.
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

        //◆ Accept one Evidence row's locator under its own key, and latch the capture seal from the accepted
        //◆  CaptureClosed row itself, so the seal is derived from the rows rather than kept beside them and a replay
        //◆  of an already closed capture restores it before any new append is judged.
        private void AcceptEvidenceRow(EvidenceFactKind kind, string key, RecordRow row)
        {
            _state.AcceptEvidenceRow(key, row);
            if (kind == EvidenceFactKind.CaptureClosed) _state.MarkCaptureClosed(row);
        }

        //◆ finalizedCommands is the accepted row's own post-append Commands extent and finalizedEvidence is the
        //◆  Evidence extent that same row names; both are consulted only for a finalized row. Latching them here,
        //◆  where the row is accepted, is what makes it impossible to accept a finalized row without the two extents
        //◆  a reader and a publication will be told, whether this tenure appended it or a replay restored it.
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

        //◆ Read one accepted row back at its own locator and authenticate it against that row's canonical identity:
        //◆  two bounded reads of known extents, never a scan from the stream's genesis and never a second pass per
        //◆  earlier row. A row that does not authenticate yields no value and its fault, never a fabricated fact.
        private CommandFact Materialize(RecordRow row, MonotonicCut cut, CancellationToken cancellation,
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
            if (!decoded.Valid || decoded.Fact.Command == null) { standing = FileIoStanding.Failed; fault = RecordFault.Corrupt; return null; }
            return decoded.Fact.Command;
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

        //◆ Converge or conflict on the canonical payload of an already accepted key; otherwise append one frame and
        //◆  acknowledge only after a durable flush. A same-tenure uncertain completed prefix is re-flushed first, so
        //◆  no answer of Existing rests on an unproved flush.
        private FactWriteAnswer WriteRow(CommandFactKind kind, string identity, ImmutableArray<byte> payload,
            TerminalSnapshot terminal, MonotonicCut cut, CancellationToken cancellation)
        {
            return WriteRow(kind, identity, payload, terminal, false, cut, cancellation);
        }

        //◆ operational is true only for a fact the recovery entry itself validated as an inert Participant
        //◆  observation; every other submission reaches this through the overload above and cannot set it.
        private FactWriteAnswer WriteRow(CommandFactKind kind, string identity, ImmutableArray<byte> payload,
            TerminalSnapshot terminal, bool operational, MonotonicCut cut, CancellationToken cancellation)
        {
            string digest = RecordFraming.PayloadDigest(payload);
            RecordRow accepted = AcceptedRow(kind, identity);
            //◇ Ready already settled any unproved flush of this tenure, so Existing here rests on a proved prefix.
            if (accepted != null)
                return string.Equals(accepted.PayloadDigest, digest)
                    ? new FactWriteAnswer(FactWriteStatus.Existing, RecordFault.None,
                        _state.Prefix(RecordStream.Commands))
                    : Answer(FactWriteStatus.Conflict, RecordFault.Invalid);
            //◆ A closed recording forbids a new live recording fact, and a second differing closure, so no authored
            //◆  admission reopens. The handoff, the finalization and the publication reports are not live recording
            //◆  facts: they are the ending and the operational tail a closed recording exists to produce, and each
            //◆  is written after it, so all three stay appendable.
            //◆ The fourth and narrowest exception is an operational Participant observation, whose inert shape the
            //◆  recovery entry validated: it records who was present without recording live work. It stops at the
            //◆  finalized boundary like every other new row, so no append follows the stable end of this record.
            if (_state.RecordingClosed && kind != CommandFactKind.Handoff
                && kind != CommandFactKind.Finalized && kind != CommandFactKind.Publication
                && (!operational || _state.Finalized))
                return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            RecordRow row;
            FactWriteAnswer appended = AppendRow(RecordStream.Commands, _commandsFile, payload, digest, terminal, cut,
                cancellation, out row);
            //◆ The prefix read here is this stream's own state after the submission landed, which AppendRow accepts
            //◆  whether or not the flush proved durable. That is deliberately the same extent an uncertain retry
            //◆  re-flushes, so a finalized row and the boundary it establishes can never disagree.
            //◆ The Evidence prefix is read only for a Finalized row, which is appended only by Finalize -- the one
            //◆  Commands operation that also holds the Evidence slot -- so this cross-stream read never happens
            //◆  outside that slot, and every other kind passes the null its own latch never consults.
            if (row != null)
                AcceptRow(kind, identity, row, _state.Prefix(RecordStream.Commands),
                    kind == CommandFactKind.Finalized ? _state.Prefix(RecordStream.Evidence) : null);
            return appended;
        }

        //◆ The same convergence and durability law on the Evidence stream, against the Evidence slot's own accepted
        //◆  prefix: an exact retry of an accepted fact converges, a changed one conflicts, and only a proved flush is
        //◆  acknowledged. The Commands recording closure is not consulted, because it closes the Commands course; the
        //◆  Evidence stream's own seal is the accepted capture closure, checked here after convergence so a retry of
        //◆  an already accepted key still converges across that seal.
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
            //◆ An accepted finalized fact binds this stream's extent as the stable Evidence prefix, so no new
            //◆  Evidence row of any family may land after it: growing the stream would leave the finalized boundary
            //◆  naming something that is no longer this stream's end. An exact retry of an already accepted key
            //◆  still converges above, so the seal refuses new facts rather than established ones.
            if (_state.Finalized) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (_state.CaptureClosed && Captured(kind)) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            RecordRow row;
            FactWriteAnswer appended = AppendRow(RecordStream.Evidence, _evidenceFile, payload, digest, null, cut,
                cancellation, out row);
            if (row != null) AcceptEvidenceRow(kind, key, row);
            return appended;
        }

        //◆ One durability law for both streams, each against its own file and its own accepted prefix: refuse a row
        //◆  this format cannot frame, append one frame at that stream's end, and acknowledge only a proved flush.
        //◆ The submission completed at a known end, so this row and the terminal it carries occupy their place in the
        //◆  stream whether or not the flush proved durable. Accepting them together keeps the fact and its first
        //◆  terminal atomic, keeps the prefix equal to the bytes actually in the stream, and means a retry re-flushes
        //◆  this same prefix instead of appending a second copy at a sequence that would break the chain. Only the
        //◆  answer distinguishes proved durability, and the returned row is this stream's own locator for the caller
        //◆  to accept under its own key.
        //◆ Prefix, uncertain end and unestablished standing are all per stream, so one stream's lost append never
        //◆  refuses the other's.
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
            //◆ The answer carries this stream's prefix as it stands after the row landed, which is how a handoff binds
            //◆  an after-state without any row containing a digest of itself.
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

        //◆ The one gate every Commands operation passes before it may answer anything: the course is open, its stream
        //◆  end is established, and this tenure holds no unproved flush. Settling here, rather than inside the append
        //◆  path, is why no operation can acknowledge an accepted row while its durability is still unproved: the
        //◆  offered contract acknowledges flushed bytes only, and that includes an Existing answered from a row.
        private FactWriteAnswer Ready(MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_state.Opened) return Answer(FactWriteStatus.Refused, RecordFault.Closed);
            if (_state.Unestablished(RecordStream.Commands))
                return Answer(FactWriteStatus.Unavailable, RecordFault.Unestablished);
            return Settle(RecordStream.Commands, _commandsFile, cut, cancellation);
        }

        //◆ The same gate for every Evidence operation, reading only Evidence's own standing: the course is open and
        //◆  admits this operation, Evidence's own stream end is established, Evidence is acquired if this is the
        //◆  first operation to need it, and this tenure holds no unproved Evidence flush. A closed course refuses
        //◆  before any new native custody is taken, which is why a lapsed or retired course cannot leave a second
        //◆  handle behind.
        //◆ A finalized record refuses to ACQUIRE Evidence at all: the finalized answer states this execution's
        //◆  Evidence boundary, so establishing the stream now would write a head frame into the very empty source
        //◆  that answer says is absent. An operation on a tenure that already holds the stream still reaches its own
        //◆  convergence below, where the seal refuses a new fact and an accepted key is answered from its row.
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
            RecordPrefix prefix = Scan(file, binding, RecordStream.Commands, opened.Length, -1, false, cut,
                cancellation, out standing, out fault, out facts, out _, out bool unsupportedFormat);
            Release(file, cut, cancellation);
            if (prefix == null) return new ActivationRead(ReadStatusOf(standing, fault), fault, null, null, unsupportedFormat);
            if (facts.Activation == null)
                return new ActivationRead(RecordReadStatus.NoActivation, RecordFault.None, null, prefix);
            return new ActivationRead(RecordReadStatus.Read, RecordFault.None, facts.Activation, prefix);
        }

        //◆ facts carries what this one read pass decoded, so a caller that must answer with the finalized fact and
        //◆  its own stable boundary has both from the same walk; null whenever the prefix was not established.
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
            RecordPrefix prefix = Scan(file, binding, stream, opened.Length, -1, false, cut, cancellation,
                out standing, out fault, out facts, out _, out _);
            close = Release(file, cut, cancellation);
            return prefix;
        }

        //◆ Bind a reader to the exact fixed prefix it was given: a stream whose authenticated prefix at that end does
        //◆  not match the supplied source identity, sequence or chain digest is Changed, never silently read.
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
            RecordPrefix actual = Scan(opening, prefix.Binding, stream, opened.Length, prefix.End, false, cut,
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

        //◆ A close request is not an ended custody. The port answers Retired only once this exact handle is actually
        //◆  released, so an Owed answer means it is still held: the course retains that handle instead of dropping it
        //◆  and acquires no new native custody until its own cleanup observes the end.
        private ReaderCloseAnswer Release(IRecordFile file, MonotonicCut cut, CancellationToken cancellation)
        {
            if (file == null) return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
            ReaderCloseAnswer answer = file.Close(cut, cancellation);
            if (answer.Status != ReaderCloseStatus.Retired) _state.RetainOwed(file);
            return answer;
        }

        //◆ Owned cleanup of every handle whose end this course has not observed, from either stream. It is driven by
        //◆  the next operation that would acquire new native custody, or by Close, and by nothing else: there is no
        //◆  autonomous or background progress here. Until it observes an end, no new custody is taken and nothing is
        //◆  released on top of an unended handle.
        //◇ The ordinary Commands write gate does not drain, which is why an owed Evidence or read probe handle cannot
        //◇ stop an ordinary Commands append on a course whose own Commands handle was never asked to close.
        private ReaderCloseAnswer Drain(MonotonicCut cut, CancellationToken cancellation)
        {
            //◆ The gate comes first, before the owed set is even looked at: while another cleanup of this course is
            //◆  closing a handle whose end nobody has observed, no caller may read the emptied set as "nothing owed",
            //◆  report itself retired, or go on to acquire new native custody.
            if (!_state.TryBeginCleanup()) return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Busy);
            try
            {
                IRecordFile[] taken = _state.TakeOwed();
                ReaderCloseAnswer owed = new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
                for (int i = 0; i < taken.Length; i++)
                {
                    ReaderCloseAnswer answer = taken[i].Close(cut, cancellation);
                    if (answer.Status == ReaderCloseStatus.Retired) continue;
                    //◆ Retained one at a time into the live set, so a handle another operation retained meanwhile is
                    //◆  never overwritten by this cleanup's own view of it. Each close above happens outside the
                    //◆  set's gate: native work is never done while holding it.
                    _state.RetainOwed(taken[i]);
                    owed = answer;
                }
                return owed;
            }
            finally { _state.EndCleanup(); }
        }

        //◆ The head frame's stated identity is the record's own: a supplied binding must agree with it on execution
        //◆  identity, folded as the filesystem folds ASCII letter case, and exactly on activation identity and root.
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

        //◆ One law for both outcome families: the accepted row must name this exact command, and attemptId must name
        //◆  the stored effect issuance when one was recorded or be absent when none was. Null when it holds.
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

        //◆ The terminal a fact proposes, identified by the fact that elected it and revised at that fact's own
        //◆  revision, so an exact retry rebuilds the identical payload.
        private static TerminalSnapshot Proposed(TerminalProposal terminal, long revision)
        {
            return terminal == null ? null
                : new TerminalSnapshot(terminal.Basis.FactId, terminal.Outcome, terminal.AdmittedThroughSequence,
                    revision, terminal.Observed, terminal.Basis);
        }

        //◆ Two prefixes name the same accepted source only when stream, source identity, extent, sequence and chain
        //◆  digest all agree.
        private static bool SamePrefix(RecordPrefix accepted, RecordPrefix supplied)
        {
            return accepted != null && supplied != null && accepted.Stream == supplied.Stream
                && string.Equals(accepted.SourceId, supplied.SourceId)
                && string.Equals(accepted.ChainDigest, supplied.ChainDigest)
                && accepted.End == supplied.End && accepted.LastSequence == supplied.LastSequence;
        }

        private static ReleaseReadStatus ReleaseStatusOf(FileIoStanding standing, RecordFault fault)
        {
            if (standing == FileIoStanding.Expired) return ReleaseReadStatus.Expired;
            if (standing == FileIoStanding.Cancelled) return ReleaseReadStatus.Cancelled;
            if (fault == RecordFault.Busy) return ReleaseReadStatus.Busy;
            return Rejected(fault) ? ReleaseReadStatus.Refused : ReleaseReadStatus.Unavailable;
        }

        //◆ A supplied reference belongs to this course's execution, folded exactly as the record folds an execution
        //◆  identity everywhere else. An empty identity names nothing and is not this execution.
        private bool ThisExecution(CommandReference command)
        {
            return !string.IsNullOrEmpty(command.ExecutionId) && _binding != null
                && string.Equals(command.ExecutionId, _binding.ExecutionId, StringComparison.OrdinalIgnoreCase);
        }

        //◆ The operation's own execution binding is this course's, under the same law as the head frame's identity:
        //◆  execution identity folded, activation identity and root exact. An operation bound elsewhere is refused.
        private bool BindsThisCourse(ExecutionBinding binding)
        {
            ExecutionBinding own = _binding;
            return binding != null && own != null && binding.Root != null && own.Root != null
                && string.Equals(binding.ExecutionId, own.ExecutionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(binding.ActivationId, own.ActivationId)
                && string.Equals(binding.Root.Identity, own.Root.Identity);
        }

        //◆ One command is the same command only when its execution, admission identity and sequence all agree; an
        //◆  admission identity alone names nothing, because it is unique within its execution, not across executions.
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

        //◆ The one category these mappings share: whether a fault rejects what the caller named, or reports an
        //◆  inability to reach something that may be perfectly well formed. Invalid and ForeignBinding reject the
        //◆  request's own identity, Corrupt and IncompleteTail reject the source's bytes, and Capacity, Closed and
        //◆  PrerequisiteMissing reject the operation in this course's present state. IoFailure, Missing and
        //◆  Unestablished are the opposite: nothing the caller named is wrong, the answer is simply not available.
        //◆  Busy is neither; it names a live competing holder and each vocabulary that can say so says so itself.
        //◇ This is a classification of the twelve declared RecordFault values only. It is not a general fault
        //◇ framework, and it never turns an ordinary I/O failure into a refusal.
        private static bool Rejected(RecordFault fault)
        {
            return fault == RecordFault.Invalid || fault == RecordFault.ForeignBinding
                || fault == RecordFault.Corrupt || fault == RecordFault.IncompleteTail
                || fault == RecordFault.Capacity || fault == RecordFault.Closed
                || fault == RecordFault.PrerequisiteMissing;
        }

        //◆ Open receives both a native open failure and a parsed source failure, and RecordOpenStatus has no member
        //◆  for damaged or torn bytes, so every rejection of the source is Refused and the fault carries which one it
        //◆  was. A genuine I/O failure or an unestablished end stays Unavailable.
        private static RecordOpenStatus OpenStatusOf(FileIoStanding standing, RecordFault fault)
        {
            if (standing == FileIoStanding.Expired) return RecordOpenStatus.Expired;
            if (standing == FileIoStanding.Cancelled) return RecordOpenStatus.Cancelled;
            if (fault == RecordFault.Busy) return RecordOpenStatus.Busy;
            return Rejected(fault) ? RecordOpenStatus.Refused : RecordOpenStatus.Unavailable;
        }

        //◆ Reading keeps the finer members its own offered surface declares: a torn tail is Incomplete, an absent
        //◆  record is Absent, and a complete damaged source is Unavailable carrying Corrupt, which is the form
        //◆  IRecordRead states for damage. Other rejections of the request are Refused.
        private static RecordReadStatus ReadStatusOf(FileIoStanding standing, RecordFault fault)
        {
            if (standing == FileIoStanding.Expired) return RecordReadStatus.Expired;
            if (standing == FileIoStanding.Cancelled) return RecordReadStatus.Cancelled;
            if (fault == RecordFault.IncompleteTail) return RecordReadStatus.Incomplete;
            if (fault == RecordFault.Missing) return RecordReadStatus.Absent;
            if (fault == RecordFault.Corrupt) return RecordReadStatus.Unavailable;
            return Rejected(fault) ? RecordReadStatus.Refused : RecordReadStatus.Unavailable;
        }

        //◆ FactWriteStatus has no member for damaged or torn bytes either, so a write that cannot proceed because the
        //◆  source or the request is rejected is Refused with its own fault, never a generic unavailable answer.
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

        //◆ Keep the stopped operation's own standing: a lapsed cut or a withdrawn caller carries no fault, while an
        //◆  actual failure carries one. The caller maps that pair into its own vocabulary.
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

        //◆ One forward-only pass over a fixed authenticated prefix, bounded per call by facts and bytes. Each frame is
        //◆  read and decoded once, in increasing offset order, so no page rescans an earlier one and no payload is
        //◆  retained beyond the page that returns it.
        private sealed class CommandReader : ICommandFactReader
        {
            private readonly IRecordFile _file;
            private readonly RecordPrefix _prefix;
            private readonly long _maximumRowBytes;
            private long _at;
            private string _chain;
            private long _sequence;
            //◆ The format this pass decodes rows by, taken from this stream's own head frame once this walk has
            //◆  authenticated it, and null until then. Nullable so that no row can be decoded by a default format
            //◆  that nothing stated, across the page boundary this reader resumes over.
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
                        //◆ The head states the shape of every row this pass goes on to decode, so it is read here
                        //◆  rather than skipped. A head this cut does not establish damages the read: the rows
                        //◆  after it would otherwise be decoded by a format nothing stated.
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

        //◆ One forward-only pass over a fixed authenticated Evidence prefix, bounded per call by facts and bytes. Each
        //◆  frame is read and decoded once, in increasing offset order, so no page rescans an earlier one and no
        //◆  payload is retained beyond the page that returns it.
        //◆ A frame whose family this cut cannot decode is disclosed as damage with its own fault, never as the clean
        //◆  end of an empty healthy source. The families beyond the resource series and its gaps stay owed.
        private sealed class EvidenceReader : IEvidenceFactReader
        {
            private readonly IRecordFile _file;
            private readonly RecordPrefix _prefix;
            private readonly long _maximumRowBytes;
            private long _at;
            private string _chain;
            private long _sequence;
            //◆ The format this pass decodes rows by, taken from this stream's own head frame once this walk has
            //◆  authenticated it, and null until then. Nullable so that no row can be decoded by a default format
            //◆  that nothing stated, across the page boundary this reader resumes over.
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
                        //◆ The head states the shape of every row this pass goes on to decode, so it is read here
                        //◆  rather than skipped. A head this cut does not establish damages the read: the rows
                        //◆  after it would otherwise be decoded by a format nothing stated.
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
