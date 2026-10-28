// ◆ Cases for ExecutionLifecycle's startup: S1 to S4, the startup fence, the predecessor gate, retries under held
//   inputs, clock absence and abandonment, over scripted collaborators.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Unit scope: the real ExecutionLifecycle, RunStanding and both wake Lifetimes over the WakeClock;
    //   every collaborator is a contract-valid scripted substitute, so no case proves the record, browser, capture
    //   or authority behind it. Interleavings are rendezvous holds on one substitute call, never sleeps.
    public sealed class ExecutionLifecycleStartupUnitTest
    {
        [Fact]
        public void Activate_AssociatesOnlyTheReceivedActualSelf_NeutrallyBeforeCaptureWithoutCleanupOwnership()
        {
            using (var rig = new LifecycleRig())
            {
                var self = new ProcessRef(777, new DateTimeOffset(2026, 10, 28, 1, 2, 3, TimeSpan.FromHours(-4)),
                    new OwnedScope(rig.Binding.ExecutionId, OwnedScopeKind.Execution));
                var unrelated = new ProcessRef(999, self.StartTime, self.Scope);
                rig.Processes.OnReadMembers = scope => new OwnedMembers(self, ImmutableArray.Create(unrelated));

                RunActivationAnswer activated = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                LifecycleFact association = Assert.Single(Array.FindAll(rig.Record.Facts,
                    fact => fact.Observation == BoundaryObservationKind.ProcessIdentityObserved));
                Assert.Equal(LifecycleFactKind.BoundaryObservation, association.Kind);
                Assert.Equal(BoundaryKind.RuntimeHost, association.Boundary);
                Assert.Equal(self.Pid, association.Participant.Pid);
                Assert.Equal(self.StartTime, association.Participant.StartTime);
                Assert.Equal("RuntimeHost", association.Participant.Role);
                Assert.Null(association.ParticipantId);
                Assert.Null(association.Command);
                Assert.Null(association.Session);
                Assert.Null(association.OwnClosureBegan);
                Assert.Equal(OwnClosureScope.None, association.ClosureScope);
                Assert.Equal(ObservedEffect.None, association.Effect);
                Assert.Equal(TerminalDeliveryStanding.None, association.Delivery);
                Assert.False(association.Source.SourceKnown);
                Assert.Equal(Disposition.Unavailable, association.Source.UtcDisposition);
                Assert.Same(rig.Host.Readings[1].Observed, association.Observed);
                Assert.Equal(rig.Binding.ExecutionId, Assert.Single(rig.Processes.Reads).ScopeId);
                Assert.DoesNotContain(rig.Record.Facts, fact => fact.Kind == LifecycleFactKind.Participant);
                AssertOrder(rig.Journal.Calls(), "Activate", "ReadMembers", "RecordLifecycle:" + association.Identity, "StartCapture");
                EndAnswer end = rig.End();
                Assert.Equal(ReleaseStatus.Released, rig.AwaitRelease(end.Terminal.Identity).Status);
                Assert.Single(Array.FindAll(rig.Record.Facts, fact => fact.Observation == BoundaryObservationKind.ProcessIdentityObserved));
            }
        }

        [Fact]
        public void Activate_OptionalAssociationFailuresDoNotBlockStartupOrRelease_AndUnconfirmedFactsStayFrozen()
        {
            foreach (string variant in new[] { "missing-self", "read-throws", "clock-unread", "clock-throws", "write-unavailable", "write-throws" })
            using (var rig = new LifecycleRig())
            {
                var self = new ProcessRef(778, new DateTimeOffset(2026, 10, 28, 1, 2, 3, TimeSpan.Zero),
                    new OwnedScope(rig.Binding.ExecutionId, OwnedScopeKind.Execution));
                if (variant != "missing-self") rig.Processes.Self = self;
                if (variant == "read-throws") rig.Processes.OnReadMembers = scope => { throw new InvalidOperationException("Self unread"); };
                if (variant == "clock-unread")
                {
                    int readings = 0;
                    rig.Host.AfterRead = () => { if (++readings == 1) rig.Host.FailReadings(1); };
                }
                if (variant == "clock-throws")
                {
                    int readings = 0;
                    rig.Host.AfterRead = () => { if (++readings == 2) throw new InvalidOperationException("optional finding unread"); };
                }
                bool injected = false;
                rig.Record.BeforeLifecycle = request =>
                {
                    if (request.Fact.Observation != BoundaryObservationKind.ProcessIdentityObserved || injected) return;
                    injected = true;
                    if (variant == "write-unavailable") rig.Record.Fail(request.Fact.Identity, LifecycleStatus.Unavailable);
                    if (variant == "write-throws") rig.Record.ThrowOnce(request.Fact.Identity);
                };

                RunActivationAnswer activated = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Activated, activated.Status);
                Assert.Single(rig.Capture.StartRequests);
                if (variant == "clock-unread" || variant == "clock-throws")
                {
                    LifecycleFact known = Assert.Single(Array.FindAll(rig.Record.Facts,
                        fact => fact.Observation == BoundaryObservationKind.ProcessIdentityObserved));
                    Assert.Equal(self.Pid, known.Participant.Pid);
                    Assert.False(known.Observed.SourceKnown);
                    Assert.Equal("", known.Observed.ClockDomain);
                    Assert.Equal(Disposition.Unavailable, known.Observed.UtcDisposition);
                    Assert.Equal(0, known.Observed.ReceiptTick);
                }
                else Assert.DoesNotContain(rig.Record.Facts, fact => fact.Observation == BoundaryObservationKind.ProcessIdentityObserved);
                rig.Processes.Self = new ProcessRef(779, self.StartTime.AddTicks(1), self.Scope);
                EndAnswer end = rig.End();
                Assert.Equal(ReleaseStatus.Released, rig.AwaitRelease(end.Terminal.Identity).Status);
                if (variant == "write-unavailable" || variant == "write-throws")
                {
                    LifecycleRequest[] attempts = Array.FindAll(rig.Record.LifecycleRequests,
                        request => request.Fact.Observation == BoundaryObservationKind.ProcessIdentityObserved);
                    Assert.Equal(2, attempts.Length);
                    Assert.Same(attempts[0].Fact, attempts[1].Fact);
                    Assert.Equal(self.Pid, attempts[1].Fact.Participant.Pid);
                    Assert.Equal(self.StartTime, attempts[1].Fact.Participant.StartTime);
                    Assert.Single(rig.Processes.Reads);
                }
            }
        }

        [Fact]
        public void Activate_StaleAuthorityFromAssociationPreservesTheExistingFence_WhileUnavailableAddsNoBlocker()
        {
            foreach (LifecycleStatus status in new[] { LifecycleStatus.StaleAuthority, LifecycleStatus.Unavailable })
            using (var rig = new LifecycleRig())
            {
                rig.Processes.Self = new ProcessRef(780, new DateTimeOffset(2026, 10, 28, 1, 2, 3, TimeSpan.Zero),
                    new OwnedScope(rig.Binding.ExecutionId, OwnedScopeKind.Execution));
                bool injected = false;
                rig.Record.BeforeLifecycle = request =>
                {
                    if (request.Fact.Observation != BoundaryObservationKind.ProcessIdentityObserved || injected) return;
                    injected = true;
                    rig.Record.Fail(request.Fact.Identity, status);
                };

                RunActivationAnswer answer = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);

                Assert.True(injected);
                if (status == LifecycleStatus.StaleAuthority)
                {
                    Assert.NotEqual(RunActivationStatus.Activated, answer.Status);
                    Assert.Empty(rig.Capture.StartRequests);
                    Assert.Equal(ReleaseStatus.Refused, rig.AwaitRelease("terminal-1").Status);
                }
                else
                {
                    Assert.Equal(RunActivationStatus.Activated, answer.Status);
                    EndAnswer end = rig.End();
                    Assert.Equal(ReleaseStatus.Released, rig.AwaitRelease(end.Terminal.Identity).Status);
                }
            }
        }

        [Fact]
        public void Activate_CompletesS1ToS4InOrder_WithOneStampedCutAndTheExactHeldInputs()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Policy.Queue(ScriptedPolicy.Resolved());
                long stamp = rig.Clock.GetTimestamp();
                RunActivationRequest request = rig.Activation();

                RunActivationAnswer answer = rig.Run.Activate(request, rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Activated, answer.Status);
                Assert.Equal(FrozenPolicyKind.Resolved, answer.Policy);
                Assert.Equal("exec-" + LifecycleRig.Invocation, answer.Binding.ExecutionId);
                AssertOrder(rig.Journal.Calls(), "BindInvocation", "Acquire", "ReadClock", "ResolvePolicy", "Activate", "StartCapture");
                AcquireRequest acquire = Assert.Single(rig.Authority.AcquireRequests);
                Assert.Equal(LifecycleRig.Holder, acquire.Holder);
                Assert.Equal(GrantPurpose.Live, acquire.Purpose);
                Assert.Equal(request.Cut.EntryTimestamp, acquire.Cut.EntryTimestamp);
                Assert.Equal(EvidenceSettingsSchema.Current, Assert.Single(rig.Policy.Requests).RequiredSchema);
                ActivateRequest inputs = Assert.Single(rig.Record.ActivateRequests);
                Assert.Equal(ScriptedAuthority.GrantEpoch, inputs.Grant.Epoch);
                Assert.Same(request.ExternalReferences, inputs.ExternalReferences);
                Assert.Equal(LifecycleRig.Duration, inputs.Settings.ExecutionDuration);
                Assert.Equal(4, inputs.Settings.SoftFailureMaximum);
                Assert.Equal(FrozenPolicyKind.Resolved, inputs.Policy.Kind);
                Assert.Equal("sha256-terms", inputs.Policy.Digest);
                Assert.Equal(ObservedDuration.ToPersistedUnits(stamp, rig.Clock.TimestampFrequency), inputs.Deadline.ArmedMonotonicTick);
                Assert.Equal(LifecycleRig.Domain, inputs.Deadline.ClockDomain);
                Assert.Equal(LifecycleRig.Duration, inputs.Deadline.Duration);
                Assert.Same(Assert.Single(rig.Host.Readings).Observed, inputs.Observed);
                Assert.Equal(request.Cut.EntryTimestamp, inputs.Cut.EntryTimestamp);
                StartCaptureRequest capture = Assert.Single(rig.Capture.StartRequests);
                Assert.Same(inputs.Grant, capture.Grant);
                Assert.Equal("exec-" + LifecycleRig.Invocation, capture.Scope.ScopeId);
                Assert.Equal(OwnedScopeKind.Execution, capture.Scope.Kind);
                Assert.Equal(stamp, capture.ExecutionCut.EntryTimestamp);
                Assert.Equal(LifecycleRig.Duration, capture.ExecutionCut.Bound);
                Assert.Equal(1, rig.Clock.Created);
                Assert.Equal(LifecycleRig.Duration, rig.Clock.Timer(0).Dues[0]);
            }
        }

        // [Constraint] RunActivationAnswer.Policy is null before an actual frozen resolution is held (an unsettled
        //   predecessor, no S2 reading) and the held Kind once it is, a resolver's genuinely returned Unavailable
        //   included, on every later answer of that startup (an Uncertain S3 too).
        [Fact]
        public void Activate_PolicyIsNullBeforeAResolutionIsHeld_AndTheExactHeldKindAfter_AReturnedUnavailableIncluded()
        {
            using (var gated = new LifecycleRig())
            using (var unread = new LifecycleRig())
            using (var unavailable = new LifecycleRig())
            {
                var predecessor = new RunnerPredecessor(PredecessorStanding.Unreleased, "invocation-0", null, "terminal-0", true, null);
                gated.Obligations.QueueSettlement(SettlementStatus.Owed);
                unread.Host.FailReadings(1);
                unavailable.Policy.Queue(new PolicyResolutionResult(PolicyResolutionStatus.Unavailable, null, null, InvalidSettingsReason.None));
                unavailable.Record.QueueActivate(ActivateStatus.Uncertain);

                RunActivationAnswer unsettled = gated.Run.Activate(gated.Activation(predecessor), gated.Stop, CancellationToken.None);
                RunActivationAnswer noReading = unread.Run.Activate(unread.Activation(), unread.Stop, CancellationToken.None);
                RunActivationAnswer uncertain = unavailable.Run.Activate(unavailable.Activation(), unavailable.Stop, CancellationToken.None);
                RunActivationAnswer existing = unavailable.Run.Activate(unavailable.Activation(), unavailable.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.PredecessorUnsettled, unsettled.Status);
                Assert.Null(unsettled.Policy);
                Assert.Equal(RunActivationStatus.Unavailable, noReading.Status);
                Assert.Null(noReading.Policy);
                Assert.Equal(RunActivationStatus.Uncertain, uncertain.Status);
                Assert.Equal(FrozenPolicyKind.Unavailable, uncertain.Policy);
                Assert.Equal(RunActivationStatus.Existing, existing.Status);
                Assert.Equal(FrozenPolicyKind.Unavailable, existing.Policy);
                Assert.Single(unavailable.Policy.Requests);
                Assert.Equal(FrozenPolicyKind.Unavailable, unavailable.Record.ActivateRequests[1].Policy.Kind);
            }
        }

        // [Constraint] A retry after an unknown activation reply resends a new envelope of the same held meaning
        //   under the retry's own cut: one acquisition, one policy resolution, one arrival reading for S2 and one
        //   armed timer whose due never changed; the startup completes as Existing.
        [Fact]
        public void Activate_RetryAfterAnUncertainReply_ResendsTheHeldMeaningUnderTheRetryCut_WithoutReResolvingOrRestamping()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Policy.Queue(ScriptedPolicy.Resolved());
                rig.Record.QueueActivate(ActivateStatus.Uncertain);
                RunActivationRequest first = rig.Activation();
                RunActivationAnswer uncertain = rig.Run.Activate(first, rig.Stop, CancellationToken.None);
                rig.Clock.Advance(TimeSpan.FromSeconds(5));
                RunActivationRequest retry = rig.Activation();

                RunActivationAnswer existing = rig.Run.Activate(retry, rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Uncertain, uncertain.Status);
                Assert.Equal(RunActivationStatus.Existing, existing.Status);
                Assert.Single(rig.Authority.AcquireRequests);
                Assert.Single(rig.Policy.Requests);
                Assert.Single(rig.Host.Readings);
                ActivateRequest[] sent = rig.Record.ActivateRequests;
                Assert.Equal(2, sent.Length);
                Assert.Same(sent[0].Grant, sent[1].Grant);
                Assert.Same(first.ExternalReferences, sent[1].ExternalReferences);
                Assert.Same(sent[0].Settings, sent[1].Settings);
                Assert.Same(sent[0].Policy, sent[1].Policy);
                Assert.Same(sent[0].Deadline, sent[1].Deadline);
                Assert.Same(sent[0].Observed, sent[1].Observed);
                Assert.Equal(first.Cut.EntryTimestamp, sent[0].Cut.EntryTimestamp);
                Assert.Equal(retry.Cut.EntryTimestamp, sent[1].Cut.EntryTimestamp);
                Assert.NotEqual(sent[0].Cut.EntryTimestamp, sent[1].Cut.EntryTimestamp);
                Assert.Equal(1, rig.Clock.Created);
                Assert.Single(rig.Clock.Timer(0).Dues);
                Assert.Equal(sent[0].Deadline.ArmedMonotonicTick, ObservedDuration.ToPersistedUnits(Assert.Single(rig.Capture.StartRequests).ExecutionCut.EntryTimestamp, rig.Clock.TimestampFrequency));
            }
        }

        // [Constraint] Startup fence: an Activate that finds the slot held performs nothing and answers Uncertain;
        //   the holder completes, and only then can a retry answer Existing.
        [Fact]
        public void Activate_WhileAnotherAttemptHoldsTheSlot_PerformsNothing_AndAnswersUncertain()
        {
            using (var rig = new LifecycleRig())
            {
                Hold policy = rig.NewHold("policy");
                rig.Policy.Hold = policy;
                RunActivationAnswer first = null;
                CaseThread holder = rig.Start(() => first = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None));
                Assert.True(policy.AwaitEntered());

                RunActivationAnswer second = rig.Watched(() => rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None));
                int acquiresWhileHeld = rig.Authority.AcquireRequests.Length;
                policy.Release();
                Assert.True(holder.Join(LifecycleRig.Watchdog));
                RunActivationAnswer third = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Uncertain, second.Status);
                Assert.Equal(1, acquiresWhileHeld);
                Assert.Equal(RunActivationStatus.Activated, first.Status);
                Assert.Equal(RunActivationStatus.Existing, third.Status);
                Assert.Single(rig.Policy.Requests);
                Assert.Single(rig.Record.ActivateRequests);
            }
        }

        // [Constraint] An unreleased predecessor is read before anything is acquired, by BindInvocation of its id
        //   when no binding was learned, with its reported terminal, acknowledgement and host unchanged; only Settled
        //   passes, and a completed startup's retry never reads the gate again.
        [Fact]
        public void Activate_WithAnUnsettledPredecessor_AnswersPredecessorUnsettled_BeforeAcquiring_AndSettledPasses()
        {
            using (var rig = new LifecycleRig())
            {
                ProcessRef host = new ProcessRef(77, new DateTimeOffset(2026, 10, 24, 0, 0, 0, TimeSpan.Zero), new OwnedScope("exec-invocation-0", OwnedScopeKind.Execution));
                var predecessor = new RunnerPredecessor(PredecessorStanding.Unreleased, "invocation-0", null, "terminal-0", true, host);
                rig.Obligations.QueueSettlement(SettlementStatus.Owed);
                RunActivationRequest request = rig.Activation(predecessor);

                RunActivationAnswer unsettled = rig.Run.Activate(request, rig.Stop, CancellationToken.None);
                int acquiresBefore = rig.Authority.AcquireRequests.Length;
                RunActivationAnswer passed = rig.Run.Activate(rig.Activation(predecessor), rig.Stop, CancellationToken.None);
                RunActivationAnswer retried = rig.Run.Activate(rig.Activation(predecessor), rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.PredecessorUnsettled, unsettled.Status);
                Assert.Equal(0, acquiresBefore);
                SettlementRequest read = rig.Obligations.SettlementRequests[0];
                Assert.Equal("exec-invocation-0", read.Execution.ExecutionId);
                Assert.Equal("terminal-0", read.ExpectedTerminalIdentity);
                Assert.True(read.ActivationAcknowledged);
                Assert.Same(host, read.OriginalHost);
                Assert.Equal(request.Cut.EntryTimestamp, read.Cut.EntryTimestamp);
                Assert.Equal(RunActivationStatus.Activated, passed.Status);
                Assert.Equal(RunActivationStatus.Existing, retried.Status);
                Assert.Equal(2, rig.Obligations.SettlementRequests.Length);
            }
        }

        // [Constraint] A retry whose external references differ from the held inputs is a conflicting reuse:
        //   Refused(Conflict), and nothing is sent again.
        [Fact]
        public void Activate_RetryWithOtherExternalReferences_IsRefusedAsAConflict()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Record.QueueActivate(ActivateStatus.Uncertain);
                rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);

                RunActivationAnswer conflict = rig.Run.Activate(rig.Activation(null, new ExternalReferences("run-2", "test-1", "attempt-1")), rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Refused, conflict.Status);
                Assert.Equal(RefusalExplanation.Conflict, conflict.Refusal);
                Assert.Single(rig.Record.ActivateRequests);
            }
        }

        // [Constraint] A startup step returning after the deadline course began answers Failed and never makes the
        //   run admitting: no inputs, no Activate, no capture. D1 to D3 ran from the timer while the slot was held,
        //   the holder scheduled D4, and D4's read-back of no activation abandons with nothing durable: Released
        //   after the release step, End Refused, and the closed host serves no further Activate.
        [Fact]
        public void Activate_StepReturningAfterTheDeadlineCourseBegan_AnswersFailed_AndD4AbandonsWithNothingDurable()
        {
            using (var rig = new LifecycleRig())
            {
                Hold policy = rig.NewHold("policy");
                rig.Policy.Hold = policy;
                RunActivationAnswer startup = null;
                CaseThread holder = rig.Start(() => startup = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None));
                Assert.True(policy.AwaitEntered());
                long lapse = rig.Clock.GetTimestamp() + LifecycleRig.Duration.Ticks;

                rig.Lapse();
                int readsWhileHeld = rig.Record.ReadRequests.Length;
                policy.Release();
                Assert.True(holder.Join(LifecycleRig.Watchdog));
                rig.Wake();

                Assert.Equal(RunActivationStatus.Failed, startup.Status);
                Assert.Equal("exec-" + LifecycleRig.Invocation, startup.Binding.ExecutionId);
                Assert.Equal(0, readsWhileHeld);
                Assert.Empty(rig.Record.ActivateRequests);
                Assert.Empty(rig.Capture.StartRequests);
                ScriptStopRequest notice = Assert.Single(rig.Stop.Requests);
                Assert.Equal(TerminalPersistence.Unconfirmed, notice.Notice.Persistence);
                Assert.Null(notice.Notice.Terminal);
                Assert.Equal(ObservedDuration.ToPersistedUnits(lapse, rig.Clock.TimestampFrequency), notice.Notice.Lapsed.ReceiptTick);
                Assert.Null(notice.Notice.Lapsed.ClockDomain);
                Assert.Single(rig.Record.ReadRequests);
                Assert.Empty(rig.Record.LifecycleRequests);
                Assert.Single(rig.Authority.ReleaseRequests);
                Assert.Equal(ReleaseStatus.Released, rig.AwaitRelease("terminal-1").Status);
                Assert.Equal(EndStatus.Refused, rig.End().Status);
                Assert.Equal(RefusalExplanation.Closed, rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None).Refusal);
                Assert.Equal(RunRetireStatus.Retired, rig.Run.Retire(new RunRetireRequest(rig.Cut()), CancellationToken.None).Status);
            }
        }

        // [Constraint] Refused(Invalid) freezes nothing: Abandon(NothingDurable) retires the timer before Release, the
        //   host closes and AwaitRelease answers Released. Twin: Refused(Conflict) may hide a durable activation of
        //   another tenure: Abandon(OtherTenure) still releases, but AwaitRelease and End answer Refused.
        [Fact]
        public void Activate_RefusedInvalid_AbandonsNothingDurable_RetiringTheTimerBeforeRelease_AndConflictKeepsTheGateClosed()
        {
            using (var invalid = new LifecycleRig())
            using (var conflict = new LifecycleRig())
            {
                invalid.Record.QueueActivate(ActivateStatus.Refused);
                invalid.Record.ActivateRefusal = RefusalExplanation.Invalid;
                int disposalsAtRelease = -1;
                invalid.Authority.OnRelease = () => disposalsAtRelease = invalid.Clock.Timer(0).Disposals;
                conflict.Record.QueueActivate(ActivateStatus.Refused);
                conflict.Record.ActivateRefusal = RefusalExplanation.Conflict;

                RunActivationAnswer refused = invalid.Run.Activate(invalid.Activation(), invalid.Stop, CancellationToken.None);
                RunActivationAnswer other = conflict.Run.Activate(conflict.Activation(), conflict.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Refused, refused.Status);
                Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);
                Assert.Equal(1, disposalsAtRelease);
                Assert.Equal(ReleaseStatus.Released, invalid.AwaitRelease("terminal-1").Status);
                Assert.Equal(RefusalExplanation.Closed, invalid.Run.Activate(invalid.Activation(), invalid.Stop, CancellationToken.None).Refusal);
                Assert.Empty(invalid.Capture.StartRequests);
                Assert.Equal(RunActivationStatus.Refused, other.Status);
                Assert.Equal(RefusalExplanation.Conflict, other.Refusal);
                Assert.Single(conflict.Authority.ReleaseRequests);
                Assert.Equal(ReleaseStatus.Refused, conflict.AwaitRelease("terminal-1").Status);
                Assert.Equal(EndStatus.Refused, conflict.End().Status);
                Assert.Equal(RunRetireStatus.Retired, conflict.Run.Retire(new RunRetireRequest(conflict.Cut()), CancellationToken.None).Status);
            }
        }

        // [Constraint] A stale grant at StartCapture is authority, not evidence: Abandon(Fenced) with no record
        //   write, the later writer kicked, Failed with the binding, and AwaitRelease Refused. Twin: a Degraded
        //   capture still completes startup.
        [Fact]
        public void Activate_StaleGrantAtCapture_AbandonsFenced_KicksAndAnswersFailed_WhileDegradedCaptureCompletes()
        {
            using (var stale = new LifecycleRig())
            using (var degraded = new LifecycleRig())
            {
                stale.Capture.QueueStart(CaptureStatus.StaleAuthority);
                degraded.Capture.QueueStart(CaptureStatus.Degraded);

                RunActivationAnswer failed = stale.Run.Activate(stale.Activation(), stale.Stop, CancellationToken.None);
                RunActivationAnswer completed = degraded.Run.Activate(degraded.Activation(), degraded.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Failed, failed.Status);
                Assert.Equal("exec-" + LifecycleRig.Invocation, failed.Binding.ExecutionId);
                Assert.Equal("exec-" + LifecycleRig.Invocation, Assert.Single(stale.Obligations.Kicks).Binding.ExecutionId);
                Assert.Empty(stale.Record.LifecycleRequests);
                Assert.Single(stale.Authority.ReleaseRequests);
                Assert.Equal(ReleaseStatus.Refused, stale.AwaitRelease("terminal-1").Status);
                Assert.Equal(RunActivationStatus.Activated, completed.Status);
            }
        }

        // [Constraint] A deadline timer that cannot be armed leaves no held grant without a running deadline: nothing
        //   was resolved or sent, so the startup abandons with nothing durable, retires the deadline before Release,
        //   answers Refused and closes the host; AwaitRelease is Released and host retirement completes with no caller
        //   retry. Twin: an armable deadline completes the startup (the first case).
        [Fact]
        public void Activate_WhenTheDeadlineCannotBeArmed_AbandonsWithNothingDurable_AndReleasesTheGrantWithoutARetry()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Clock.BeforeChange = timer => { throw new InvalidOperationException("timer refused"); };
                int disposalsAtRelease = -1;
                rig.Authority.OnRelease = () => disposalsAtRelease = rig.Clock.Timer(0).Disposals;

                RunActivationAnswer refused = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);
                rig.Clock.BeforeChange = null;
                RunActivationAnswer closed = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Refused, refused.Status);
                Assert.Null(refused.Policy);
                Assert.Empty(rig.Policy.Requests);
                Assert.Empty(rig.Record.ActivateRequests);
                Assert.Single(rig.Authority.ReleaseRequests);
                Assert.Equal(1, disposalsAtRelease);
                Assert.Equal(RefusalExplanation.Closed, closed.Refusal);
                Assert.Single(rig.Authority.AcquireRequests);
                Assert.Equal(ReleaseStatus.Released, rig.AwaitRelease("terminal-1").Status);
                Assert.Equal(RunRetireStatus.Retired, rig.Run.Retire(new RunRetireRequest(rig.Cut()), CancellationToken.None).Status);
            }
        }

        // [Constraint] Clock absence at S2 performs nothing new: Unavailable before ResolvePolicy, and the retry's
        //   reading continues from the held grant and cut.
        [Fact]
        public void Activate_WithoutAClockReadingAtS2_AnswersUnavailableBeforeResolvingPolicy_AndTheRetryCompletes()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Host.FailReadings(1);

                RunActivationAnswer unavailable = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);
                int resolvedBefore = rig.Policy.Requests.Length;
                RunActivationAnswer retried = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Unavailable, unavailable.Status);
                Assert.Equal(0, resolvedBefore);
                Assert.Equal(RunActivationStatus.Existing, retried.Status);
                Assert.Single(rig.Authority.AcquireRequests);
                Assert.Equal(1, rig.Clock.Created);
            }
        }

        // [Constraint] The fixture's gate case (Root's binding-before-acquisition ruling): an answer the predecessor
        //   read gives before anything is acquired names no binding and no Policy, so a gate holding the unsettled
        //   predecessor is never replaced by an execution that was never acquired: PredecessorUnsettled, the read's
        //   Expired and Cancelled, and an unreleased predecessor with no identity (Refused(Invalid)). Neighbour: once
        //   the read answers Settled, the host acquires once and answers Activated with the exact binding.
        [Fact]
        public void Activate_PredecessorReadAnswers_NameNoBindingBeforeAnyAcquisition_AndTheSettledNeighbourActivates()
        {
            using (var unsettled = new LifecycleRig())
            using (var expired = new LifecycleRig())
            using (var cancelled = new LifecycleRig())
            using (var invalid = new LifecycleRig())
            {
                RunnerPredecessor predecessor = NamedPredecessor();
                unsettled.Obligations.QueueSettlement(SettlementStatus.Owed);
                expired.Obligations.QueueSettlement(SettlementStatus.Expired);
                cancelled.Obligations.QueueSettlement(SettlementStatus.Cancelled);
                var unknown = new RunnerPredecessor(PredecessorStanding.Unreleased, null, null, null, false, null);

                RunActivationAnswer early = unsettled.Run.Activate(unsettled.Activation(predecessor), unsettled.Stop, CancellationToken.None);
                RunActivationAnswer lapsed = expired.Run.Activate(expired.Activation(predecessor), expired.Stop, CancellationToken.None);
                RunActivationAnswer withdrawn = cancelled.Run.Activate(cancelled.Activation(predecessor), cancelled.Stop, CancellationToken.None);
                RunActivationAnswer refused = invalid.Run.Activate(invalid.Activation(unknown), invalid.Stop, CancellationToken.None);
                int acquiresBefore = unsettled.Authority.AcquireRequests.Length;
                RunActivationAnswer passed = unsettled.Run.Activate(unsettled.Activation(predecessor), unsettled.Stop, CancellationToken.None);

                AssertNoBinding(early, RunActivationStatus.PredecessorUnsettled);
                AssertNoBinding(lapsed, RunActivationStatus.Expired);
                AssertNoBinding(withdrawn, RunActivationStatus.Cancelled);
                AssertNoBinding(refused, RunActivationStatus.Refused);
                Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);
                Assert.Equal(0, acquiresBefore);
                Assert.Empty(expired.Authority.AcquireRequests);
                Assert.Empty(cancelled.Authority.AcquireRequests);
                Assert.Empty(invalid.Authority.AcquireRequests);
                Assert.Equal(RunActivationStatus.Activated, passed.Status);
                AssertNamesThisInvocation(passed);
                Assert.Equal(FrozenPolicyKind.NoConfiguredCoverage, passed.Policy);
                AssertNamesThisInvocation(Assert.Single(unsettled.Authority.AcquireRequests).Binding);
            }
        }

        // [Constraint] The acquisition-attempt fact is published before Acquire is crossed: a no-slot Activate of the
        //   same invocation while the predecessor read runs answers Uncertain with no binding (nothing can have been
        //   acquired yet), and while Acquire is in flight Uncertain naming the binding (its effect may already have
        //   happened) with no Policy yet. A conflicting invocation answers with no binding at either point, and is
        //   Refused(Conflict) once this invocation's acquisition began; its runner-loss report is then Ignored and the
        //   holder still completes Activated.
        [Fact]
        public void Activate_NoSlotReply_NamesTheBindingOnlyOnceAcquireMayHaveBegun_NeverForAConflictingInvocation()
        {
            using (var rig = new LifecycleRig())
            {
                RunnerPredecessor predecessor = NamedPredecessor();
                Hold read = rig.NewHold("settlement");
                Hold acquire = rig.NewHold("acquire");
                rig.Obligations.SettlementHold = read;
                rig.Authority.AcquireHold = acquire;
                RunActivationAnswer first = null;
                CaseThread holder = rig.Start(() => first = rig.Run.Activate(rig.Activation(predecessor), rig.Stop, CancellationToken.None));
                Assert.True(read.AwaitEntered());

                RunActivationAnswer beforeAcquire = rig.Watched(() => rig.Run.Activate(rig.Activation(predecessor), rig.Stop, CancellationToken.None));
                RunActivationAnswer otherBefore = rig.Watched(() => rig.Run.Activate(OtherInvocation(rig), rig.Stop, CancellationToken.None));
                read.Release();
                Assert.True(acquire.AwaitEntered());
                RunActivationAnswer inFlight = rig.Watched(() => rig.Run.Activate(rig.Activation(predecessor), rig.Stop, CancellationToken.None));
                RunActivationAnswer otherInFlight = rig.Watched(() => rig.Run.Activate(OtherInvocation(rig), rig.Stop, CancellationToken.None));
                var loss = new BoundaryObservationRequest("invocation-2", null, BoundaryKind.Runner, BoundaryObservationKind.Disconnected, LifecycleRig.Runner(), rig.Observed());
                ObservationAnswer otherLoss = rig.Watched(() => rig.Run.ObserveBoundary(loss, CancellationToken.None));
                acquire.Release();
                Assert.True(holder.Join(LifecycleRig.Watchdog));

                AssertNoBinding(beforeAcquire, RunActivationStatus.Uncertain);
                AssertNoBinding(otherBefore, RunActivationStatus.Uncertain);
                Assert.Equal(RunActivationStatus.Uncertain, inFlight.Status);
                AssertNamesThisInvocation(inFlight);
                Assert.Null(inFlight.Policy);
                AssertNoBinding(otherInFlight, RunActivationStatus.Refused);
                Assert.Equal(RefusalExplanation.Conflict, otherInFlight.Refusal);
                Assert.Equal(ObservationAnswer.Ignored, otherLoss);
                Assert.Equal(RunActivationStatus.Activated, first.Status);
                AssertNamesThisInvocation(first);
                Assert.Single(rig.Authority.AcquireRequests);
                Assert.Single(rig.Obligations.SettlementRequests);
            }
        }

        // [Constraint] Reply fields come from one matching-invocation view: while S3 is held after a Resolved policy
        //   was frozen, a no-slot Activate of the same invocation answers Uncertain with the binding and that Policy,
        //   and a conflicting invocation Refused(Conflict) with neither; after completion the same invocation's retry
        //   is Existing with both, and a conflicting invocation that takes the free slot is still Refused(Conflict)
        //   with neither and acquires nothing.
        [Fact]
        public void Activate_ConflictingInvocation_NeverReceivesThisHostsBindingOrPolicy_WhileTheMatchingOneKeepsBoth()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Policy.Queue(ScriptedPolicy.Resolved());
                Hold activate = rig.NewHold("activate");
                rig.Record.ActivateHold = activate;
                RunActivationAnswer first = null;
                CaseThread holder = rig.Start(() => first = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None));
                Assert.True(activate.AwaitEntered());

                RunActivationAnswer matching = rig.Watched(() => rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None));
                RunActivationAnswer conflicting = rig.Watched(() => rig.Run.Activate(OtherInvocation(rig), rig.Stop, CancellationToken.None));
                activate.Release();
                Assert.True(holder.Join(LifecycleRig.Watchdog));
                RunActivationAnswer retried = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);
                RunActivationAnswer conflictAfter = rig.Run.Activate(OtherInvocation(rig), rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Uncertain, matching.Status);
                AssertNamesThisInvocation(matching);
                Assert.Equal(FrozenPolicyKind.Resolved, matching.Policy);
                AssertNoBinding(conflicting, RunActivationStatus.Refused);
                Assert.Equal(RefusalExplanation.Conflict, conflicting.Refusal);
                Assert.Equal(RunActivationStatus.Activated, first.Status);
                Assert.Equal(RunActivationStatus.Existing, retried.Status);
                AssertNamesThisInvocation(retried);
                Assert.Equal(FrozenPolicyKind.Resolved, retried.Policy);
                AssertNoBinding(conflictAfter, RunActivationStatus.Refused);
                Assert.Equal(RefusalExplanation.Conflict, conflictAfter.Refusal);
                AssertNamesThisInvocation(Assert.Single(rig.Authority.AcquireRequests).Binding);
            }
        }

        // [Constraint] Once Acquire was crossed, its unknown or refused answers keep the binding with no Policy (the
        //   acquisition may have taken effect; a Busy writer may hold this execution): Expired, Cancelled, Unavailable,
        //   and Busy as Refused. The earlier acquisition is not undone by a later answer of the same invocation:
        //   retries whose predecessor read answers Expired, then Unavailable (PredecessorUnsettled), still name it and
        //   acquire nothing. An Uncertain S3 keeps the binding and the held Policy.
        [Fact]
        public void Activate_AnswersAfterAcquireWasCrossed_KeepTheBinding_AnUnknownAcquireAndALaterPredecessorReadIncluded()
        {
            using (var expired = new LifecycleRig())
            using (var cancelled = new LifecycleRig())
            using (var unavailable = new LifecycleRig())
            using (var busy = new LifecycleRig())
            using (var uncertain = new LifecycleRig())
            {
                RunnerPredecessor predecessor = NamedPredecessor();
                expired.Obligations.QueueSettlement(SettlementStatus.Settled, SettlementStatus.Expired, SettlementStatus.Unavailable);
                expired.Authority.QueueAcquire(AcquireStatus.Expired);
                cancelled.Authority.QueueAcquire(AcquireStatus.Cancelled);
                unavailable.Authority.QueueAcquire(AcquireStatus.Unavailable);
                busy.Authority.QueueAcquire(AcquireStatus.Busy);
                uncertain.Policy.Queue(ScriptedPolicy.Resolved());
                uncertain.Record.QueueActivate(ActivateStatus.Uncertain);

                RunActivationAnswer unknown = expired.Run.Activate(expired.Activation(predecessor), expired.Stop, CancellationToken.None);
                RunActivationAnswer reread = expired.Run.Activate(expired.Activation(predecessor), expired.Stop, CancellationToken.None);
                RunActivationAnswer unsettled = expired.Run.Activate(expired.Activation(predecessor), expired.Stop, CancellationToken.None);
                RunActivationAnswer withdrawn = cancelled.Run.Activate(cancelled.Activation(), cancelled.Stop, CancellationToken.None);
                RunActivationAnswer unanswered = unavailable.Run.Activate(unavailable.Activation(), unavailable.Stop, CancellationToken.None);
                RunActivationAnswer held = busy.Run.Activate(busy.Activation(), busy.Stop, CancellationToken.None);
                RunActivationAnswer unsent = uncertain.Run.Activate(uncertain.Activation(), uncertain.Stop, CancellationToken.None);

                AssertNamedWithoutPolicy(unknown, RunActivationStatus.Expired);
                AssertNamedWithoutPolicy(reread, RunActivationStatus.Expired);
                AssertNamedWithoutPolicy(unsettled, RunActivationStatus.PredecessorUnsettled);
                Assert.Single(expired.Authority.AcquireRequests);
                Assert.Equal(3, expired.Obligations.SettlementRequests.Length);
                AssertNamedWithoutPolicy(withdrawn, RunActivationStatus.Cancelled);
                AssertNamedWithoutPolicy(unanswered, RunActivationStatus.Unavailable);
                AssertNamedWithoutPolicy(held, RunActivationStatus.Refused);
                Assert.Equal(RunActivationStatus.Uncertain, unsent.Status);
                AssertNamesThisInvocation(unsent);
                Assert.Equal(FrozenPolicyKind.Resolved, unsent.Policy);
            }
        }

        // [Constraint] D-RP-2: a request that overrides nothing, in the shape the fixture sends (Duration zero, soft
        //   maximum 0, both not overridden), gets REQ-021's 20-minute default and REQ-020's default 4: the stamped
        //   and armed deadline, the capture's execution cut and the frozen settings all carry them, and a retry of the
        //   same shape agrees with the held inputs (Existing, not Conflict). A false flag's placeholder never wins and
        //   is never range-checked: non-default placeholders in range (30 s, 2) and out of range (5 s, 9) still
        //   activate with 20 minutes and 4.
        [Fact]
        public void Activate_WithoutOverrides_AppliesTheTwentyMinuteAndSoftMaximumFourDefaults_IgnoringTheCarriedValues()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Record.QueueActivate(ActivateStatus.Uncertain);
                RunActivationRequest plain = Overrides(rig, false, TimeSpan.Zero, false, 0);

                RunActivationAnswer uncertain = rig.Run.Activate(plain, rig.Stop, CancellationToken.None);
                RunActivationAnswer existing = rig.Run.Activate(Overrides(rig, false, TimeSpan.Zero, false, 0), rig.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Uncertain, uncertain.Status);
                Assert.Equal(RunActivationStatus.Existing, existing.Status);
                LifecycleSettings frozen = rig.Record.ActivateRequests[0].Settings;
                Assert.Equal(TimeSpan.FromMinutes(20), frozen.ExecutionDuration);
                Assert.False(frozen.DurationOverridden);
                Assert.Equal(4, frozen.SoftFailureMaximum);
                Assert.False(frozen.SoftFailureOverridden);
                Assert.Equal(TimeSpan.FromMinutes(20), rig.Clock.Timer(0).Dues[0]);
                Assert.Equal(TimeSpan.FromMinutes(20), Assert.Single(rig.Capture.StartRequests).ExecutionCut.Bound);
                Assert.Single(rig.Authority.AcquireRequests);
            }
            foreach (var placeholder in new[] { Tuple.Create(TimeSpan.FromSeconds(30), 2), Tuple.Create(TimeSpan.FromSeconds(5), 9) })
            {
                using (var rig = new LifecycleRig())
                {
                    RunActivationAnswer activated = rig.Run.Activate(Overrides(rig, false, placeholder.Item1, false, placeholder.Item2), rig.Stop, CancellationToken.None);

                    Assert.Equal(RunActivationStatus.Activated, activated.Status);
                    LifecycleSettings frozen = Assert.Single(rig.Record.ActivateRequests).Settings;
                    Assert.Equal(TimeSpan.FromMinutes(20), frozen.ExecutionDuration);
                    Assert.False(frozen.DurationOverridden);
                    Assert.Equal(4, frozen.SoftFailureMaximum);
                    Assert.False(frozen.SoftFailureOverridden);
                    Assert.Equal(TimeSpan.FromMinutes(20), rig.Clock.Timer(0).Dues[0]);
                }
            }
        }

        // [Constraint] Overrides at both ends of their ranges are taken exactly and recorded as overridden: 20
        //   seconds with soft maximum 0, and 20 minutes with soft maximum 4.
        [Fact]
        public void Activate_WithOverridesAtTheirRangeBounds_TakesThemExactly()
        {
            using (var shortest = new LifecycleRig())
            using (var longest = new LifecycleRig())
            {
                RunActivationAnswer low = shortest.Run.Activate(Overrides(shortest, true, TimeSpan.FromSeconds(20), true, 0), shortest.Stop, CancellationToken.None);
                RunActivationAnswer high = longest.Run.Activate(Overrides(longest, true, TimeSpan.FromMinutes(20), true, 4), longest.Stop, CancellationToken.None);

                Assert.Equal(RunActivationStatus.Activated, low.Status);
                LifecycleSettings lowSettings = Assert.Single(shortest.Record.ActivateRequests).Settings;
                Assert.Equal(TimeSpan.FromSeconds(20), lowSettings.ExecutionDuration);
                Assert.True(lowSettings.DurationOverridden);
                Assert.Equal(0, lowSettings.SoftFailureMaximum);
                Assert.True(lowSettings.SoftFailureOverridden);
                Assert.Equal(TimeSpan.FromSeconds(20), shortest.Clock.Timer(0).Dues[0]);
                Assert.Equal(RunActivationStatus.Activated, high.Status);
                LifecycleSettings highSettings = Assert.Single(longest.Record.ActivateRequests).Settings;
                Assert.Equal(TimeSpan.FromMinutes(20), highSettings.ExecutionDuration);
                Assert.True(highSettings.DurationOverridden);
                Assert.Equal(4, highSettings.SoftFailureMaximum);
                Assert.True(highSettings.SoftFailureOverridden);
            }
        }

        // [Constraint] An override outside its range is a visible refusal, never clamped: Refused(Invalid) with no
        //   binding or Policy, before the predecessor read, Acquire or any timer; the refusal is the request's alone,
        //   so the same host then activates a valid request.
        [Fact]
        public void Activate_WithAnOverrideOutOfRange_IsRefusedInvalid_BeforeAnythingIsAcquired()
        {
            var shapes = new[]
            {
                Tuple.Create(true, TimeSpan.FromSeconds(20) - TimeSpan.FromTicks(1), false, 0),
                Tuple.Create(true, TimeSpan.FromMinutes(20) + TimeSpan.FromTicks(1), false, 0),
                Tuple.Create(true, TimeSpan.Zero, false, 0),
                Tuple.Create(true, TimeSpan.FromSeconds(-20), false, 0),
                Tuple.Create(false, TimeSpan.Zero, true, -1),
                Tuple.Create(false, TimeSpan.Zero, true, 5)
            };
            foreach (var shape in shapes)
            {
                using (var rig = new LifecycleRig())
                {
                    RunActivationAnswer refused = rig.Run.Activate(Overrides(rig, shape.Item1, shape.Item2, shape.Item3, shape.Item4, NamedPredecessor()), rig.Stop, CancellationToken.None);
                    int reads = rig.Obligations.SettlementRequests.Length;
                    int acquires = rig.Authority.AcquireRequests.Length;
                    int timers = rig.Clock.Created;
                    RunActivationAnswer valid = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None);

                    AssertNoBinding(refused, RunActivationStatus.Refused);
                    Assert.Equal(RefusalExplanation.Invalid, refused.Refusal);
                    Assert.Equal(0, reads);
                    Assert.Equal(0, acquires);
                    Assert.Equal(0, timers);
                    Assert.Equal(RunActivationStatus.Activated, valid.Status);
                }
            }
        }

        // [Constraint] an Activate of the rig's invocation with exactly these override flags and values.
        private static RunActivationRequest Overrides(LifecycleRig rig, bool durationOverridden, TimeSpan duration, bool softOverridden, int soft, RunnerPredecessor predecessor = null)
        {
            return new RunActivationRequest(LifecycleRig.Invocation, new ExternalReferences("run-1", "test-1", "attempt-1"), durationOverridden, duration, softOverridden, soft, LifecycleRig.Runner(),
                predecessor ?? new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null), rig.Cut());
        }

        // [Constraint] an unreleased predecessor named by its own binding, as the fixture's gate holds it.
        private static RunnerPredecessor NamedPredecessor()
        {
            var earlier = new ExecutionBinding(ScriptedRecord.Root, "exec-invocation-0", "act-invocation-0");
            return new RunnerPredecessor(PredecessorStanding.Unreleased, "invocation-0", earlier, "terminal-0", true, null);
        }

        // [Constraint] an Activate for another invocation than the rig's, on the same host.
        private static RunActivationRequest OtherInvocation(LifecycleRig rig)
        {
            return new RunActivationRequest("invocation-2", new ExternalReferences("run-1", "test-2", "attempt-1"), false, LifecycleRig.Duration, false, 4, LifecycleRig.Runner(),
                new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null), rig.Cut());
        }

        private static void AssertNoBinding(RunActivationAnswer answer, RunActivationStatus status)
        {
            Assert.Equal(status, answer.Status);
            Assert.Null(answer.Binding);
            Assert.Null(answer.Policy);
        }

        private static void AssertNamedWithoutPolicy(RunActivationAnswer answer, RunActivationStatus status)
        {
            Assert.Equal(status, answer.Status);
            AssertNamesThisInvocation(answer);
            Assert.Null(answer.Policy);
        }

        private static void AssertNamesThisInvocation(RunActivationAnswer answer)
        {
            AssertNamesThisInvocation(answer.Binding);
        }

        private static void AssertNamesThisInvocation(ExecutionBinding binding)
        {
            Assert.NotNull(binding);
            Assert.Same(ScriptedRecord.Root, binding.Root);
            Assert.Equal("exec-" + LifecycleRig.Invocation, binding.ExecutionId);
            Assert.Equal("act-" + LifecycleRig.Invocation, binding.ActivationId);
        }

        private static void AssertOrder(string[] journal, params string[] calls)
        {
            Assert.True(CallJournal.InOrder(journal, calls), string.Join(", ", calls) + " out of order in: " + string.Join(", ", journal));
        }
    }
}
