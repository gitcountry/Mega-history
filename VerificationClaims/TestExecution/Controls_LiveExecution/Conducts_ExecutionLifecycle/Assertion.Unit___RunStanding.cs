// ◆ Cases for RunStanding over the WakeClock: one invocation, immutable startup snapshots, no revival, attempt
//   occupancy and the holder's finish, the runner-loss latch, End against D1's own lapse reading under one gate, the
//   line flag against owed facts, and the ending memory's first-value and once-per-loss rules.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] An overlap is controlled, never slept on: a case pauses one thread at an exact point (the clock's
    //   BeforeReading hook inside the gate, or the case's own release) and waits for the other to block or finish;
    //   every release is set and every case thread joined in finally, under the real-time watchdog.
    public sealed class RunStandingUnitTest
    {
        private static readonly TimeSpan Duration = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private const string Invocation = "invocation-1";
        private const string OtherInvocation = "invocation-2";

        [Fact]
        public void Startup_HoldsItsFacts_InImmutableSnapshots_ThroughComplete()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            ExecutionBinding binding = Binding();
            WriterGrant grant = Grant(binding);
            MonotonicCut cut = Cut(clock);
            ActivateRequest inputs = Inputs(grant, Invocation, cut);
            StartupStanding before = standing.Startup;

            Assert.True(standing.TryBeginStartup(Invocation, binding, grant, Runner()));
            StartupStanding acquired = standing.Startup;
            Assert.True(standing.TryHoldDeadline(cut));
            StartupStanding deadlineHeld = standing.Startup;
            Assert.False(standing.TryHoldDeadline(new MonotonicCut(cut.EntryTimestamp + 1, Duration)));
            Assert.True(standing.TryHoldInputs(inputs));
            Assert.False(standing.TryHoldInputs(Inputs(grant, Invocation, cut)));
            Assert.True(standing.TryReach(StartupStage.Prepared));
            Assert.True(standing.TryReach(StartupStage.Prepared));
            Assert.True(standing.TryReach(StartupStage.ActivationDurable));
            RunPhase beforeComplete = standing.Phase;
            Assert.True(standing.TryReach(StartupStage.Complete));
            StartupStanding complete = standing.Startup;

            Assert.Null(before);
            Assert.Equal(StartupStage.Acquired, acquired.Stage);
            Assert.False(acquired.DeadlineHeld);
            Assert.Null(acquired.Inputs);
            Assert.True(deadlineHeld.DeadlineHeld);
            Assert.Equal(cut.EntryTimestamp, deadlineHeld.DeadlineCut.EntryTimestamp);
            Assert.Null(deadlineHeld.Inputs);
            Assert.Equal(StartupStage.Acquired, deadlineHeld.Stage);
            Assert.Same(inputs, complete.Inputs);
            Assert.Equal(StartupStage.Complete, complete.Stage);
            Assert.Same(binding, complete.Binding);
            Assert.Same(grant, complete.Grant);
            Assert.Equal(RunPhase.Starting, beforeComplete);
            Assert.Equal(RunPhase.Admitting, standing.Phase);
        }

        [Fact]
        public void TryReach_RefusesASkippedStage_AndPreparedWithoutInputs()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            Begin(standing, clock);

            bool prepared = standing.TryReach(StartupStage.Prepared);
            bool skipped = standing.TryReach(StartupStage.ActivationDurable);
            bool acquired = standing.TryReach(StartupStage.Acquired);

            Assert.False(prepared);
            Assert.False(skipped);
            Assert.True(acquired);
            Assert.Equal(StartupStage.Acquired, standing.Startup.Stage);
            Assert.Equal(RunPhase.Starting, standing.Phase);
        }

        // [Constraint] One private-host invocation: a second startup, another invocation's startup, inputs or runner
        //   loss are refused during and after the first; a released host starts nothing.
        [Fact]
        public void Startup_RefusesASecondStartupOrInvocation_DuringAndAfterTheFirst()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            ExecutionBinding binding = Binding();
            WriterGrant grant = Grant(binding);
            MonotonicCut cut = Cut(clock);
            Assert.True(standing.TryBeginStartup(Invocation, binding, grant, Runner()));
            Assert.True(standing.TryHoldDeadline(cut));

            bool again = standing.TryBeginStartup(Invocation, binding, grant, Runner());
            bool other = standing.TryBeginStartup(OtherInvocation, binding, grant, Runner());
            bool otherLoss = standing.TryLatchRunnerLoss(OtherInvocation, Observed());
            bool otherInputs = standing.TryHoldInputs(Inputs(grant, OtherInvocation, cut));
            bool ownInputs = standing.TryHoldInputs(Inputs(grant, Invocation, cut));
            standing.MarkReleased();
            bool afterRelease = standing.TryBeginStartup(Invocation, binding, grant, Runner());

            Assert.False(again);
            Assert.False(other);
            Assert.False(otherLoss);
            Assert.False(standing.RunnerLost);
            Assert.False(otherInputs);
            Assert.True(ownInputs);
            Assert.False(afterRelease);
        }

        // [Constraint] A runner loss latched before any startup is inherited by the startup of that invocation: the
        //   grant is still held with its deadline, but no inputs or stage follow. The healthy twin is the full startup
        //   above, with no latch.
        [Fact]
        public void RunnerLoss_LatchedBeforeStartup_IsInherited_ByThatInvocationsStartup()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            ExecutionBinding binding = Binding();
            WriterGrant grant = Grant(binding);
            MonotonicCut cut = Cut(clock);
            ObservationTime observed = Observed();

            bool latched = standing.TryLatchRunnerLoss(Invocation, observed);
            bool duplicate = standing.TryLatchRunnerLoss(Invocation, Observed());
            bool other = standing.TryLatchRunnerLoss(OtherInvocation, Observed());
            bool otherStartup = standing.TryBeginStartup(OtherInvocation, binding, grant, Runner());
            bool ownStartup = standing.TryBeginStartup(Invocation, binding, grant, Runner());
            bool deadline = standing.TryHoldDeadline(cut);
            bool inputs = standing.TryHoldInputs(Inputs(grant, Invocation, cut));
            bool stage = standing.TryReach(StartupStage.Acquired);

            Assert.True(latched);
            Assert.True(duplicate);
            Assert.False(other);
            Assert.Same(observed, standing.RunnerLossObserved);
            Assert.False(otherStartup);
            Assert.True(ownStartup);
            Assert.True(deadline);
            Assert.False(inputs);
            Assert.False(stage);
            Assert.Equal(RunPhase.Starting, standing.Phase);
        }

        [Fact]
        public void RunnerLoss_WhileAdmitting_ClosesLineAdmission_WithoutChangingThePhase()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            Admit(standing, clock);
            Assert.True(standing.TryBeginLine());
            standing.EndLine();

            bool latched = standing.TryLatchRunnerLoss(Invocation, Observed());
            bool line = standing.TryBeginLine();

            Assert.True(latched);
            Assert.False(line);
            Assert.True(standing.RunnerLost);
            Assert.Equal(RunPhase.Admitting, standing.Phase);
        }

        // [Constraint] Once the held execution cut lapses (from exactly its bound), elapsed first, no startup write
        //   succeeds; one tick earlier the same write is held.
        [Fact]
        public void StartupWrites_AfterTheHeldCutLapses_AreRefused_AndOneTickEarlierHeld()
        {
            var lapsedClock = new WakeClock();
            var lapsed = new RunStanding(lapsedClock);
            MonotonicCut lapsedCut = Begin(lapsed, lapsedClock);
            lapsedClock.Advance(Duration);
            var earlyClock = new WakeClock();
            var early = new RunStanding(earlyClock);
            MonotonicCut earlyCut = Begin(early, earlyClock);
            earlyClock.Advance(Duration - TimeSpan.FromTicks(1));

            bool lapsedInputs = lapsed.TryHoldInputs(Inputs(lapsed.Startup.Grant, Invocation, lapsedCut));
            bool lapsedStage = lapsed.TryReach(StartupStage.Acquired);
            bool earlyInputs = early.TryHoldInputs(Inputs(early.Startup.Grant, Invocation, earlyCut));
            bool earlyStage = early.TryReach(StartupStage.Prepared);

            Assert.False(lapsedInputs);
            Assert.False(lapsedStage);
            Assert.True(earlyInputs);
            Assert.True(earlyStage);
        }

        // [Constraint] Ending and Released are never revived: no startup write, second ending, receipt, line,
        //   attempt, abandonment or loss latch changes them.
        [Fact]
        public void Ending_ThenReleased_IsNeverRevived()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            MonotonicCut cut = Begin(standing, clock);

            bool ending = standing.TryEnterEnding("deadline");
            bool secondEnding = standing.TryEnterEnding("loss");
            bool inputs = standing.TryHoldInputs(Inputs(standing.Startup.Grant, Invocation, cut));
            bool stage = standing.TryReach(StartupStage.Acquired);
            bool startup = standing.TryBeginStartup(Invocation, Binding(), Grant(Binding()), Runner());
            bool receipt = standing.TryReceiveEnd();
            RunPhase endingPhase = standing.Phase;
            standing.MarkReleased();
            bool releasedEnding = standing.TryEnterEnding("deadline");
            bool releasedAbandon = standing.TryEnterAbandoning(AbandonCause.NothingDurable);
            bool releasedAttempt = standing.TryBeginLifecycleAttempt();
            bool releasedLine = standing.TryBeginLine();
            bool releasedLoss = standing.TryLatchRunnerLoss(Invocation, Observed());
            standing.MarkReleased();

            Assert.True(ending);
            Assert.False(secondEnding);
            Assert.False(inputs);
            Assert.False(stage);
            Assert.False(startup);
            Assert.False(receipt);
            Assert.Equal(RunPhase.Ending, endingPhase);
            Assert.Equal("deadline", standing.EndingCause);
            Assert.False(releasedEnding);
            Assert.False(releasedAbandon);
            Assert.False(releasedAttempt);
            Assert.False(releasedLine);
            Assert.False(releasedLoss);
            Assert.Equal(RunPhase.Released, standing.Phase);
            Assert.Null(standing.NormalEndReceipt);
        }

        // [Constraint] A host released with nothing acquired (host retirement before any startup) never starts one:
        //   TryBeginStartup, the loss latch and the attempt slot all answer false. Twin: a fresh host starts.
        [Fact]
        public void Released_WithNothingAcquired_RefusesAnyLaterStartup()
        {
            var clock = new WakeClock();
            var released = new RunStanding(clock);
            var fresh = new RunStanding(clock);
            ExecutionBinding binding = Binding();
            released.MarkReleased();

            bool startup = released.TryBeginStartup(Invocation, binding, Grant(binding), Runner());
            bool loss = released.TryLatchRunnerLoss(Invocation, Observed());
            bool attempt = released.TryBeginLifecycleAttempt();
            bool freshStartup = fresh.TryBeginStartup(Invocation, binding, Grant(binding), Runner());

            Assert.False(startup);
            Assert.False(loss);
            Assert.False(attempt);
            Assert.Null(released.Startup);
            Assert.Equal(RunPhase.Released, released.Phase);
            Assert.True(freshStartup);
        }

        [Fact]
        public void Abandoning_FromStarting_KeepsItsCause_AfterRelease_AndHappensOnce()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            Begin(standing, clock);
            AbandonCause? before = standing.Abandoned;

            bool abandoned = standing.TryEnterAbandoning(AbandonCause.Fenced);
            bool again = standing.TryEnterAbandoning(AbandonCause.NothingDurable);
            bool ending = standing.TryEnterEnding("deadline");
            standing.MarkReleased();

            Assert.Null(before);
            Assert.True(abandoned);
            Assert.False(again);
            Assert.False(ending);
            Assert.Equal((AbandonCause?)AbandonCause.Fenced, standing.Abandoned);
            Assert.Null(standing.EndingCause);
        }

        // [Constraint] An Ending entered from Starting before ActivationDurable may abandon (D1 then D4 absent); one
        //   entered after ActivationDurable, or from Admitting, never does.
        [Fact]
        public void Abandoning_FromEnding_OnlyBeforeActivationDurable_AndNeverFromAdmitting()
        {
            var preparedClock = new WakeClock();
            var prepared = new RunStanding(preparedClock);
            Prepare(prepared, preparedClock);
            Assert.True(prepared.TryEnterEnding("deadline"));
            var durableClock = new WakeClock();
            var durable = new RunStanding(durableClock);
            Prepare(durable, durableClock);
            Assert.True(durable.TryReach(StartupStage.ActivationDurable));
            Assert.True(durable.TryEnterEnding("deadline"));
            var admittedClock = new WakeClock();
            var admitted = new RunStanding(admittedClock);
            Admit(admitted, admittedClock);
            bool whileAdmitting = admitted.TryEnterAbandoning(AbandonCause.OtherTenure);
            Assert.True(admitted.TryEnterEnding("deadline"));

            bool fromPrepared = prepared.TryEnterAbandoning(AbandonCause.NothingDurable);
            bool fromDurable = durable.TryEnterAbandoning(AbandonCause.NothingDurable);
            bool fromAdmitted = admitted.TryEnterAbandoning(AbandonCause.OtherTenure);

            Assert.True(fromPrepared);
            Assert.Equal(RunPhase.Abandoning, prepared.Phase);
            Assert.Equal((AbandonCause?)AbandonCause.NothingDurable, prepared.Abandoned);
            Assert.False(fromDurable);
            Assert.Equal(RunPhase.Ending, durable.Phase);
            Assert.False(whileAdmitting);
            Assert.False(fromAdmitted);
            Assert.Equal(RunPhase.Ending, admitted.Phase);
        }

        // [Constraint] An End received one tick before the lapse is the normal end, frozen with its own receipt; at
        //   exactly the lapse it is the deadline's, changes nothing, and D1 then takes the ending.
        [Fact]
        public void TryReceiveEnd_BeforeTheLapse_FreezesTheReceipt_AndAtTheLapseLeavesItToD1()
        {
            var earlyClock = new WakeClock();
            var early = new RunStanding(earlyClock);
            Admit(early, earlyClock);
            earlyClock.Advance(Duration - TimeSpan.FromTicks(1));
            long expected = earlyClock.GetTimestamp();
            var lapsedClock = new WakeClock();
            var lapsed = new RunStanding(lapsedClock);
            Admit(lapsed, lapsedClock);
            lapsedClock.Advance(Duration);

            bool received = early.TryReceiveEnd();
            bool again = early.TryReceiveEnd();
            bool atLapse = lapsed.TryReceiveEnd();
            RunPhase lapsedPhase = lapsed.Phase;
            bool d1 = lapsed.TryEnterEnding("deadline");

            Assert.True(received);
            Assert.False(again);
            Assert.Equal((long?)expected, early.NormalEndReceipt);
            Assert.Equal(RunStanding.NormalEndCause, early.EndingCause);
            Assert.Equal(RunPhase.Ending, early.Phase);
            Assert.False(atLapse);
            Assert.Equal(RunPhase.Admitting, lapsedPhase);
            Assert.Null(lapsed.NormalEndReceipt);
            Assert.True(d1);
            Assert.Equal("deadline", lapsed.EndingCause);
        }

        [Fact]
        public void TryReceiveEnd_AfterD1Latched_LosesWithNothingChanged()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            Admit(standing, clock);
            Assert.True(standing.TryEnterEnding("deadline"));

            bool received = standing.TryReceiveEnd();

            Assert.False(received);
            Assert.Null(standing.NormalEndReceipt);
            Assert.Equal("deadline", standing.EndingCause);
        }

        // [Constraint] "Not held" is explicit: on a clock whose readings start at 0, an End received at reading 0
        //   holds a receipt of 0, while before any receipt it reads null.
        [Fact]
        public void NormalEndReceipt_OnAClockStartingAtZero_HoldsAReceiptOfZero()
        {
            var clock = new WakeClock();
            clock.Advance(TimeSpan.FromTicks(-clock.GetTimestamp()));
            var standing = new RunStanding(clock);
            Admit(standing, clock);
            long? before = standing.NormalEndReceipt;

            bool received = standing.TryReceiveEnd();

            Assert.Equal(0, clock.GetTimestamp());
            Assert.Null(before);
            Assert.True(received);
            Assert.Equal((long?)0, standing.NormalEndReceipt);
        }

        // [Constraint] End is paused at its receipt reading, inside the gate. D1 started then cannot latch: it blocks
        //   on the gate until End has read and latched, so a pre-lapse End never loses to a preemption at its reading.
        [Fact]
        public void End_PausedAtItsReadingInsideTheGate_KeepsD1Out_AndWinsWithThatReading()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            Admit(standing, clock);
            clock.Advance(Duration - TimeSpan.FromTicks(1));
            long expected = clock.GetTimestamp();
            Race race = Race.AtReading(clock, standing, () => { });

            Assert.True(race.D1BlockedWhileEndHeld);
            Assert.True(race.EndAnswer);
            Assert.False(race.D1Answer);
            Assert.Equal((long?)expected, standing.NormalEndReceipt);
            Assert.Equal(RunStanding.NormalEndCause, standing.EndingCause);
            Assert.Equal(RunPhase.Ending, standing.Phase);
        }

        // [Constraint] Twin: the clock passes the lapse while End is paused before its reading inside the gate. End's
        //   decision uses that reading, taken under the gate, so it is the deadline's; D1, blocked meanwhile, then
        //   latches.
        [Fact]
        public void End_WhoseReadingUnderTheGateIsLapsed_LeavesTheEndingToTheBlockedD1()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            Admit(standing, clock);
            clock.Advance(Duration - TimeSpan.FromTicks(1));
            Race race = Race.AtReading(clock, standing, () => clock.Advance(TimeSpan.FromTicks(1)));

            Assert.True(race.D1BlockedWhileEndHeld);
            Assert.False(race.EndAnswer);
            Assert.True(race.D1Answer);
            Assert.Null(standing.NormalEndReceipt);
            Assert.Equal("deadline", standing.EndingCause);
        }

        // [Constraint] LineInProgress follows the actual Run call only: while it acts a second line is refused and
        //   End may still latch; the flag clears the moment Run returns, whether its facts are still owed to SettleOwed
        //   or already durable (the twin), and no line begins after the ending.
        [Fact]
        public void LineInProgress_FollowsTheActiveRunCallOnly_WhetherItsFactsAreOwedOrDurable()
        {
            foreach (bool factsOwed in new[] { true, false })
            {
                var clock = new WakeClock();
                var standing = new RunStanding(clock);
                Admit(standing, clock);
                var entered = new ManualResetEventSlim(false);
                var release = new ManualResetEventSlim(false);
                bool owedAfterRun = false;
                bool began = false;
                CaseThread run = null;
                bool duringRun, secondLine, received, whileEnding, afterRun, lineAfterEnding;
                try
                {
                    run = new CaseThread(() =>
                    {
                        began = standing.TryBeginLine();
                        try
                        {
                            entered.Set();
                            release.Wait(Watchdog);
                            owedAfterRun = factsOwed;
                        }
                        finally
                        {
                            if (began) standing.EndLine();
                        }
                    });
                    Assert.True(entered.Wait(Watchdog));
                    duringRun = standing.LineInProgress;
                    secondLine = standing.TryBeginLine();
                    received = standing.TryReceiveEnd();
                    whileEnding = standing.LineInProgress;
                    release.Set();
                    Assert.True(run.Join(Watchdog));
                    afterRun = standing.LineInProgress;
                    lineAfterEnding = standing.TryBeginLine();
                }
                finally
                {
                    release.Set();
                    if (run != null) run.Join(Watchdog);
                    entered.Dispose();
                    release.Dispose();
                }

                Assert.True(began);
                Assert.True(duringRun);
                Assert.False(secondLine);
                Assert.True(received);
                Assert.True(whileEnding);
                Assert.Equal(factsOwed, owedAfterRun);
                Assert.False(afterRun);
                Assert.False(lineAfterEnding);
            }
        }

        // [Constraint] The attempt slot is occupied independently of the phase: D1 still latches while an attempt
        //   holds it, a second taker is refused, MarkReleased stops new takers but frees nothing, and only
        //   EndLifecycleAttempt frees it.
        [Fact]
        public void LifecycleAttempt_IsOccupiedIndependentlyOfThePhase()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            Admit(standing, clock);

            bool first = standing.TryBeginLifecycleAttempt();
            bool second = standing.TryBeginLifecycleAttempt();
            bool d1 = standing.TryEnterEnding("deadline");
            bool heldAcrossEnding = standing.LifecycleAttemptInProgress;
            standing.EndLifecycleAttempt(true);
            bool afterEnd = standing.TryBeginLifecycleAttempt();
            standing.MarkReleased();
            bool heldAcrossRelease = standing.LifecycleAttemptInProgress;
            standing.EndLifecycleAttempt(false);
            bool afterRelease = standing.TryBeginLifecycleAttempt();

            Assert.True(first);
            Assert.False(second);
            Assert.True(d1);
            Assert.True(heldAcrossEnding);
            Assert.True(afterEnd);
            Assert.True(heldAcrossRelease);
            Assert.False(afterRelease);
            Assert.False(standing.LifecycleAttemptInProgress);
        }

        [Fact]
        public void Delivery_KeepsTheFirstStanding_AndNoneIsNoDelivery()
        {
            var delivered = new RunStanding(new WakeClock());
            var undeliverable = new RunStanding(new WakeClock());
            TerminalDeliveryStanding initial = delivered.Delivery;

            delivered.RecordDelivery(TerminalDeliveryStanding.Delivered);
            delivered.RecordDelivery(TerminalDeliveryStanding.Undeliverable);
            undeliverable.RecordDelivery(TerminalDeliveryStanding.Undeliverable);
            undeliverable.RecordDelivery(TerminalDeliveryStanding.Delivered);

            Assert.Equal(TerminalDeliveryStanding.None, initial);
            Assert.Equal(TerminalDeliveryStanding.Delivered, delivered.Delivery);
            Assert.Equal(TerminalDeliveryStanding.Undeliverable, undeliverable.Delivery);
            Assert.Throws<ArgumentException>(() => delivered.RecordDelivery(TerminalDeliveryStanding.None));
        }

        [Fact]
        public void MissingInputs_AreRefusedAsCallerDefects()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            ExecutionBinding binding = Binding();

            Assert.Throws<ArgumentNullException>(() => new RunStanding(null));
            Assert.Throws<ArgumentNullException>(() => standing.TryBeginStartup(null, binding, Grant(binding), Runner()));
            Assert.Throws<ArgumentNullException>(() => standing.TryBeginStartup(Invocation, null, Grant(binding), Runner()));
            Assert.Throws<ArgumentNullException>(() => standing.TryBeginStartup(Invocation, binding, null, Runner()));
            Assert.Throws<ArgumentNullException>(() => standing.TryHoldInputs(null));
            Assert.Throws<ArgumentNullException>(() => standing.TryEnterEnding(null));
            Assert.Throws<ArgumentNullException>(() => standing.TryLatchRunnerLoss(null, Observed()));
            Assert.Throws<ArgumentNullException>(() => standing.TryLatchRunnerLoss(Invocation, null));
            Assert.Null(standing.Startup);
            Assert.False(standing.RunnerLost);
        }

        // [Constraint] D1 latches only once the held cut has lapsed at its own reading inside the gate, freezing that
        //   reading as the lapse; one tick earlier it changes nothing, an End received before it wins, and nothing
        //   is latched without a held deadline.
        [Fact]
        public void TryEnterDeadline_LatchesOnlyAtTheLapse_FreezingItsReading_AndLosesToAnEarlierEnd()
        {
            var clock = new WakeClock();
            var lapsing = new RunStanding(clock);
            var ended = new RunStanding(clock);
            var unheld = new RunStanding(clock);
            Admit(lapsing, clock);
            Admit(ended, clock);
            clock.Advance(Duration - TimeSpan.FromTicks(1));

            bool early = lapsing.TryEnterDeadline();
            bool received = ended.TryReceiveEnd();
            clock.Advance(TimeSpan.FromTicks(1));
            long lapse = clock.GetTimestamp();
            bool latched = lapsing.TryEnterDeadline();
            bool again = lapsing.TryEnterDeadline();
            bool afterEnd = ended.TryEnterDeadline();

            Assert.False(early);
            Assert.True(latched);
            Assert.False(again);
            Assert.Equal(RunPhase.Ending, lapsing.Phase);
            Assert.Equal(RunStanding.DeadlineCause, lapsing.EndingCause);
            Assert.Equal(lapse, lapsing.LapseTimestamp);
            Assert.True(received);
            Assert.False(afterEnd);
            Assert.Null(ended.LapseTimestamp);
            Assert.Equal(RunStanding.NormalEndCause, ended.EndingCause);
            Assert.False(unheld.TryEnterDeadline());
            Assert.Equal(RunPhase.Starting, unheld.Phase);
        }

        // [Constraint] The holder's finish: in Ending it keeps the slot exactly once to schedule, and again only for
        //   a taker refused while it held the slot; in Admitting it frees the slot at once; a taker refused because
        //   the host is Released leaves no request.
        [Fact]
        public void FinishAttempt_SchedulesOnceInEnding_AndAgainOnlyForATakerRefusedWhileHeld()
        {
            var clock = new WakeClock();
            var admitting = new RunStanding(clock);
            var ending = new RunStanding(clock);
            Admit(admitting, clock);
            Admit(ending, clock);
            Assert.True(ending.TryEnterEnding("deadline"));

            Assert.True(admitting.TryBeginLifecycleAttempt());
            bool admittingSchedules = admitting.FinishAttempt(true);
            Assert.True(ending.TryBeginLifecycleAttempt());
            bool first = ending.FinishAttempt(true);
            bool refused = ending.TryBeginLifecycleAttempt();
            bool second = ending.FinishAttempt(false);
            bool third = ending.FinishAttempt(false);
            bool freed = ending.LifecycleAttemptInProgress;
            ending.MarkReleased();
            bool released = ending.TryBeginLifecycleAttempt();

            Assert.False(admittingSchedules);
            Assert.False(admitting.LifecycleAttemptInProgress);
            Assert.True(first);
            Assert.False(refused);
            Assert.True(second);
            Assert.False(third);
            Assert.False(freed);
            Assert.False(released);
        }

        // [Constraint] The ending memory keeps the first value of each frozen fact, cutoff, terminal and delivery,
        //   and reads each loss sequence once, in order, with the before-terminal mark honoured.
        [Fact]
        public void EndingMemory_KeepsEachFirstFrozenValue_AndAddsEachLossSequenceOnceInOrder()
        {
            var standing = new RunStanding(new WakeClock());
            LifecycleFact frozen = Fact("normal-end", Observed());
            LifecycleFact later = Fact("normal-end", Observed());
            LifecycleFact loss1 = Fact("loss:1", Observed());
            LifecycleFact loss2 = Fact("loss:2", Observed());
            ObservationTime cutoff = Observed();
            var terminal = new TerminalSnapshot("terminal-1", TerminalOutcome.Succeeded, 0, 3, cutoff, null);
            ObservationTime delivered = Observed();

            LifecycleFact kept = standing.Freeze(frozen);
            LifecycleFact resent = standing.Freeze(later);
            standing.AddLoss(1, loss1, true);
            standing.AddLoss(1, Fact("loss:1", Observed()), true);
            standing.AddLoss(2, loss2, false);
            LifecycleFact beforeOnly = standing.NextLoss(true);
            standing.LossRecorded();
            LifecycleFact afterOnly = standing.NextLoss(true);
            LifecycleFact next = standing.NextLoss(false);
            standing.FreezeCutoff(cutoff);
            standing.FreezeCutoff(Observed());
            standing.HoldTerminal(terminal);
            standing.HoldTerminal(new TerminalSnapshot("terminal-2", TerminalOutcome.Failed, 0, 4, cutoff, null));
            standing.RecordDelivery(TerminalDeliveryStanding.Delivered, delivered);
            standing.RecordDelivery(TerminalDeliveryStanding.Undeliverable, Observed());

            Assert.Same(frozen, kept);
            Assert.Same(frozen, resent);
            Assert.Same(loss1, beforeOnly);
            Assert.Null(afterOnly);
            Assert.Same(loss2, next);
            Assert.Equal(2, standing.LossesRead);
            Assert.Same(cutoff, standing.Cutoff);
            Assert.Same(terminal, standing.Terminal);
            Assert.Equal(TerminalDeliveryStanding.Delivered, standing.Delivery);
            Assert.Same(delivered, standing.DeliveryObserved);
        }

        // [Constraint] A second invocation is never admitted, whether the first is held by a startup or only by a
        //   latched runner loss.
        [Fact]
        public void AdmitsInvocation_RefusesASecondInvocation_HeldByAStartupOrALatchedLoss()
        {
            var clock = new WakeClock();
            var started = new RunStanding(clock);
            var latched = new RunStanding(clock);
            Begin(started, clock);
            Assert.True(latched.TryLatchRunnerLoss(Invocation, Observed()));

            Assert.True(new RunStanding(clock).AdmitsInvocation(OtherInvocation));
            Assert.True(started.AdmitsInvocation(Invocation));
            Assert.False(started.AdmitsInvocation(OtherInvocation));
            Assert.True(latched.AdmitsInvocation(Invocation));
            Assert.False(latched.AdmitsInvocation(OtherInvocation));
            Assert.Equal(Invocation, latched.InvocationId);
        }

        // [Constraint] The acquisition-attempt fact is absent until published, then names only its own binding, is
        //   kept through the startup and makes its invocation this host's: another invocation's acquisition, startup
        //   and runner loss are refused. One already this host's by a latched loss refuses the publication itself,
        //   leaving no fact.
        [Fact]
        public void AcquisitionFact_NamesOnlyItsOwnBinding_IsKept_AndRefusesAnotherInvocation()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            var latched = new RunStanding(clock);
            ExecutionBinding binding = Binding();
            var other = new ExecutionBinding(binding.Root, "exec-2", "activation-2");
            Assert.True(latched.TryLatchRunnerLoss(OtherInvocation, Observed()));

            bool before = standing.AcquisitionMayHaveBegun(binding);
            bool published = standing.TryBeginAcquisition(Invocation, binding);
            bool otherPublished = standing.TryBeginAcquisition(OtherInvocation, other);
            bool otherLoss = standing.TryLatchRunnerLoss(OtherInvocation, Observed());
            bool otherStartup = standing.TryBeginStartup(OtherInvocation, other, Grant(other), Runner());
            bool ownStartup = standing.TryBeginStartup(Invocation, binding, Grant(binding), Runner());

            Assert.False(before);
            Assert.True(published);
            Assert.False(otherPublished);
            Assert.False(otherLoss);
            Assert.False(otherStartup);
            Assert.True(ownStartup);
            Assert.True(standing.AcquisitionMayHaveBegun(binding));
            Assert.True(standing.AcquisitionMayHaveBegun(new ExecutionBinding(new StorageRoot("root"), "EXEC-1", "activation-1")));
            Assert.False(standing.AcquisitionMayHaveBegun(other));
            Assert.False(standing.AcquisitionMayHaveBegun(null));
            Assert.Equal(Invocation, standing.InvocationId);
            Assert.False(latched.TryBeginAcquisition(Invocation, binding));
            Assert.False(latched.AcquisitionMayHaveBegun(binding));
        }

        // [Constraint] The line fault latch closes line admission for good with its first reading frozen, changes no
        //   phase and is never latched twice; the outstanding request is held by its first holder only.
        [Fact]
        public void LineFaultLatch_ClosesLineAdmissionOnce_AndTheFirstOutstandingRequestIsKept()
        {
            var clock = new WakeClock();
            var standing = new RunStanding(clock);
            Admit(standing, clock);
            long fault = clock.GetTimestamp();

            bool latched = standing.TryLatchLineFault();
            clock.Advance(TimeSpan.FromSeconds(1));
            bool again = standing.TryLatchLineFault();
            bool line = standing.TryBeginLine();
            bool first = standing.TryHoldRequest("request-1");
            bool second = standing.TryHoldRequest("request-2");
            standing.DropRequest("request-2");
            string kept = standing.OutstandingRequest;
            standing.DropRequest("request-1");

            Assert.True(latched);
            Assert.False(again);
            Assert.Equal(fault, standing.LineFaultTimestamp);
            Assert.False(line);
            Assert.Equal(RunPhase.Admitting, standing.Phase);
            Assert.True(first);
            Assert.False(second);
            Assert.Equal("request-1", kept);
            Assert.Null(standing.OutstandingRequest);
        }

        private static LifecycleFact Fact(string identity, ObservationTime observed)
        {
            return new LifecycleFact(identity, LifecycleFactKind.NormalEnd, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null, null, observed, observed, observed, OwnClosureScope.Execution, null, null, null, 0);
        }

        private static MonotonicCut Begin(RunStanding standing, WakeClock clock)
        {
            ExecutionBinding binding = Binding();
            MonotonicCut cut = Cut(clock);
            Assert.True(standing.TryBeginStartup(Invocation, binding, Grant(binding), Runner()));
            Assert.True(standing.TryHoldDeadline(cut));
            return cut;
        }

        private static void Prepare(RunStanding standing, WakeClock clock)
        {
            MonotonicCut cut = Begin(standing, clock);
            Assert.True(standing.TryHoldInputs(Inputs(standing.Startup.Grant, Invocation, cut)));
            Assert.True(standing.TryReach(StartupStage.Prepared));
        }

        private static void Admit(RunStanding standing, WakeClock clock)
        {
            Prepare(standing, clock);
            Assert.True(standing.TryReach(StartupStage.ActivationDurable));
            Assert.True(standing.TryReach(StartupStage.Complete));
        }

        private static ExecutionBinding Binding()
        {
            return new ExecutionBinding(new StorageRoot("root"), "exec-1", "activation-1");
        }

        private static WriterGrant Grant(ExecutionBinding binding)
        {
            return new WriterGrant(binding, "holder-1", 1, "fence-1", GrantPurpose.Live);
        }

        private static ProcessRef Runner()
        {
            return new ProcessRef(4242, new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.Zero), null);
        }

        private static MonotonicCut Cut(WakeClock clock)
        {
            return new MonotonicCut(clock.GetTimestamp(), Duration);
        }

        private static ActivateRequest Inputs(WriterGrant grant, string invocationId, MonotonicCut cut)
        {
            return new ActivateRequest(grant, invocationId, null, null, null, null, null, cut);
        }

        private static ObservationTime Observed()
        {
            DateTimeOffset at = new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.Zero);
            return new ObservationTime("domain-1", false, 0, 1, Disposition.Observed, at, at, TimeShape.Point, TimeSpan.Zero);
        }

        // [Constraint] One controlled End-against-D1 overlap: End pauses at its first clock reading, inside the gate,
        //   where `atReading` runs; D1 then starts and the case waits only until D1 is blocked or has finished (never a
        //   sleep), records which, then releases End and joins both.
        private sealed class Race
        {
            internal bool D1BlockedWhileEndHeld { get; private set; }
            internal bool EndAnswer { get; private set; }
            internal bool D1Answer { get; private set; }

            internal static Race AtReading(WakeClock clock, RunStanding standing, Action atReading)
            {
                var race = new Race();
                var reading = new ManualResetEventSlim(false);
                var release = new ManualResetEventSlim(false);
                int readings = 0;
                bool d1Done = false;
                CaseThread end = null;
                CaseThread d1 = null;
                clock.BeforeReading = () =>
                {
                    if (Interlocked.Increment(ref readings) != 1) return;
                    atReading();
                    reading.Set();
                    release.Wait(Watchdog);
                };
                try
                {
                    end = new CaseThread(() => race.EndAnswer = standing.TryReceiveEnd());
                    Assert.True(reading.Wait(Watchdog));
                    d1 = new CaseThread(() =>
                    {
                        race.D1Answer = standing.TryEnterEnding("deadline");
                        Volatile.Write(ref d1Done, true);
                    });
                    Assert.True(Until(() => Volatile.Read(ref d1Done) || d1.Blocked));
                    race.D1BlockedWhileEndHeld = !Volatile.Read(ref d1Done);
                    release.Set();
                    Assert.True(end.Join(Watchdog));
                    Assert.True(d1.Join(Watchdog));
                }
                finally
                {
                    clock.BeforeReading = null;
                    release.Set();
                    if (end != null) end.Join(Watchdog);
                    if (d1 != null) d1.Join(Watchdog);
                    reading.Dispose();
                    release.Dispose();
                }
                return race;
            }
        }

        // [Constraint] Yields, never sleeps, until the condition holds or the real-time watchdog passes.
        private static bool Until(Func<bool> condition)
        {
            DateTime limit = DateTime.UtcNow + Watchdog;
            while (!condition())
            {
                if (DateTime.UtcNow >= limit) return false;
                Thread.Yield();
            }
            return true;
        }

        // [Constraint] A case thread whose exception is kept and rethrown on its join, so a failure inside it fails the
        //   calling Fact by name; Blocked reads whether it is waiting (on the gate, in these cases).
        private sealed class CaseThread
        {
            private readonly Thread _thread;
            private Exception _failure;

            internal CaseThread(Action action)
            {
                _thread = new Thread(() =>
                {
                    try { action(); }
                    catch (Exception failure) { _failure = failure; }
                }) { IsBackground = true };
                _thread.Start();
            }

            internal bool Blocked { get { return (_thread.ThreadState & ThreadState.WaitSleepJoin) != 0; } }

            internal bool Join(TimeSpan within)
            {
                bool joined = _thread.Join(within);
                if (joined && _failure != null) throw new InvalidOperationException("a case thread failed", _failure);
                return joined;
            }
        }
    }
}
