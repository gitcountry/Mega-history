// ◆ Box cases for ExecutionRecoveryRecord through the public box factory with the real decision units: controlled box
//   evidence with the scripted write authority, not the M1 join.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    public sealed class ExecutionRecoveryRecordBoxTest : IDisposable
    {
        private readonly MaintainsExecutionRecordSetup _setup = new MaintainsExecutionRecordSetup();

        public void Dispose() { _setup.Dispose(); }

        // [Constraint] REQ-010/042/034: a live run left with an issued, unestablished command; a Recovery grant at the
        //   live epoch establishes nothing; one above it elects Interrupted (no supported failure is established)
        //   with a LiveAuthorityEnded fact holding both epochs; a retry finds that terminal; then the closure and one
        //   Cleanup fact per change, and nothing but Cleanup.
        [Fact]
        public void RecoveryRecord_ElectsFromEndedLiveAuthority_ThenClosesAndRecordsCleanup()
        {
            ExecutionRecordOffer live = _setup.Compose();
            ExecutionBinding binding = live.Activation.BindInvocation("inv-1");
            WriterGrant liveGrant = _setup.Grant(binding, 2, GrantPurpose.Live);
            live.Activation.Activate(ExecutionRecordSpecimen.Activation(liveGrant, "inv-1", _setup.Cut()), CancellationToken.None);
            ProtectedCommandMeaning meaning = ExecutionRecordSpecimen.Navigate("line-1", 3);
            CommandReference command = live.History.AdmitCommand(new AdmitRequest(liveGrant, meaning, ExecutionRecordSpecimen.Time(2000), _setup.Cut()), CancellationToken.None).Admission.Reference;
            Assert.Equal(IssueStatus.FreshIssued, live.Effects.AuthorizeEffect(new IssueRequest(liveGrant, command, "attempt-1", EffectReason.First, null, ExecutionRecordSpecimen.Operation(meaning), _setup.Cut()), CancellationToken.None).Status);

            IExecutionRecoveryRecord recovery = _setup.Compose().Recovery;
            WriterGrant sameEpoch = _setup.Grant(binding, 2, GrantPurpose.Recovery);
            BoundaryLossAnswer refused = recovery.RecordBoundaryLoss(new BoundaryLossRequest(sameEpoch, ExecutionRecordSpecimen.Time(9000), _setup.Cut()), CancellationToken.None);
            Assert.Equal(BoundaryLossStatus.Refused, refused.Status);
            Assert.Equal(RefusalExplanation.UnsupportedLoss, refused.Refusal);

            WriterGrant later = _setup.Grant(binding, 3, GrantPurpose.Recovery);
            BoundaryLossAnswer elected = recovery.RecordBoundaryLoss(new BoundaryLossRequest(later, ExecutionRecordSpecimen.Time(9100), _setup.Cut()), CancellationToken.None);
            Assert.Equal(BoundaryLossStatus.Elected, elected.Status);
            Assert.Equal(TerminalOutcome.Interrupted, elected.Terminal.Outcome);
            Assert.Equal(BoundaryLossStatus.ExistingTerminal, recovery.RecordBoundaryLoss(new BoundaryLossRequest(later, ExecutionRecordSpecimen.Time(9200), _setup.Cut()), CancellationToken.None).Status);

            Assert.Equal(CloseRecordingStatus.Closed, recovery.CloseCommandRecording(new CloseRecordingRequest(later, ExecutionRecordSpecimen.Time(9300), _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(LifecycleStatus.Refused, recovery.RecordRecoveredCleanup(new LifecycleRequest(later, ExecutionRecordSpecimen.Fact("normal", LifecycleFactKind.NormalEnd, ObservedEffect.None, 9400), _setup.Cut()), CancellationToken.None).Status);
            LifecycleAnswer cleanup = recovery.RecordRecoveredCleanup(new LifecycleRequest(later, ExecutionRecordSpecimen.Fact("cleanup-1", LifecycleFactKind.Cleanup, ObservedEffect.Observed, 9500), _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.AppendedAfterTerminal, cleanup.Status);
            Assert.Equal(LifecycleStatus.ExistingFact, recovery.RecordRecoveredCleanup(new LifecycleRequest(later, ExecutionRecordSpecimen.Fact("cleanup-2", LifecycleFactKind.Cleanup, ObservedEffect.Observed, 9600), _setup.Cut()), CancellationToken.None).Status);

            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForCommands(), 0, elected.Terminal.Identity);
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Commands.End);
            ReadExecutionResult header = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForSummary(), 0, elected.Terminal.Identity, read.Page.Pin);
            Assert.Equal(ReadExecutionStatus.Ready, header.Status);
            ReadExecutionResult events = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForLifecycle(null), 0, elected.Terminal.Identity, read.Page.Pin);
            Assert.Equal(ReadExecutionStatus.Ready, events.Status);
            Assert.Equal(ExecutionPageEnd.Complete, events.Page.Lifecycle.End);
            LifecycleFact ended = events.Page.Lifecycle.Items.First(e => e.Observation == BoundaryObservationKind.LiveAuthorityEnded);
            Assert.Equal(2, ended.AuthorityEnd.OriginalEpoch);
            Assert.Equal(3, ended.AuthorityEnd.SupersedingEpoch);
            Assert.Equal(CommandStage.Issued, read.Page.Commands.Items[0].Stage);
            Assert.NotNull(header.Page.Summary.RecordingClosure);
        }

        // [Constraint] neutral observations append after the already durable terminal, preserve exact association
        //   and both independent times, and resend by identity without changing that terminal or claiming ownership.
        [Fact]
        public void RecoveryRecord_AppendsNeutralProcessFacts_WithoutChangingTheTerminal()
        {
            ExecutionRecordOffer box = _setup.Compose();
            ExecutionBinding binding = box.Activation.BindInvocation("process-observations");
            WriterGrant live = _setup.Grant(binding, 2, GrantPurpose.Live);
            box.Activation.Activate(ExecutionRecordSpecimen.Activation(live, "process-observations", _setup.Cut()), CancellationToken.None);
            TerminalSnapshot terminal = box.History.RecordLifecycle(new LifecycleRequest(live, ExecutionRecordSpecimen.Fact("normal", LifecycleFactKind.NormalEnd, ObservedEffect.None, 8000), _setup.Cut()), CancellationToken.None).Terminal;
            WriterGrant recovery = _setup.Grant(binding, 3, GrantPurpose.Recovery);
            var rows = new[] { new { Boundary = BoundaryKind.Runner, Role = "Runner" }, new { Boundary = BoundaryKind.RuntimeHost, Role = "RuntimeHost" }, new { Boundary = BoundaryKind.Encoder, Role = "SharedVideoWorker" } };
            foreach (var row in rows)
            foreach (BoundaryObservationKind observation in new[] { BoundaryObservationKind.ProcessIdentityObserved, BoundaryObservationKind.ProcessExitObserved, BoundaryObservationKind.ProcessNotPresent })
            {
                LifecycleFact fact = ProcessFact(binding.ExecutionId, observation, row.Boundary, row.Role);
                LifecycleAnswer appended = box.Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(recovery, fact, _setup.Cut()), CancellationToken.None);
                Assert.Equal(LifecycleStatus.AppendedAfterTerminal, appended.Status);
                Assert.Equal(terminal.Identity, appended.Terminal.Identity);
                LifecycleAnswer repeated = _setup.Compose().Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(recovery, fact, _setup.Cut()), CancellationToken.None);
                Assert.Equal(LifecycleStatus.ExistingFact, repeated.Status);
                Assert.Equal(fact.Participant.Pid, repeated.Fact.Participant.Pid);
                Assert.Equal(fact.Participant.StartTime, repeated.Fact.Participant.StartTime);
                Assert.Equal(fact.Participant.Role, repeated.Fact.Participant.Role);
                Assert.Equal(TimeFields(fact.Source), TimeFields(repeated.Fact.Source));
                Assert.Equal(TimeFields(fact.Observed), TimeFields(repeated.Fact.Observed));
            }
            ReadExecutionResult read = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForLifecycle(null), 0, terminal.Identity);
            Assert.Equal(ReadExecutionStatus.Ready, read.Status);
            Assert.Equal(ExecutionPageEnd.Complete, read.Page.Lifecycle.End);
            ReadExecutionResult header = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForSummary(), 0, terminal.Identity, read.Page.Pin);
            Assert.Equal(ReadExecutionStatus.Ready, header.Status);
            Assert.Equal(10, read.Page.Lifecycle.Items.Length);
            Assert.DoesNotContain(read.Page.Lifecycle.Items, f => f.Kind == LifecycleFactKind.Participant || f.Kind == LifecycleFactKind.Cleanup);
            Assert.Equal(terminal.Outcome, header.Page.Summary.Terminal.Outcome);
            Assert.Equal(terminal.Basis.FactId, header.Page.Summary.Terminal.Basis.FactId);
        }

        // [Constraint] no live/same-epoch/stale grant, missing terminal, control-loss or mismatched neutral shape is
        //   admitted through the narrow operation; an existing identity with changed finding conflicts.
        [Fact]
        public void RecoveryRecord_RefusesAnInvalidProcessObservation_AndNeverElectsItsTerminal()
        {
            ExecutionRecordOffer box = _setup.Compose();
            ExecutionBinding binding = box.Activation.BindInvocation("process-refusals");
            WriterGrant live = _setup.Grant(binding, 2, GrantPurpose.Live);
            box.Activation.Activate(ExecutionRecordSpecimen.Activation(live, "process-refusals", _setup.Cut()), CancellationToken.None);
            LifecycleFact fact = ProcessFact(binding.ExecutionId, BoundaryObservationKind.ProcessExitObserved, BoundaryKind.RuntimeHost, "RuntimeHost");
            WriterGrant recovery = _setup.Grant(binding, 3, GrantPurpose.Recovery);
            Assert.Equal(LifecycleStatus.Refused, box.Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(recovery, fact, _setup.Cut()), CancellationToken.None).Status);
            Assert.Null(_setup.Read(box.Read, binding, ExecutionReadSelection.ForSummary()).Page.Summary.Terminal);
            box.Recovery.RecordBoundaryLoss(new BoundaryLossRequest(recovery, ExecutionRecordSpecimen.Time(9000), _setup.Cut()), CancellationToken.None);
            foreach (LifecycleFact invalid in new[] {
                ExecutionRecordSpecimen.Fact("normal", LifecycleFactKind.NormalEnd, ObservedEffect.None, 9001),
                ProcessFact(binding.ExecutionId, BoundaryObservationKind.StopObserved, BoundaryKind.RuntimeHost, "RuntimeHost"),
                ProcessFact(binding.ExecutionId, BoundaryObservationKind.ProcessExitObserved, BoundaryKind.RuntimeHost, "Runner"),
                ProcessFact(binding.ExecutionId, (BoundaryObservationKind)9, BoundaryKind.RuntimeHost, "RuntimeHost"),
                ProcessFact(binding.ExecutionId, BoundaryObservationKind.ProcessExitObserved, BoundaryKind.RuntimeHost, "RuntimeHost", includePollTimeInIdentity: true),
                ProcessFact(binding.ExecutionId, BoundaryObservationKind.ProcessNotPresent, BoundaryKind.RuntimeHost, "RuntimeHost", knownSource: true) })
                Assert.Equal(LifecycleStatus.Refused, box.Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(recovery, invalid, _setup.Cut()), CancellationToken.None).Status);
            Assert.Equal(LifecycleStatus.Refused, box.Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(live, fact, _setup.Cut()), CancellationToken.None).Status);
            WriterGrant stale = new WriterGrant(binding, recovery.Holder, recovery.Epoch, "wrong-fence", GrantPurpose.Recovery);
            Assert.Equal(LifecycleStatus.StaleAuthority, box.Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(stale, fact, _setup.Cut()), CancellationToken.None).Status);
            WriterGrant sameEpoch = _setup.Grant(binding, 2, GrantPurpose.Recovery);
            Assert.Equal(LifecycleStatus.Refused, box.Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(sameEpoch, fact, _setup.Cut()), CancellationToken.None).Status);
            _setup.Authority.Current = recovery;
            Assert.Equal(LifecycleStatus.AppendedAfterTerminal, box.Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(recovery, fact, _setup.Cut()), CancellationToken.None).Status);
            LifecycleFact changed = ProcessFact(binding.ExecutionId, BoundaryObservationKind.ProcessExitObserved, BoundaryKind.RuntimeHost, "RuntimeHost", observedTick: 9600);
            LifecycleAnswer conflict = box.Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(recovery, changed, _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.Refused, conflict.Status);
            Assert.Equal(RefusalExplanation.Conflict, conflict.Refusal);
        }

        // [Constraint] independently known identity/exit survives an unavailable clock. Unknown occurrence is not
        //   substituted with the finding, and an unavailable finding object is retained rather than dropping state.
        [Fact]
        public void RecoveryRecord_KeepsKnownProcessState_WithUnavailableTimeObjects()
        {
            ExecutionRecordOffer box = _setup.Compose();
            ExecutionBinding binding = box.Activation.BindInvocation("unknown-process-clock");
            WriterGrant live = _setup.Grant(binding, 2, GrantPurpose.Live);
            box.Activation.Activate(ExecutionRecordSpecimen.Activation(live, "unknown-process-clock", _setup.Cut()), CancellationToken.None);
            TerminalSnapshot terminal = box.History.RecordLifecycle(new LifecycleRequest(live, ExecutionRecordSpecimen.Fact("normal", LifecycleFactKind.NormalEnd, ObservedEffect.None, 8000), _setup.Cut()), CancellationToken.None).Terminal;
            WriterGrant recovery = _setup.Grant(binding, 3, GrantPurpose.Recovery);
            LifecycleFact fact = ProcessFact(binding.ExecutionId, BoundaryObservationKind.ProcessExitObserved, BoundaryKind.RuntimeHost, "RuntimeHost", knownSource: false, unavailableClock: true);
            LifecycleAnswer appended = box.Recovery.RecordRecoveredProcessObservation(new LifecycleRequest(recovery, fact, _setup.Cut()), CancellationToken.None);
            Assert.Equal(LifecycleStatus.AppendedAfterTerminal, appended.Status);
            LifecycleFact found = _setup.Read(_setup.Compose().Read, binding, ExecutionReadSelection.ForLifecycleIdentity(fact.Identity), 0, terminal.Identity).Page.Lifecycle.Items.Single();
            Assert.Equal(BoundaryObservationKind.ProcessExitObserved, found.Observation);
            Assert.Equal(fact.Participant.Pid, found.Participant.Pid);
            Assert.Equal(TimeFields(fact.Observed), TimeFields(found.Observed));
            Assert.Equal(TimeFields(fact.Source), TimeFields(found.Source));
        }

        private static LifecycleFact ProcessFact(string executionId, BoundaryObservationKind observation, BoundaryKind boundary, string role, bool? knownSource = null, long observedTick = 9500, bool includePollTimeInIdentity = false, bool unavailableClock = false)
        {
            ObservationTime observed = ExecutionRecordSpecimen.Time(observedTick);
            if (unavailableClock) observed = new ObservationTime("", false, 0, 0, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(7));
            bool known = knownSource ?? observation == BoundaryObservationKind.ProcessExitObserved;
            var source = new ObservationTime(observed.ClockDomain, known, known ? 7000 : 0, observed.ReceiptTick,
                known ? Disposition.Observed : Disposition.Unavailable, known ? observed.UtcBefore.AddSeconds(-2) : default(DateTimeOffset),
                known ? observed.UtcAfter.AddSeconds(-2) : default(DateTimeOffset), TimeShape.Interval, TimeSpan.FromTicks(7));
            var process = new ParticipantIdentity(7002, new DateTimeOffset(2026, 10, 28, 9, 0, 0, TimeSpan.Zero), role);
            ImmutableArray<string> inputs = ImmutableArray.Create(executionId.ToLowerInvariant(), "process-observation", role,
                "7002", process.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture), observation.ToString());
            if (includePollTimeInIdentity) inputs = inputs.Add(observedTick.ToString(CultureInfo.InvariantCulture));
            string id = ValueDigest.Of(inputs);
            return new LifecycleFact(id, LifecycleFactKind.BoundaryObservation, boundary, observation, ObservedEffect.None, TerminalDeliveryStanding.None,
                null, process, null, observed, source, null, OwnClosureScope.None, null, null, null, 0);
        }

        private static object[] TimeFields(ObservationTime time)
        {
            return new object[] { time.ClockDomain, time.SourceKnown, time.SourceTick, time.ReceiptTick, time.UtcDisposition, time.UtcBefore, time.UtcAfter, time.Shape, time.Precision };
        }
    }
}
