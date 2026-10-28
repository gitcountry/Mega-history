// ◆ Cases for LifecycleTranslation: observations from frozen readings, browser losses as record facts, receipt
//   order, the frozen policy, trigger classes, stop standings and release blockers; pure, no collaborator runs.
using System;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Expected values come from the declared contracts (ObservedDuration's unit, the loss mapping in
    //   ExecutionLifecycle's Losses, IOutcomeRules' election rules, StopStanding's data home), never from this code.
    public sealed class LifecycleTranslationUnitTest
    {
        // [Constraint] Independently encoded from ValueDigest's public byte contract, not this identity helper:
        //   ["exec-az","process-observation","Runner","4242","639287605230000004","ProcessExitObserved"].
        [Fact]
        public void ProcessObservationIdentity_MatchesTheNormativeLiteralTuple_KeepingCaseAndBirthOffsetAliasesStable()
        {
            var binding = new ExecutionBinding(new StorageRoot("root"), "ExEc-AZ", "activation");
            var birth = new DateTimeOffset(2026, 10, 28, 1, 2, 3, TimeSpan.FromHours(-4)).AddTicks(4);
            var process = new ProcessRef(4242, birth, new OwnedScope("scope", OwnedScopeKind.Execution));
            const string expected = "9196ed68be03cb45c49f338eb487f17ecd6a4ada73ff344e72082cd44b46f932";

            Assert.Equal(expected, LifecycleTranslation.ProcessObservationIdentity(binding, "Runner", process, BoundaryObservationKind.ProcessExitObserved));
            var alias = new ExecutionBinding(new StorageRoot("another-locator"), "EXEC-AZ", "another-activation");
            var sameBirth = new ProcessRef(4242, birth.ToOffset(TimeSpan.Zero), new OwnedScope("another-scope", OwnedScopeKind.SharedWorker));
            Assert.Equal(expected, LifecycleTranslation.ProcessObservationIdentity(alias, "Runner", sameBirth, BoundaryObservationKind.ProcessExitObserved));
            Assert.NotEqual(expected, LifecycleTranslation.ProcessObservationIdentity(binding, "Runner", process, BoundaryObservationKind.ProcessNotPresent));
            Assert.NotEqual(expected, LifecycleTranslation.ProcessObservationIdentity(binding, "RuntimeHost", process, BoundaryObservationKind.ProcessExitObserved));
        }

        [Fact]
        public void Reading_ConvertsTheFrozenTimestampOnce_KeepingTheDomainAsHeld_AndClaimingNoUtc()
        {
            ObservationTime ticks = LifecycleTranslation.Reading(123, TimeSpan.TicksPerSecond, "mega-clock-a");
            ObservationTime milliseconds = LifecycleTranslation.Reading(5, 1000, "mega-clock-a");
            ObservationTime unestablished = LifecycleTranslation.Reading(7, TimeSpan.TicksPerSecond, null);

            Assert.Equal(123, ticks.ReceiptTick);
            Assert.Equal(TimeSpan.FromTicks(1), ticks.Precision);
            Assert.Equal("mega-clock-a", ticks.ClockDomain);
            Assert.False(ticks.SourceKnown);
            Assert.Equal(Disposition.Unavailable, ticks.UtcDisposition);
            Assert.Equal(50000, milliseconds.ReceiptTick);
            Assert.Equal(TimeSpan.FromMilliseconds(1), milliseconds.Precision);
            Assert.Null(unestablished.ClockDomain);
            Assert.Equal(7, unestablished.ReceiptTick);
        }

        // [Constraint] ControlDisconnected is Chrome / Disconnected, MemberExited Chrome / StopObserved and
        //   PageClosed PageLifecycle / StopObserved; each keeps its own received and source times, closure context and
        //   session, and the given attribution exactly (null stays null).
        [Fact]
        public void Loss_MapsEachKindToItsBoundary_AndCopiesItsOwnTimesClosureAndSession()
        {
            ObservationTime received = Time("d", 10);
            ObservationTime source = Time("d", 9);
            ObservationTime began = Time("d", 8);
            var session = new SessionRef("exec-1", "session-1", 3);
            var target = new SessionRef("exec-1", "session-1", 3);
            var command = new CommandReference("exec-1", "admission-1", 1);

            LifecycleFact disconnected = LifecycleTranslation.Loss(new BrowserLoss(7, BrowserLossKind.ControlDisconnected, session, null, received, source, ClosureScope.Session, target, began), command);
            LifecycleFact exited = LifecycleTranslation.Loss(new BrowserLoss(8, BrowserLossKind.MemberExited, session, null, received, null, ClosureScope.Execution, null, began), null);
            LifecycleFact closed = LifecycleTranslation.Loss(new BrowserLoss(9, BrowserLossKind.PageClosed, null, null, received, null, ClosureScope.None, null, null), null);

            Assert.Equal("loss:7", disconnected.Identity);
            Assert.Equal(LifecycleFactKind.BoundaryObservation, disconnected.Kind);
            Assert.Equal(BoundaryKind.Chrome, disconnected.Boundary);
            Assert.Equal(BoundaryObservationKind.Disconnected, disconnected.Observation);
            Assert.Same(command, disconnected.Command);
            Assert.Same(received, disconnected.Observed);
            Assert.Same(source, disconnected.Source);
            Assert.Same(began, disconnected.OwnClosureBegan);
            Assert.Equal(OwnClosureScope.Session, disconnected.ClosureScope);
            Assert.Equal(3, disconnected.ClosureTarget.Occurrence);
            Assert.Equal("session-1", disconnected.Session.SessionId);
            Assert.Null(disconnected.Participant);
            Assert.Equal(BoundaryKind.Chrome, exited.Boundary);
            Assert.Equal(BoundaryObservationKind.StopObserved, exited.Observation);
            Assert.Equal(OwnClosureScope.Execution, exited.ClosureScope);
            Assert.Null(exited.Command);
            Assert.Null(exited.Participant);
            Assert.Equal(string.Empty, exited.Source.ClockDomain);
            Assert.Equal(BoundaryKind.PageLifecycle, closed.Boundary);
            Assert.Equal(BoundaryObservationKind.StopObserved, closed.Observation);
            Assert.Null(closed.Session);
            Assert.Null(closed.Participant);
            Assert.Equal(string.Empty, closed.OwnClosureBegan.ClockDomain);
        }

        [Fact]
        public void Loss_PreservesWhichKnownMemberExited_IncludingSamePidWithDifferentBirth()
        {
            var birth = new DateTimeOffset(2026, 10, 26, 12, 34, 56, TimeSpan.FromMinutes(330)).AddTicks(17);
            var scope = new OwnedScope("exec-1", OwnedScopeKind.Execution);
            var members = new[] { new ProcessRef(7001, birth, scope), new ProcessRef(7002, birth, scope),
                new ProcessRef(7001, birth.AddTicks(1), scope) };
            var session = new SessionRef("exec-1", "session-1", 3);
            var command = new CommandReference("exec-1", "admission-1", 1);
            ObservationTime received = Time("finding", 20), source = Time("exit", 7), began = Time("closure", 5);
            foreach (ProcessRef member in members)
            {
                var loss = new BrowserLoss(8, BrowserLossKind.MemberExited, session, member, received, source,
                    ClosureScope.Session, session, began);

                LifecycleFact fact = LifecycleTranslation.Loss(loss, command);

                Assert.NotNull(fact.Participant);
                Assert.Equal(member.Pid, fact.Participant.Pid);
                Assert.Equal(member.StartTime.Ticks, fact.Participant.StartTime.Ticks);
                Assert.Equal(member.StartTime.Offset, fact.Participant.StartTime.Offset);
                Assert.Equal("BrowserMember", fact.Participant.Role);
                Assert.Null(fact.ParticipantId);
                Assert.Equal("loss:8", fact.Identity);
                Assert.Equal(LifecycleFactKind.BoundaryObservation, fact.Kind);
                Assert.Equal(BoundaryKind.Chrome, fact.Boundary);
                Assert.Equal(BoundaryObservationKind.StopObserved, fact.Observation);
                Assert.Same(command, fact.Command);
                Assert.Same(received, fact.Observed);
                Assert.Same(source, fact.Source);
                Assert.Same(began, fact.OwnClosureBegan);
                Assert.Equal("session-1", fact.Session.SessionId);
                Assert.Equal(3, fact.Session.Occurrence);
                Assert.Equal(OwnClosureScope.Session, fact.ClosureScope);
                Assert.Equal(3, fact.ClosureTarget.Occurrence);
            }
        }

        // [Constraint] Receipt order uses receipt ticks of one established domain; equal ticks count as before, and
        //   unestablished or different domains have no order, so the loss is never moved behind the terminal.
        [Fact]
        public void ReceivedBefore_OrdersByReceiptTicksOfOneDomainOnly()
        {
            ObservationTime receipt = Time("d", 100);

            Assert.True(LifecycleTranslation.ReceivedBefore(Time("d", 99), receipt));
            Assert.True(LifecycleTranslation.ReceivedBefore(Time("d", 100), receipt));
            Assert.False(LifecycleTranslation.ReceivedBefore(Time("d", 101), receipt));
            Assert.True(LifecycleTranslation.ReceivedBefore(Time("other", 101), receipt));
            Assert.True(LifecycleTranslation.ReceivedBefore(Time("", 101), receipt));
            Assert.True(LifecycleTranslation.ReceivedBefore(Time(null, 101), receipt));
        }

        // [Constraint] IOutcomeRules.OnResult's election rule decides the class of a command basis: a Blocking or
        //   Neutral failure elects at once (BlockingFailure); a ContinuationPermitted one elects only past the frozen
        //   maximum (ContinuationThreshold), so the count itself is never re-judged here.
        [Fact]
        public void CommandClass_OfAnElectingCommand_FollowsItsCommittedClassification()
        {
            Assert.Equal(TriggerClass.BlockingFailure, LifecycleTranslation.CommandClass(Command(EffectiveClassification.Blocking, ObjectiveResultKind.Failed, 0)));
            Assert.Equal(TriggerClass.BlockingFailure, LifecycleTranslation.CommandClass(Command(EffectiveClassification.Neutral, ObjectiveResultKind.Failed, 0)));
            Assert.Equal(TriggerClass.BlockingFailure, LifecycleTranslation.CommandClass(Command(EffectiveClassification.Blocking, ObjectiveResultKind.WaitExpired, 0)));
            Assert.Equal(TriggerClass.ContinuationThreshold, LifecycleTranslation.CommandClass(Command(EffectiveClassification.ContinuationPermitted, ObjectiveResultKind.Failed, 5)));
            Assert.Null(LifecycleTranslation.CommandClass(null));
        }

        // [Constraint] IOutcomeRules.OnLifecycle's election rule decides the class of a lifecycle basis: only a
        //   Deadline (ExecutionTimeout) or an electing boundary observation (InterruptionOrBoundaryLoss) can be one;
        //   a NormalEnd basis gives none.
        [Fact]
        public void LifecycleClass_IsExecutionTimeoutForADeadlineBasis_AndInterruptionForAnElectingBoundaryBasis()
        {
            Assert.Equal(TriggerClass.ExecutionTimeout, LifecycleTranslation.LifecycleClass(LifecycleTranslation.Deadline(Time("d", 1))));
            Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, LifecycleTranslation.LifecycleClass(Boundary(BoundaryKind.Chrome, BoundaryObservationKind.Disconnected)));
            Assert.Equal(TriggerClass.InterruptionOrBoundaryLoss, LifecycleTranslation.LifecycleClass(Boundary(BoundaryKind.PageLifecycle, BoundaryObservationKind.StopObserved)));
            Assert.Null(LifecycleTranslation.LifecycleClass(LifecycleTranslation.NormalEnd(Time("d", 1))));
            Assert.Null(LifecycleTranslation.LifecycleClass(null));
        }

        [Fact]
        public void With_AddsABlockerOnce_AndKeepsTheOrder()
        {
            ImmutableArray<ReleaseBlocker> base1 = ImmutableArray.Create(ReleaseBlocker.CaptureOwed, ReleaseBlocker.CleanupNotObserved);

            Assert.Equal(new[] { ReleaseBlocker.CaptureOwed, ReleaseBlocker.CleanupNotObserved, ReleaseBlocker.LineFactRefused }, LifecycleTranslation.With(base1, ReleaseBlocker.LineFactRefused));
            Assert.Equal(new[] { ReleaseBlocker.CaptureOwed, ReleaseBlocker.CleanupNotObserved }, LifecycleTranslation.With(base1, ReleaseBlocker.CaptureOwed));
            Assert.Equal(new[] { ReleaseBlocker.WritersOwed }, LifecycleTranslation.With(default(ImmutableArray<ReleaseBlocker>), ReleaseBlocker.WritersOwed));
        }

        // [Constraint] REQ-021: no unobserved stop is reported as successful; NothingOutstanding observed nothing to
        //   stop and claims only Requested; no answer at all (Intervene threw) is Unknown, recorded as an Unknown
        //   intervention at the lapse, never as nothing to stop.
        [Fact]
        public void Stop_StatesIntervenesOwnStanding_AndClaimsNoStopWhenNothingWasOutstanding()
        {
            ObservationTime lapse = Time("d", 7);
            LifecycleFact unanswered = LifecycleTranslation.Intervention(null, lapse);
            Assert.Equal(StopStanding.Unknown, LifecycleTranslation.Stop(null));
            Assert.Equal(ObservedEffect.Unknown, unanswered.Effect);
            Assert.Same(lapse, unanswered.Observed);
            Assert.Equal(StopStanding.Observed, LifecycleTranslation.Stop(new BrowserInterveneAnswer(BrowserInterveneStatus.Observed, Time("d", 1))));
            Assert.Equal(StopStanding.Failed, LifecycleTranslation.Stop(new BrowserInterveneAnswer(BrowserInterveneStatus.Failed, Time("d", 1))));
            Assert.Equal(StopStanding.Unknown, LifecycleTranslation.Stop(new BrowserInterveneAnswer(BrowserInterveneStatus.Unknown, null)));
            Assert.Equal(StopStanding.Requested, LifecycleTranslation.Stop(new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, null)));
            Assert.Equal(ObservedEffect.None, LifecycleTranslation.Effect(BrowserInterveneStatus.NothingOutstanding));
        }

        [Fact]
        public void Blockers_NameEachHandoffBlockerOnceInTheReleaseVocabulary_WithHandoffOwedAlways()
        {
            ImmutableArray<ReleaseBlocker> mapped = LifecycleTranslation.Blockers(ImmutableArray.Create(HandoffBlocker.TerminalNotDurable, HandoffBlocker.CleanupNotObserved, HandoffBlocker.CleanupNotObserved, HandoffBlocker.ProducersNotRetired, HandoffBlocker.DeliveryNotSettled));
            ImmutableArray<ReleaseBlocker> none = LifecycleTranslation.Blockers(default(ImmutableArray<HandoffBlocker>));

            Assert.Equal(new[] { ReleaseBlocker.CaptureOwed, ReleaseBlocker.CleanupNotObserved, ReleaseBlocker.HandoffOwed, ReleaseBlocker.TerminalOwed }, mapped);
            Assert.Equal(new[] { ReleaseBlocker.HandoffOwed }, none);
        }

        // [Constraint] The resolution is frozen exactly as answered (REQ-035): digest, terms and reason unchanged.
        [Fact]
        public void Frozen_KeepsTheResolutionExactlyAsAnswered()
        {
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, ImmutableArray<EvidenceObligation>.Empty, null, null, null);
            FrozenPolicyResolution resolved = LifecycleTranslation.Frozen(new PolicyResolutionResult(PolicyResolutionStatus.Resolved, "sha-1", terms, InvalidSettingsReason.None));
            FrozenPolicyResolution invalid = LifecycleTranslation.Frozen(new PolicyResolutionResult(PolicyResolutionStatus.Invalid, "sha-2", null, InvalidSettingsReason.OldFormat));
            FrozenPolicyResolution unavailable = LifecycleTranslation.Frozen(new PolicyResolutionResult(PolicyResolutionStatus.Unavailable, null, null, InvalidSettingsReason.None));

            Assert.Equal(FrozenPolicyKind.Resolved, resolved.Kind);
            Assert.Same(terms, resolved.Terms);
            Assert.Equal("sha-1", resolved.Digest);
            Assert.Equal(FrozenPolicyKind.Invalid, invalid.Kind);
            Assert.Equal(InvalidSettingsReason.OldFormat, invalid.InvalidReason);
            Assert.Equal(FrozenPolicyKind.Unavailable, unavailable.Kind);
            Assert.Null(unavailable.Digest);
            Assert.False(LifecycleTranslation.Resolution(PolicyResolutionStatus.Expired));
            Assert.False(LifecycleTranslation.Resolution(PolicyResolutionStatus.Cancelled));
        }

        private static ObservationTime Time(string domain, long tick)
        {
            return new ObservationTime(domain, false, 0, tick, Disposition.Observed, new DateTimeOffset(), new DateTimeOffset(), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static CommandFact Command(EffectiveClassification classification, ObjectiveResultKind kind, int softFailures)
        {
            var admission = new CommandAdmission(new CommandReference("exec-1", "admission-1", 1), null, classification, Time("d", 1), 1);
            return new CommandFact(admission, CommandStage.Completed, null, new ObjectiveResult(kind, null), UncertaintyKind.None, null, ContinuationKind.Stop, softFailures, 2);
        }

        private static LifecycleFact Boundary(BoundaryKind boundary, BoundaryObservationKind observation)
        {
            return new LifecycleFact("loss:1", LifecycleFactKind.BoundaryObservation, boundary, observation, ObservedEffect.None, TerminalDeliveryStanding.None, null, null, null, Time("d", 1), Time("d", 1), Time("d", 1), OwnClosureScope.None, null, null, null, 0);
        }
    }
}
