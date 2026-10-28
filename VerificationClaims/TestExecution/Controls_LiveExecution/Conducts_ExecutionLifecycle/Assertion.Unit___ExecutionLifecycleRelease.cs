// ◆ Cases for ExecutionLifecycle's ending course to release: step order, frozen facts resent unchanged, one Cleanup
//   fact per change, owed release and storage kept owed with a wake-up, the ending class, a fenced grant, the
//   startup-failure delivery exit and host retirement, over scripted collaborators and the WakeClock.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Unit scope as ExecutionLifecycleStartupUnitTest. Released here is the lifecycle's own answer
    //   over substitutes that answered Released or HandoffBound; it proves no real authority or handoff join.
    public sealed class ExecutionLifecycleReleaseUnitTest
    {
        // [Constraint] These are actual consumed browser answers. Pending activity retains the existing blocker;
        //   a settled Retained directory permits physical release without claiming the profile was removed.
        [Fact]
        public void Cleanup_ReleasesAfterSettledProfileRefusal_WhileActiveProfileWorkKeepsTheBrowserBlocker()
        {
            using (var retired = new LifecycleRig())
            using (var active = new LifecycleRig())
            {
                retired.Admit();
                active.Admit();
                retired.Browser.Profiles = ImmutableArray.Create(new BrowserProfileCleanup("owned-leaf", BrowserProfileCleanupStatus.Retained, "filesystem-refused"));
                active.Browser.Profiles = ImmutableArray.Create(new BrowserProfileCleanup("acting-leaf", BrowserProfileCleanupStatus.Pending, null));
                active.Browser.QueueRetire(BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed);
                active.Obligations.QueueHandoff(new LiveHandoffAnswer(LiveHandoffStatus.Owed, null, ImmutableArray.Create(HandoffBlocker.CleanupNotObserved)));
                EndAnswer ended = retired.End();
                Assert.Equal(ReleaseStatus.Released, retired.AwaitRelease(ended.Terminal.Identity).Status);
                Assert.Equal(BrowserProfileCleanupStatus.Retained, Assert.Single(retired.Browser.LastRetirement.Profiles).Status);
                Assert.Equal(ObservedEffect.Observed, retired.Record.Fact(LifecycleTranslation.CleanupIdentity(1)).Effect);
                EndAnswer stillEnding = active.End();
                ReleaseAnswer owed = active.AwaitRelease(stillEnding.Terminal.Identity);
                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Contains(ReleaseBlocker.BrowserOwed, owed.Blockers);
                Assert.Contains(ReleaseBlocker.CleanupNotObserved, owed.Blockers);
                Assert.Equal(BrowserProfileCleanupStatus.Pending, Assert.Single(active.Browser.LastRetirement.Profiles).Status);
                Assert.Equal(ObservedEffect.Unknown, active.Record.Fact(LifecycleTranslation.CleanupIdentity(1)).Effect);
                Assert.Empty(active.Authority.ReleaseRequests);
            }
        }

        // [Constraint] The healthy course: after the terminal report, AwaitRelease records Delivered (observed at its
        //   own arrival reading) and runs, in order, capture retirement, one Observed Cleanup, delivery, the
        //   recording's closure, the handoff (temporary frames removed), the timer retired before Release, Release
        //   and the kick; Released once, nothing after it repeats, the host closes and host retirement completes.
        [Fact]
        public void AwaitRelease_AfterTheTerminalReport_RunsTheCourseInOrder_AndReleasesOnce()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
                EndAnswer end = rig.End();
                int disposalsAtRelease = -1;
                rig.Authority.OnRelease = () => disposalsAtRelease = rig.Clock.Timer(0).Disposals;
                int readings = rig.Host.Readings.Length;

                ReleaseAnswer released = rig.AwaitRelease(end.Terminal.Identity);
                ReleaseAnswer again = rig.AwaitRelease(end.Terminal.Identity);

                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Empty(released.Blockers);
                AssertOrder(rig.Journal.Calls(), "RecordLifecycle:normal-end", "RetireCapture", "RecordLifecycle:cleanup:1", "RecordLifecycle:terminal-delivery", "CloseCommandRecording", "OfferLiveHandoff", "Release", "Kick");
                Assert.Equal(ObservedEffect.Observed, rig.Record.Fact(LifecycleTranslation.CleanupIdentity(1)).Effect);
                LifecycleFact delivery = rig.Record.Fact(LifecycleTranslation.DeliveryIdentity);
                Assert.Equal(TerminalDeliveryStanding.Delivered, delivery.Delivery);
                Assert.Same(rig.Host.Readings[readings].Observed, delivery.Observed);
                LiveHandoffRequest handoff = Assert.Single(rig.Obligations.HandoffRequests);
                Assert.True(handoff.TemporaryFramesRemoved);
                Assert.Equal(ScriptedAuthority.GrantEpoch, handoff.Grant.Epoch);
                Assert.Equal(1, disposalsAtRelease);
                Assert.Equal(ReleaseStatus.Released, again.Status);
                Assert.Single(rig.Authority.ReleaseRequests);
                Assert.Single(rig.Obligations.Kicks);
                Assert.Single(rig.Record.CloseRequests);
                Assert.False(rig.Progress.Schedule(rig.Binding, true, () => { }));
                Assert.Equal(RefusalExplanation.Closed, rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None).Refusal);
                LineAnswer after = rig.Run.Execute(rig.Line("line-2"), CancellationToken.None);
                Assert.Equal(LineStatus.Terminal, after.Status);
                Assert.Equal(TerminalPersistence.Durable, after.Persistence);
                Assert.Equal(RunRetireStatus.Retired, rig.Run.Retire(new RunRetireRequest(rig.Cut()), CancellationToken.None).Status);
            }
        }

        // [Constraint] An AwaitRelease naming another terminal is refused and records no delivery; one before any
        //   terminal report is Owed (TerminalOwed).
        [Fact]
        public void AwaitRelease_NamingAnotherTerminal_IsRefused_AndBeforeTheReportIsOwed()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                ReleaseAnswer early = rig.AwaitRelease("terminal-1");
                rig.End();

                ReleaseAnswer other = rig.AwaitRelease("terminal-other");

                Assert.Equal(ReleaseStatus.Owed, early.Status);
                Assert.Equal(new[] { ReleaseBlocker.TerminalOwed }, early.Blockers);
                Assert.Equal(ReleaseStatus.Refused, other.Status);
                Assert.Null(rig.Record.Fact(LifecycleTranslation.DeliveryIdentity));
                Assert.Empty(rig.Authority.ReleaseRequests);
            }
        }

        // [Constraint] With no AwaitRelease, an observed exit of the held runner makes delivery Undeliverable (observed
        //   at that finding) and the course releases; a runner still Alive, or of Unknown standing, leaves delivery
        //   owed and authority held.
        [Fact]
        public void Delivery_WithoutAwaitRelease_IsUndeliverableOnlyOnceTheRunnerIsObservedExited()
        {
            using (var exited = new LifecycleRig())
            using (var alive = new LifecycleRig())
            using (var unknown = new LifecycleRig())
            {
                exited.Admit();
                alive.Admit();
                unknown.Admit();
                exited.End();
                alive.End();
                unknown.End();
                exited.Host.RunnerState = ProcessState.Exited;
                unknown.Host.RunnerState = ProcessState.Unknown;

                exited.Wake();
                alive.Wake();
                unknown.Wake();

                LifecycleFact delivery = exited.Record.Fact(LifecycleTranslation.DeliveryIdentity);
                Assert.Equal(TerminalDeliveryStanding.Undeliverable, delivery.Delivery);
                Assert.Equal(ObservedDuration.ToPersistedUnits(exited.Clock.GetTimestamp(), exited.Clock.TimestampFrequency), delivery.Observed.ReceiptTick);
                Assert.Equal(LifecycleRig.Runner().Pid, exited.Host.Observations[1].Processes[0].Pid);
                Assert.Single(exited.Authority.ReleaseRequests);
                Assert.Null(alive.Record.Fact(LifecycleTranslation.DeliveryIdentity));
                Assert.Empty(alive.Authority.ReleaseRequests);
                Assert.Equal(2, alive.Host.Observations.Length);
                Assert.Null(unknown.Record.Fact(LifecycleTranslation.DeliveryIdentity));
                Assert.Empty(unknown.Authority.ReleaseRequests);
            }
        }

        // [Constraint] Clock absence at AwaitRelease records no delivery (Owed, HandoffOwed); the next AwaitRelease
        //   with a reading records it and releases.
        [Fact]
        public void AwaitRelease_WithoutAnArrivalReading_RecordsNoDelivery_AndTheNextOneReleases()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                EndAnswer end = rig.End();
                rig.Host.FailReadings(1);

                ReleaseAnswer owed = rig.AwaitRelease(end.Terminal.Identity);
                LifecycleFact before = rig.Record.Fact(LifecycleTranslation.DeliveryIdentity);
                ReleaseAnswer released = rig.AwaitRelease(end.Terminal.Identity);

                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Equal(new[] { ReleaseBlocker.HandoffOwed }, owed.Blockers);
                Assert.Null(before);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Equal(TerminalDeliveryStanding.Delivered, rig.Record.Fact(LifecycleTranslation.DeliveryIdentity).Delivery);
            }
        }

        // [Constraint] A Release answering Owed keeps the phase and authority: AwaitRelease answers Owed
        //   (AuthorityOwed), a wake-up retries only the release step, and nothing established before is sent again.
        [Fact]
        public void Release_Owed_KeepsThePhase_AndAWakeUpRetriesOnlyTheReleaseStep()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                EndAnswer end = rig.End();
                rig.Authority.QueueRelease(AuthorityReleaseStatus.Owed);

                ReleaseAnswer owed = rig.AwaitRelease(end.Terminal.Identity);
                rig.Wake();
                ReleaseAnswer released = rig.AwaitRelease(end.Terminal.Identity);

                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Equal(new[] { ReleaseBlocker.AuthorityOwed }, owed.Blockers);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Equal(2, rig.Authority.ReleaseRequests.Length);
                Assert.Equal(1, rig.Journal.Count("RecordLifecycle:terminal-delivery"));
                Assert.Equal(1, rig.Journal.Count("CloseCommandRecording"));
                Assert.Equal(1, rig.Journal.Count("OfferLiveHandoff"));
                Assert.Equal(1, rig.Journal.Count("RetireCapture"));
            }
        }

        // [Constraint] Exact retry: a record write answered Uncertain or Unavailable is owed and resent as the same
        //   frozen fact (the same value, still observed at the receipt), never rebuilt from a later reading.
        [Fact]
        public void UncertainOrUnavailableRecords_AreResentAsTheSameFrozenFact()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                rig.Record.Fail(LifecycleTranslation.NormalEndIdentity, LifecycleStatus.Uncertain);
                rig.Record.Fail(LifecycleTranslation.DeliveryIdentity, LifecycleStatus.Unavailable);

                EndAnswer owed = rig.End();
                rig.Wake();
                EndAnswer reported = rig.End();
                ReleaseAnswer pending = rig.AwaitRelease(reported.Terminal.Identity);
                rig.Wake();
                ReleaseAnswer released = rig.AwaitRelease(reported.Terminal.Identity);

                Assert.Equal(EndStatus.Owed, owed.Status);
                Assert.Equal(EndStatus.TerminalReported, reported.Status);
                LifecycleRequest[] ends = Array.FindAll(rig.Record.LifecycleRequests, request => request.Fact.Identity == LifecycleTranslation.NormalEndIdentity);
                Assert.Equal(2, ends.Length);
                Assert.Same(ends[0].Fact, ends[1].Fact);
                LifecycleRequest[] deliveries = Array.FindAll(rig.Record.LifecycleRequests, request => request.Fact.Identity == LifecycleTranslation.DeliveryIdentity);
                Assert.Equal(2, deliveries.Length);
                Assert.Same(deliveries[0].Fact, deliveries[1].Fact);
                Assert.Equal(ReleaseStatus.Owed, pending.Status);
                Assert.Equal(new[] { ReleaseBlocker.HandoffOwed }, pending.Blockers);
                Assert.Equal(ReleaseStatus.Released, released.Status);
            }
        }

        // [Constraint] Cleanup not observed: while the browser retirement stays Owed each attempt re-drives it and the
        //   record holds one Unknown Cleanup (not one per attempt); the first Retired adds one Observed Cleanup. No
        //   lifecycle step waits on the browser: delivery and closure proceed and it
        //   is reported as BrowserOwed, while release is held by the handoff owner, which answers Owed
        //   (CleanupNotObserved) as its contract says while cleanup is unobserved. Twin: a browser that never retires
        //   keeps release held by that same contract-valid answer, with its Cleanup recorded Unknown.
        [Fact]
        public void Cleanup_NotObserved_IsReDrivenEachAttempt_AndRecordedOncePerChange()
        {
            using (var rig = new LifecycleRig())
            using (var stuck = new LifecycleRig())
            {
                rig.Admit();
                stuck.Admit();
                rig.Browser.QueueRetire(BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed);
                stuck.Browser.QueueRetire(BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed);
                var notObserved = new LiveHandoffAnswer(LiveHandoffStatus.Owed, null, ImmutableArray.Create(HandoffBlocker.CleanupNotObserved));
                rig.Obligations.QueueHandoff(notObserved, notObserved);
                stuck.Obligations.QueueHandoff(notObserved, notObserved, notObserved, notObserved, notObserved, notObserved);

                EndAnswer end = rig.End();
                ReleaseAnswer owed = rig.AwaitRelease(end.Terminal.Identity);
                int closesWhileOwed = rig.Record.CloseRequests.Length;
                rig.Wake();
                ReleaseAnswer released = rig.AwaitRelease(end.Terminal.Identity);
                EndAnswer stuckEnd = stuck.End();
                stuck.AwaitRelease(stuckEnd.Terminal.Identity);
                stuck.Wake();
                ReleaseAnswer stuckHeld = stuck.AwaitRelease(stuckEnd.Terminal.Identity);

                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Equal(ReleaseStatus.Owed, owed.Status);
                Assert.Equal(new[] { ReleaseBlocker.CleanupNotObserved, ReleaseBlocker.HandoffOwed, ReleaseBlocker.BrowserOwed }, owed.Blockers);
                Assert.Equal(1, closesWhileOwed);
                Assert.Equal(4, rig.Journal.Count("RetireBrowser"));
                Assert.Equal(1, rig.Journal.Count("RecordLifecycle:cleanup:1"));
                Assert.Equal(ObservedEffect.Unknown, rig.Record.Fact(LifecycleTranslation.CleanupIdentity(1)).Effect);
                Assert.Equal(ObservedEffect.Observed, rig.Record.Fact(LifecycleTranslation.CleanupIdentity(2)).Effect);
                Assert.Null(rig.Record.Fact(LifecycleTranslation.CleanupIdentity(3)));
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Equal(ReleaseStatus.Owed, stuckHeld.Status);
                Assert.Equal(new[] { ReleaseBlocker.CleanupNotObserved, ReleaseBlocker.HandoffOwed, ReleaseBlocker.BrowserOwed }, stuckHeld.Blockers);
                Assert.Empty(stuck.Authority.ReleaseRequests);
                Assert.NotEmpty(stuck.Obligations.HandoffRequests);
                Assert.Single(stuck.Record.CloseRequests);
                Assert.NotNull(stuck.Record.Fact(LifecycleTranslation.DeliveryIdentity));
                Assert.Equal(ObservedEffect.Unknown, stuck.Record.Fact(LifecycleTranslation.CleanupIdentity(1)).Effect);
                Assert.Null(stuck.Record.Fact(LifecycleTranslation.CleanupIdentity(2)));
            }
        }

        // [Constraint] A command-elected terminal keeps its basis, and RetireCapture receives the class the record's
        //   own committed command gives it: a Blocking failure is BlockingFailure; a ContinuationPermitted one over
        //   the frozen soft maximum is ContinuationThreshold.
        [Fact]
        public void CommandTerminal_RetiresCaptureWithItsBasis_AndTheClassOfItsCommittedCommand()
        {
            using (var blocking = new LifecycleRig())
            using (var threshold = new LifecycleRig())
            {
                Prepare(blocking, EffectiveClassification.Blocking, 1);
                Prepare(threshold, EffectiveClassification.ContinuationPermitted, 5);

                EndAnswer blocked = blocking.End();
                EndAnswer exceeded = threshold.End();

                Assert.Equal("admission-1", blocked.Terminal.Basis.FactId);
                Assert.Equal(BasisKind.Command, blocked.Terminal.Basis.Kind);
                RetireCaptureRequest first = Assert.Single(blocking.Capture.RetireRequests);
                Assert.Equal("admission-1", first.Terminal.Basis.FactId);
                Assert.Equal(TriggerClass.BlockingFailure, first.TerminalClass);
                Assert.Equal(TriggerClass.ContinuationThreshold, Assert.Single(threshold.Capture.RetireRequests).TerminalClass);
                Assert.Equal(blocked.Terminal.Identity, Assert.Single(blocking.Record.ReadRequests).ExpectedTerminalIdentity);
                Assert.NotNull(blocking.Record.Fact(LifecycleTranslation.NormalEndIdentity));
                Assert.Equal(EndStatus.TerminalReported, exceeded.Status);
            }
        }

        // [Constraint] Root's TerminalClass ruling: the class translates only the elected terminal's selected
        //   committed basis. A NormalEnd basis (here electing Failed) and a Succeeded terminal give no class; a
        //   command basis whose committed command the read-back does not hold gives none either, and RetireCapture
        //   waits rather than assert one. Each class itself: the command-terminal case (both command classes), the
        //   deadline and loss-election cases (ExecutionTimeout, InterruptionOrBoundaryLoss) and the translation cases.
        [Fact]
        public void TerminalClass_TranslatesOnlyTheSelectedEstablishedBasis()
        {
            using (var failed = new LifecycleRig())
            using (var succeeded = new LifecycleRig())
            using (var unread = new LifecycleRig())
            {
                failed.Admit();
                succeeded.Admit();
                unread.Admit();
                failed.Record.NormalEndOutcome = TerminalOutcome.Failed;
                unread.Run.Execute(unread.Line("line-1"), CancellationToken.None);
                unread.Record.Commands = ImmutableArray<CommandFact>.Empty;
                unread.Record.ElectFromCommand("admission-1", TerminalOutcome.Failed, unread.Observed());

                EndAnswer normal = failed.End();
                succeeded.End();
                EndAnswer elected = unread.End();

                RetireCaptureRequest byNormalEnd = Assert.Single(failed.Capture.RetireRequests);
                Assert.Equal(LifecycleTranslation.NormalEndIdentity, normal.Terminal.Basis.FactId);
                Assert.Equal(LifecycleTranslation.NormalEndIdentity, byNormalEnd.Terminal.Basis.FactId);
                Assert.Null(byNormalEnd.TerminalClass);
                RetireCaptureRequest bySuccess = Assert.Single(succeeded.Capture.RetireRequests);
                Assert.Equal(TerminalOutcome.Succeeded, bySuccess.Terminal.Outcome);
                Assert.Null(bySuccess.TerminalClass);
                Assert.Equal(BasisKind.Command, elected.Terminal.Basis.Kind);
                Assert.Empty(unread.Capture.RetireRequests);
                Assert.NotEmpty(unread.Record.ReadRequests);
            }
        }

        // [Constraint] A stale grant answered during the ending fences this host: no further record write, End and
        //   AwaitRelease Refused, and the stale grant released after physical retirement, with the later writer kicked.
        //   Twin: a browser retirement still Owed (Root's B1 containment course (c)) holds no fenced release once the
        //   owned processes are Retired.
        [Fact]
        public void StaleAuthority_DuringTheEnding_FencesTheHost_ReleasingAfterPhysicalRetirement()
        {
            using (var rig = new LifecycleRig())
            using (var stuck = new LifecycleRig())
            {
                rig.Admit();
                stuck.Admit();
                rig.Record.Fail(LifecycleTranslation.NormalEndIdentity, LifecycleStatus.StaleAuthority);
                stuck.Record.Fail(LifecycleTranslation.NormalEndIdentity, LifecycleStatus.StaleAuthority);
                stuck.Browser.QueueRetire(BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed, BrowserRetireStatus.Owed);

                EndAnswer end = rig.End();
                EndAnswer stuckEnd = stuck.End();

                Assert.Equal(EndStatus.Refused, end.Status);
                Assert.Equal(ReleaseStatus.Refused, rig.AwaitRelease("terminal-1").Status);
                Assert.Single(rig.Authority.ReleaseRequests);
                Assert.Single(rig.Obligations.Kicks);
                Assert.Empty(rig.Record.CloseRequests);
                Assert.Equal(1, rig.Journal.Count("RecordLifecycle:normal-end"));
                Assert.Equal(RunRetireStatus.Retired, rig.Run.Retire(new RunRetireRequest(rig.Cut()), CancellationToken.None).Status);
                Assert.Equal(EndStatus.Refused, stuckEnd.Status);
                Assert.Single(stuck.Authority.ReleaseRequests);
                Assert.Single(stuck.Obligations.Kicks);
                Assert.Empty(stuck.Record.CloseRequests);
            }
        }

        // [Constraint] The startup-failure delivery exit: an activation whose reply was lost before the lapse is read
        //   back by D4 under this tenure, so the Deadline elects Failed and End and AwaitRelease follow the normal
        //   course. Twin: an activation frozen under another epoch abandons as OtherTenure and stays Refused.
        [Fact]
        public void LapseAfterALostActivationReply_ReadsBackThisTenure_AndDeliversTheDeadlineTerminal()
        {
            using (var tenure = new LifecycleRig())
            using (var other = new LifecycleRig())
            {
                RunActivationAnswer failed = LapseDuringActivate(tenure, ScriptedAuthority.GrantEpoch);
                RunActivationAnswer foreign = LapseDuringActivate(other, 9);

                EndAnswer end = tenure.End();
                ReleaseAnswer released = tenure.AwaitRelease(end.Terminal.Identity);

                Assert.Equal(RunActivationStatus.Failed, failed.Status);
                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Equal(TerminalOutcome.Failed, end.Terminal.Outcome);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, end.Terminal.Basis.FactId);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Equal(RunActivationStatus.Failed, foreign.Status);
                Assert.Null(other.Record.Fact(LifecycleTranslation.DeadlineIdentity));
                Assert.Equal(EndStatus.Refused, other.End().Status);
                Assert.Equal(ReleaseStatus.Refused, other.AwaitRelease("terminal-1").Status);
                Assert.Single(other.Authority.ReleaseRequests);
            }
        }

        // [Constraint] Host retirement with nothing acquired takes the slot, closes the host (a later Activate is
        //   Refused(Closed) and acquires nothing) and retires both Workers; while a run is held it answers Owed and
        //   starts, elects or delivers nothing.
        [Fact]
        public void Retire_WithNothingAcquired_ClosesTheHost_WhileAHeldRunAnswersOwedAndStartsNothing()
        {
            using (var idle = new LifecycleRig())
            using (var held = new LifecycleRig())
            {
                held.Admit();
                int mark = held.Journal.Mark();

                RunRetireAnswer retired = idle.Run.Retire(new RunRetireRequest(idle.Cut()), CancellationToken.None);
                RunRetireAnswer owed = held.Run.Retire(new RunRetireRequest(held.Cut()), CancellationToken.None);

                Assert.Equal(RunRetireStatus.Retired, retired.Status);
                Assert.Equal(RefusalExplanation.Closed, idle.Run.Activate(idle.Activation(), idle.Stop, CancellationToken.None).Refusal);
                Assert.Empty(idle.Authority.AcquireRequests);
                Assert.Equal(RunRetireStatus.Owed, owed.Status);
                Assert.Empty(held.Journal.Since(mark));
            }
        }

        // [Constraint] An unknown read never permits abandonment: when D4's pre-activation read-back answers
        //   Unavailable or Changing the startup stays owed (no Abandoning, no release, AwaitRelease not Released); the
        //   next read that finds this tenure's activation records the Deadline through the normal course.
        [Fact]
        public void D4_WithAnUnreadableReadBack_NeverAbandons_AndTheNextReadFindsThisTenure()
        {
            using (var unavailable = new LifecycleRig())
            using (var changing = new LifecycleRig())
            {
                unavailable.Record.QueueRead(ReadExecutionStatus.Unavailable, ReadExecutionStatus.Unavailable);
                changing.Record.QueueRead(ReadExecutionStatus.Changing);

                RunActivationAnswer first = LapseDuringActivate(unavailable, ScriptedAuthority.GrantEpoch);
                RunActivationAnswer second = LapseDuringActivate(changing, ScriptedAuthority.GrantEpoch);
                ReleaseAnswer stillHeld = unavailable.AwaitRelease("terminal-1");
                int releasesWhileUnread = unavailable.Authority.ReleaseRequests.Length;
                LifecycleFact deadlineWhileUnread = unavailable.Record.Fact(LifecycleTranslation.DeadlineIdentity);
                unavailable.Wake();
                changing.Wake();
                EndAnswer end = unavailable.End();

                Assert.Equal(RunActivationStatus.Failed, first.Status);
                Assert.Equal(RunActivationStatus.Failed, second.Status);
                Assert.NotEqual(ReleaseStatus.Released, stillHeld.Status);
                Assert.Equal(0, releasesWhileUnread);
                Assert.Null(deadlineWhileUnread);
                Assert.Equal(EndStatus.TerminalReported, end.Status);
                Assert.Equal(LifecycleTranslation.DeadlineIdentity, end.Terminal.Basis.FactId);
                Assert.NotNull(changing.Record.Fact(LifecycleTranslation.DeadlineIdentity));
                Assert.True(unavailable.Record.ReadRequests.Length >= 2);
            }
        }

        // [Constraint] Host retirement answers Retired only once the releasing attempt has finished: while that
        //   attempt is still in its kick after Released was published it answers Owed.
        [Fact]
        public void Retire_WhileTheReleasingAttemptStillKicks_AnswersOwed_ThenRetired()
        {
            using (var rig = new LifecycleRig())
            {
                rig.Admit();
                EndAnswer end = rig.End();
                Hold kick = rig.NewHold("kick");
                rig.Obligations.KickHold = kick;
                ReleaseAnswer released = null;
                CaseThread release = rig.Start(() => released = rig.Run.AwaitRelease(new AwaitReleaseRequest(rig.Binding, end.Terminal.Identity, rig.Cut()), CancellationToken.None));
                Assert.True(kick.AwaitEntered());

                RunRetireAnswer whileKicking = rig.Run.Retire(new RunRetireRequest(rig.Cut()), CancellationToken.None);
                kick.Release();
                Assert.True(release.Join(LifecycleRig.Watchdog));
                RunRetireAnswer after = rig.Run.Retire(new RunRetireRequest(rig.Cut()), CancellationToken.None);

                Assert.Equal(RunRetireStatus.Owed, whileKicking.Status);
                Assert.Equal(ReleaseStatus.Released, released.Status);
                Assert.Equal(RunRetireStatus.Retired, after.Status);
            }
        }

        private static void Prepare(LifecycleRig rig, EffectiveClassification classification, int softFailures)
        {
            rig.Admit();
            rig.Run.Execute(rig.Line("line-1"), CancellationToken.None);
            var reference = new CommandReference("exec-" + LifecycleRig.Invocation, "admission-1", 1);
            var admission = new CommandAdmission(reference, null, classification, rig.Observed(), 1);
            var result = new ObjectiveResult(ObjectiveResultKind.Failed, null);
            rig.Record.Commands = ImmutableArray.Create(new CommandFact(admission, CommandStage.Completed, null, result, UncertaintyKind.None, null, ContinuationKind.Stop, softFailures, 2));
            rig.Record.ElectFromCommand("admission-1", TerminalOutcome.Failed, rig.Observed());
        }

        private static RunActivationAnswer LapseDuringActivate(LifecycleRig rig, long epoch)
        {
            Hold activation = rig.NewHold("activation");
            rig.Record.ActivateHold = activation;
            rig.Record.ActivationEpoch = epoch;
            RunActivationAnswer answer = null;
            CaseThread startup = rig.Start(() => answer = rig.Run.Activate(rig.Activation(), rig.Stop, CancellationToken.None));
            Assert.True(activation.AwaitEntered());
            rig.Lapse();
            activation.Release();
            Assert.True(startup.Join(LifecycleRig.Watchdog));
            rig.Wake();
            return answer;
        }

        private static void AssertOrder(string[] journal, params string[] calls)
        {
            Assert.True(CallJournal.InOrder(journal, calls), string.Join(", ", calls) + " out of order in: " + string.Join(", ", journal));
        }
    }
}
