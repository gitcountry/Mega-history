//◆ Unit cases for Conducts_CaptureLifecycle's memory and pure rules: the latch and admission gate, start-step
//◆  reservations, the held cut, unprotected commands, a Start's publication against a displacement in either order
//◆  and against an ending that already consumed its standing, ended-window counts, the frozen frame uses and the
//◆  identities and frame-loss summaries capture derives. Course and protocol cases over real units are box cases
//◆  (Assertion.Box___CaptureControl).
using System;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle.LifecycleValues;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ Owed here, not constructible at unit level: cases that need a buffer answer, a FramesRead or a
    //◆  BufferedFrame (internal to the buffer unit, issued only by the real buffer): claims never double-ending a
    //◆  protection, a displaced Pending course, a slow still barrier, Optional displacement and Required priority,
    //◆  pre-selection Expired/Cancelled and final Unavailable still reads, the four groups from a real stream. Their
    //◆  behaviour over the real buffer is covered or owed at the box level. A FrameProtection built here with its
    //◆  public data constructor is a value the buffer never issued: these cases prove this standing's own custody
    //◆  steps in a chosen order, not buffer issuance, CaptureLifecycle's placement of those steps or a native race.
    public sealed class Conducts_CaptureLifecycleUnitTest
    {
        private static readonly CommandReference Plain = Command("cmd-p", 8);

        //◇ the handle a plain line's Start obtained (its fields as the buffer would issue them).
        private static FrameProtection PlainProtection() { return new FrameProtection(1, Plain, At(2), TimeSpan.FromSeconds(90)); }

        //◇ This is the order the buffer's single hand-back can take while another Start is between its Protect and
        //◇  its publication.
        [Fact]
        public void Opened_PublishesTheProtectionAsDisplaced_WhenItWasDisplacedBeforePublication()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();

            object start = standing.Publishing(Plain);
            Assert.True(standing.Displace(protection));
            standing.Opened(start, protection);
            standing.Published(start);

            AssertDisplacedOnly(standing);
        }

        [Fact]
        public void Opened_ThenDisplace_LeavesTheSameDisplacedStanding()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();

            object start = standing.Publishing(Plain);
            standing.Opened(start, protection);
            Assert.Same(protection, Assert.Single(standing.OpenProtections()));
            Assert.True(standing.Displace(protection));
            standing.Published(start);

            AssertDisplacedOnly(standing);
        }

        [Fact]
        public void Published_RemovesExactlyItsCallsEntry_SoNoDisplacementIsRetainedAfterEveryExit()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            object first = standing.Publishing(Plain);
            object second = standing.Publishing(Plain);
            object other = standing.Publishing(Command("cmd-q", 9));

            standing.Published(first);
            standing.Published(first);
            standing.Published(null);
            standing.Published(other);
            Assert.True(standing.Displace(protection));
            standing.Published(second);

            Assert.False(standing.Displace(protection));
            Assert.Empty(standing.OpenProtections());
            Assert.Empty(standing.UnprotectedCommands());
            Assert.Empty(standing.Pending());
        }

        //◇ The buffer can hand a displacement back at a later drain, after the command's course already ended.
        [Fact]
        public void Displace_IgnoresALateDisplacement_WhenTheCourseAlreadyEnded()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            object start = standing.Publishing(Plain);
            standing.Opened(start, protection);
            standing.Published(start);
            standing.Hold(new PendingBoundary(protection, Plain, At(5), 0, null, null, null, null, BoundaryDeliveryStage.End, ProtectionEnd.Released));
            standing.Ended(protection, ProtectionEnd.Released, false);

            Assert.False(standing.Displace(protection));

            Assert.Empty(standing.OpenProtections());
            Assert.Empty(standing.UnprotectedCommands());
            Assert.Empty(standing.Pending());
        }

        [Fact]
        public void Opened_NeverReopensADisplacedProtection_WhenDuplicateStartsOverlapItsDisplacement()
        {
            FrameProtection protection = PlainProtection();

            var between = new CaptureStanding();
            object a = between.Publishing(Plain), b = between.Publishing(Plain);
            between.Opened(a, protection);
            Assert.True(between.Displace(protection));
            between.Opened(b, protection);
            between.Published(a);
            between.Published(b);
            AssertDisplacedOnly(between);

            var before = new CaptureStanding();
            a = before.Publishing(Plain);
            b = before.Publishing(Plain);
            Assert.True(before.Displace(protection));
            before.Opened(b, protection);
            before.Opened(a, protection);
            before.Published(b);
            before.Published(a);
            AssertDisplacedOnly(before);

            var after = new CaptureStanding();
            a = after.Publishing(Plain);
            b = after.Publishing(Plain);
            after.Opened(a, protection);
            after.Opened(b, protection);
            Assert.Same(protection, Assert.Single(after.OpenProtections()));
            Assert.True(after.Displace(protection));
            after.Published(a);
            after.Published(b);
            AssertDisplacedOnly(after);
        }

        //◇ A1 stalls before publishing while a later duplicate A2 leaves first: a removal by command alone would take
        //◇  A1's marked entry and let A1 open the ended handle.
        [Fact]
        public void Published_LeavesAStalledCallsDisplacement_WhenALaterSameCommandCallEndsFirst()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();

            object a1 = standing.Publishing(Plain);
            Assert.True(standing.Displace(protection));
            object a2 = standing.Publishing(Plain);
            standing.Published(a2);
            standing.Opened(a1, protection);
            standing.Published(a1);

            AssertDisplacedOnly(standing);
            Assert.False(standing.Displace(protection));
        }

        [Fact]
        public void Opened_DoesNotRecreateAConsumedDisplacedStanding_WhenADuplicateStartPublishesAfterTheEnding()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            CommandReference other = Command("cmd-q", 9);
            var owned = new FrameProtection(2, other, At(3), TimeSpan.FromSeconds(90));
            object first = standing.Publishing(Plain), delayed = standing.Publishing(Plain), unrelated = standing.Publishing(other);
            Assert.True(standing.Displace(protection));
            standing.Opened(first, protection);
            standing.Published(first);

            UnprotectedCommand ending;
            FrameProtection open, held;
            standing.Locate(Plain, out ending, out open, out held);
            Assert.NotNull(ending);
            Assert.True(ending.Displaced);
            standing.RemoveUnprotected(Plain);
            standing.Opened(delayed, protection);
            standing.Published(delayed);
            standing.Opened(unrelated, owned);
            standing.Published(unrelated);

            Assert.Empty(standing.UnprotectedCommands());
            Assert.Same(owned, Assert.Single(standing.OpenProtections()));
            Assert.Empty(standing.Pending());
            Assert.False(standing.Displace(protection));
        }

        //◇ Healthy neighbour of the consumed-standing case: here the delayed Start publishes before the ending.
        [Fact]
        public void Opened_KeepsTheOneDisplacedStandingForTheEnding_WhenTheDuplicatePublishesBeforeIt()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            object first = standing.Publishing(Plain), delayed = standing.Publishing(Plain);
            Assert.True(standing.Displace(protection));
            standing.Opened(first, protection);
            standing.Published(first);
            standing.Opened(delayed, protection);
            standing.Published(delayed);

            AssertDisplacedOnly(standing);
            UnprotectedCommand ending;
            FrameProtection open, held;
            standing.Locate(Plain, out ending, out open, out held);
            Assert.NotNull(ending);
            Assert.True(ending.Displaced);
            standing.RemoveUnprotected(Plain);
            Assert.Empty(standing.UnprotectedCommands());
            Assert.Empty(standing.OpenProtections());
        }

        [Fact]
        public void Opened_HoldsALiveProtectionForItsReleasedEnd_WhenTheCommandEndedWhileItsStartWasPublishing()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            standing.Unprotected(Plain, GapKind.CaptureMissing, "over-bound");
            object start = standing.Publishing(Plain);

            UnprotectedCommand ending;
            FrameProtection open, held;
            standing.Locate(Plain, out ending, out open, out held);
            Assert.NotNull(ending);
            Assert.False(ending.Displaced);
            standing.RemoveUnprotected(Plain);
            Assert.True(standing.Opened(start, protection));
            standing.Published(start);

            Assert.Empty(standing.OpenProtections());
            Assert.Empty(standing.UnprotectedCommands());
            AssertSettledCourse(standing, protection);
            standing.Ended(protection, ProtectionEnd.Released, false);
            Assert.Empty(standing.Pending());
            Assert.Equal(0, standing.WindowsUnresolved);
            Assert.Equal(0, standing.WindowsAbandoned);
        }

        [Fact]
        public void Opened_PublishesNothing_WhenItsProtectionWasDisplacedAfterTheCommandEndedWhileItsStartWasPublishing()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            standing.Unprotected(Plain, GapKind.CaptureMissing, "over-bound");
            object start = standing.Publishing(Plain);

            UnprotectedCommand ending;
            FrameProtection open, held;
            standing.Locate(Plain, out ending, out open, out held);
            Assert.NotNull(ending);
            standing.RemoveUnprotected(Plain);
            Assert.True(standing.Displace(protection));
            standing.Opened(start, protection);
            standing.Published(start);

            Assert.Empty(standing.UnprotectedCommands());
            Assert.Empty(standing.OpenProtections());
            Assert.Empty(standing.Pending());
        }

        [Fact]
        public void Unprotected_CreatesNoStanding_WhenTheCommandEndedWhileADuplicateStartWasPublishing()
        {
            var standing = new CaptureStanding();
            standing.Unprotected(Plain, GapKind.CaptureMissing, "over-bound");
            object start = standing.Publishing(Plain);

            UnprotectedCommand ending;
            FrameProtection open, held;
            standing.Locate(Plain, out ending, out open, out held);
            Assert.NotNull(ending);
            standing.RemoveUnprotected(Plain);
            standing.Unprotected(Plain, GapKind.CaptureMissing, "over-bound");
            standing.Published(start);

            Assert.Empty(standing.UnprotectedCommands());
        }

        //◇ Left open, P would be decided by retirement for an already ended command.
        [Fact]
        public void Locate_SettlesALiveOpenProtection_WhenTheEndingFindsAnUnprotectedStandingBesideIt()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            standing.Unprotected(Plain, GapKind.CaptureMissing, "over-bound");
            object start = standing.Publishing(Plain);
            standing.Opened(start, protection);
            standing.Published(start);
            Assert.Same(protection, Assert.Single(standing.OpenProtections()));

            UnprotectedCommand ending;
            FrameProtection open, held;
            standing.Locate(Plain, out ending, out open, out held);

            Assert.Equal("over-bound", ending.Stage);
            Assert.Null(open);
            Assert.Same(protection, held);
            Assert.Empty(standing.OpenProtections());
            AssertSettledCourse(standing, protection);
        }

        //◇ Healthy neighbours of the settling case: the ending's own protection and other commands' Starts stay
        //◇  untouched.
        [Fact]
        public void Opened_LeavesTheEndingsOwnProtection_AndOtherCommands_WhenADuplicatePublishesAfterTheEndingsLocate()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            CommandReference other = Command("cmd-q", 9), third = Command("cmd-r", 10);
            var owned = new FrameProtection(2, other, At(3), TimeSpan.FromSeconds(90));
            object first = standing.Publishing(Plain), duplicate = standing.Publishing(Plain);
            object unrelated = standing.Publishing(other), refused = standing.Publishing(third);
            standing.Opened(first, protection);
            standing.Published(first);

            UnprotectedCommand ending;
            FrameProtection open, held;
            standing.Locate(Plain, out ending, out open, out held);
            Assert.Same(protection, open);
            standing.Opened(duplicate, protection);
            standing.Published(duplicate);
            standing.Opened(unrelated, owned);
            standing.Published(unrelated);
            standing.Unprotected(third, GapKind.CaptureMissing, "over-bound");
            standing.Published(refused);

            Assert.Equal(2, standing.OpenProtections().Length);
            Assert.Empty(standing.Pending());
            Assert.Equal("over-bound", Assert.Single(standing.UnprotectedCommands()).Stage);
            standing.Hold(new PendingBoundary(protection, Plain, At(5), 0, null, null, null, null, BoundaryDeliveryStage.End, ProtectionEnd.Released));
            Assert.Same(owned, Assert.Single(standing.OpenProtections()));
            Assert.Same(protection, Assert.Single(standing.Pending()));
        }

        private static void AssertSettledCourse(CaptureStanding standing, FrameProtection protection)
        {
            Assert.Same(protection, Assert.Single(standing.Pending()));
            PendingBoundary course;
            Assert.True(standing.TryClaim(protection, out course));
            Assert.Equal(BoundaryDeliveryStage.End, course.Stage);
            Assert.Equal(ProtectionEnd.Released, course.End);
            Assert.Null(course.Still);
            Assert.Null(course.Window);
            Assert.Null(course.Video);
            standing.Release(protection, course);
        }

        [Fact]
        public void Opened_DoesNotCreateADisplacedStanding_WhenTheEndingFoundNoStandingBeforeADelayedStartPublished()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            object delayed = standing.Publishing(Plain);
            Assert.True(standing.Displace(protection));
            object alreadyEnded = standing.Publishing(Plain);
            standing.Published(alreadyEnded);

            UnprotectedCommand ending;
            FrameProtection open, held;
            standing.Locate(Plain, out ending, out open, out held);
            Assert.Null(ending);
            Assert.Null(open);
            Assert.Null(held);
            standing.Opened(delayed, protection);
            standing.Published(delayed);

            Assert.Empty(standing.UnprotectedCommands());
            Assert.Empty(standing.OpenProtections());
            Assert.Empty(standing.Pending());
        }

        [Fact]
        public void Opened_DoesNotCreateADisplacedStanding_WhenTheEndingRemovedAnOverBoundStandingBeforeADelayedStartPublished()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            standing.Unprotected(Plain, GapKind.CaptureMissing, "over-bound");
            object delayed = standing.Publishing(Plain);
            Assert.True(standing.Displace(protection));

            UnprotectedCommand ending;
            FrameProtection open, held;
            standing.Locate(Plain, out ending, out open, out held);
            Assert.NotNull(ending);
            Assert.False(ending.Displaced);
            standing.RemoveUnprotected(Plain);
            standing.Opened(delayed, protection);
            standing.Published(delayed);

            Assert.Empty(standing.UnprotectedCommands());
            Assert.Empty(standing.OpenProtections());
            Assert.Empty(standing.Pending());
        }

        //◇ Reopened, the ended protection would be decided and counted again by retirement.
        [Fact]
        public void Opened_DoesNotReopenAnEndedProtection_WhenADuplicateStartPublishesAfterItsCourseEnded()
        {
            var standing = new CaptureStanding();
            FrameProtection protection = PlainProtection();
            object first = standing.Publishing(Plain), delayed = standing.Publishing(Plain);
            standing.Opened(first, protection);
            standing.Published(first);
            standing.Hold(new PendingBoundary(protection, Plain, At(5), 0, null, null, null, null, BoundaryDeliveryStage.End, ProtectionEnd.Released));
            standing.Ended(protection, ProtectionEnd.Released, false);

            standing.Opened(delayed, protection);
            standing.Published(delayed);

            Assert.Empty(standing.OpenProtections());
            Assert.Empty(standing.Pending());
            Assert.Empty(standing.UnprotectedCommands());
        }

        private static void AssertDisplacedOnly(CaptureStanding standing)
        {
            Assert.Empty(standing.OpenProtections());
            Assert.Empty(standing.Pending());
            UnprotectedCommand displaced = Assert.Single(standing.UnprotectedCommands());
            Assert.Equal(GapKind.CaptureMissing, displaced.Kind);
            Assert.Equal("displaced", displaced.Stage);
            Assert.True(displaced.Displaced);
        }
        [Fact]
        public void LatchCutoff_KeepsTheFirstCutoff_WhenLatchedAgain()
        {
            var standing = new CaptureStanding();

            Assert.True(standing.LatchCutoff(At(14)));
            Assert.False(standing.LatchCutoff(At(20)));

            Assert.True(standing.CutoffLatched);
            Assert.Equal(At(14).SourceTick, standing.Cutoff.SourceTick);
        }

        [Fact]
        public void TryEnterBoundary_RefusesStartAfterTheLatchAndEveryPhaseAfterClosure_WhileCountingAdmittedCalls()
        {
            var standing = new CaptureStanding();

            Assert.True(standing.TryEnterBoundary(BoundaryPhase.Start));
            standing.LatchCutoff(At(14));
            Assert.False(standing.TryEnterBoundary(BoundaryPhase.Start));
            Assert.True(standing.TryEnterBoundary(BoundaryPhase.EndFailed));
            standing.CloseEndingAdmission();
            Assert.False(standing.TryEnterBoundary(BoundaryPhase.EndSucceeded));
            Assert.False(standing.TryEnterBoundary(BoundaryPhase.NotPerformed));

            Assert.Equal(2, standing.BoundariesActing);
            standing.ExitBoundary();
            Assert.Equal(1, standing.BoundariesActing);
            standing.ExitBoundary();
            Assert.Equal(0, standing.BoundariesActing);
        }

        [Fact]
        public void TryBeginStep_RunsEachStepOnceAtATime_AndNoneAfterTheLatch()
        {
            var standing = new CaptureStanding();

            Assert.True(standing.TryBeginStep(CaptureStartSteps.Begun));
            Assert.False(standing.TryBeginStep(CaptureStartSteps.Begun));
            standing.EndStep(CaptureStartSteps.Begun, false);
            Assert.Equal(CaptureStartSteps.None, standing.Established);
            Assert.True(standing.TryBeginStep(CaptureStartSteps.Begun));
            standing.EndStep(CaptureStartSteps.Begun, true);
            Assert.Equal(CaptureStartSteps.Begun, standing.Established);
            Assert.False(standing.TryBeginStep(CaptureStartSteps.Begun));

            standing.LatchCutoff(At(14));

            Assert.False(standing.TryBeginStep(CaptureStartSteps.SeriesStarted));
            Assert.Equal(CaptureStartSteps.Begun, standing.Established);
        }

        [Fact]
        public void HoldExecutionCut_KeepsTheFirstCut_WhenARetryCarriesAnother()
        {
            var standing = new CaptureStanding();
            var first = new MonotonicCut(100, TimeSpan.FromMinutes(10));

            Assert.True(standing.HoldExecutionCut(first));
            Assert.False(standing.HoldExecutionCut(new MonotonicCut(900, TimeSpan.FromMinutes(1))));

            Assert.Equal(first.EntryTimestamp, standing.ExecutionCut.EntryTimestamp);
            Assert.Equal(first.Bound, standing.ExecutionCut.Bound);
        }

        [Fact]
        public void Unprotected_KeepsTheFirstStanding_UntilRemovedAfterItsGap()
        {
            var standing = new CaptureStanding();
            CommandReference command = Command("cmd-1", 1);
            standing.Unprotected(command, GapKind.CaptureMissing, "over-bound");
            standing.Unprotected(new CommandReference(ExecutionId.ToUpperInvariant(), "cmd-1", 1), GapKind.Degraded, "protection-refused");

            UnprotectedCommand peeked = standing.PeekUnprotected(command);
            Assert.Equal(GapKind.CaptureMissing, peeked.Kind);
            Assert.Equal("over-bound", peeked.Stage);
            Assert.Single(standing.UnprotectedCommands());
            standing.RemoveUnprotected(command);
            Assert.Null(standing.PeekUnprotected(command));
            Assert.Empty(standing.UnprotectedCommands());
        }

        //◆ The concurrent displacement Locate closes cannot be scheduled at unit level (the handles are
        //◆  buffer-issued).
        [Fact]
        public void Locate_AnswersTheUnprotectedStanding_AndNothingForAnUnknownCommand()
        {
            var standing = new CaptureStanding();
            CommandReference command = Command("cmd-9", 9);
            standing.Unprotected(command, GapKind.CaptureMissing, "displaced");

            UnprotectedCommand unprotected;
            FrameProtection open, held;
            standing.Locate(command, out unprotected, out open, out held);
            Assert.Equal("displaced", unprotected.Stage);
            Assert.Null(open);
            Assert.Null(held);

            standing.Locate(Command("cmd-10", 10), out unprotected, out open, out held);
            Assert.Null(unprotected);
            Assert.Null(open);
            Assert.Null(held);
        }

        [Fact]
        public void Counted_CountsWindowsByTheirEnd_AndNeverAReleaseOrAWindowlessAbandon()
        {
            var standing = new CaptureStanding();

            standing.Counted(ProtectionEnd.Transferred, true);
            standing.Counted(ProtectionEnd.Abandoned, true);
            standing.Counted(ProtectionEnd.Abandoned, false);
            standing.Counted(ProtectionEnd.Unresolved, false);
            standing.Counted(ProtectionEnd.Unresolved, true);
            standing.Counted(ProtectionEnd.Released, true);

            Assert.Equal(1, standing.WindowsTransferred);
            Assert.Equal(1, standing.WindowsAbandoned);
            Assert.Equal(2, standing.WindowsUnresolved);
        }

        [Fact]
        public void Priority_TakesTheStrongestApplicableUse_AndCountsStillsOnlyForVerification()
        {
            PolicyTerms terms = Terms(
                Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional, TriggerClass.BlockingFailure),
                Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, null));

            Assert.Equal(EvidenceRequirement.Optional, FrameUses.Priority(terms, false));
            Assert.Equal(EvidenceRequirement.Required, FrameUses.Priority(terms, true));
            Assert.Null(FrameUses.Priority(Terms(Obligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null)), true));
        }

        [Fact]
        public void Still_SelectsTheClassThenThePerRunObligation_OnlyForAnEndedVerificationLine()
        {
            EvidenceObligation perRun = Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null);
            EvidenceObligation blocking = Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            PolicyTerms terms = Terms(perRun, blocking);

            Assert.Same(blocking, FrameUses.Still(terms, true, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure));
            Assert.Same(perRun, FrameUses.Still(terms, true, BoundaryPhase.EndFailed, TriggerClass.ExecutionTimeout));
            Assert.Same(perRun, FrameUses.Still(terms, true, BoundaryPhase.EndSucceeded, null));
            Assert.Null(FrameUses.Still(Terms(blocking), true, BoundaryPhase.EndSucceeded, null));
            Assert.Null(FrameUses.Still(terms, false, BoundaryPhase.EndFailed, TriggerClass.BlockingFailure));
            Assert.Null(FrameUses.Still(terms, true, BoundaryPhase.NotPerformed, null));
            Assert.Null(FrameUses.Still(terms, true, BoundaryPhase.Start, null));
        }

        [Fact]
        public void VideoSamplesAndMedia_FollowOnlyTheFrozenObligations()
        {
            EvidenceObligation timeout = Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout);
            PolicyTerms terms = Terms(timeout, Obligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Optional, null));

            Assert.Same(timeout, FrameUses.Video(terms, TriggerClass.ExecutionTimeout));
            Assert.Null(FrameUses.Video(terms, TriggerClass.BlockingFailure));
            Assert.Null(FrameUses.Video(terms, null));
            Assert.Equal(EvidenceRequirement.Optional, FrameUses.Samples(terms));
            Assert.Equal(EvidenceRequirement.Required, FrameUses.Samples(Terms(timeout)));
            Assert.True(FrameUses.Media(terms));
            Assert.False(FrameUses.Media(Terms(Obligation(EvidenceSourceKind.BrowserDiagnostics, EvidenceRequirement.Optional, null))));
        }

        //◇ the shared TriggerFact convention, recomputed here from its declaration: ValueDigest.Of([the
        //◇  execution id with ASCII letters lowered, "trigger", source kind name, source id]); a terminal basis uses
        //◇  its BasisKind's name.
        [Fact]
        public void TriggerId_FollowsTheSharedConvention_IgnoringExecutionIdCase()
        {
            string expected = ValueDigest.Of(ImmutableArray.Create("exec-life-1", "trigger", "Lifecycle", "deadline-1"));

            Assert.Equal(expected, CaptureRecords.TriggerId(ExecutionId, BasisKind.Lifecycle, "deadline-1"));
            Assert.Equal(expected, CaptureRecords.TriggerId(ExecutionId.ToUpperInvariant(), BasisKind.Lifecycle, "deadline-1"));
            Assert.NotEqual(expected, CaptureRecords.TriggerId(ExecutionId, BasisKind.Command, "deadline-1"));
        }

        [Fact]
        public void UseGap_KeepsOneIdPerUse_WhateverItsKind()
        {
            EvidenceObligation blocking = Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure);
            EvidenceObligation timeout = Obligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout);
            CommandReference command = Command("cmd-2", 2);

            EvidenceGap missing = CaptureRecords.UseGap(ExecutionId, blocking, command, GapKind.CaptureMissing, "over-bound", null, At(5));
            EvidenceGap refused = CaptureRecords.UseGap(ExecutionId, blocking, command, GapKind.CandidateRefused, "window-refused", At(1), At(5));

            Assert.Equal(missing.GapId, refused.GapId);
            Assert.NotEqual(missing.GapId, CaptureRecords.UseGap(ExecutionId, timeout, command, GapKind.CaptureMissing, "over-bound", null, At(5)).GapId);
            Assert.Equal(EvidenceRequirement.Required, missing.Requirement);
            Assert.Same(blocking, missing.Obligation);
        }

        [Fact]
        public void FrameLossGaps_AddOneCanonicalGapPerObservedGroup_AndNoneForAnEmptySummary()
        {
            var producer = new ProducerRef(ExecutionId, "capture", EvidenceSourceKind.BrowserFrames, 3);
            var empty = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.None, 0, true, 0, 0, 0, true, null, null, null, null, 0);
            var cutoff = new FrameLoss(FrameLossStage.Ingress, FrameLossGroup.Cutoff, FrameLossReason.UnorderedCutoff, 2, true, 2, 0, 1, false, At(14.5), At(14.5), At(15), At(16), 0);

            ImmutableArray<EvidenceGap> gaps = CaptureRecords.FrameLossGaps(producer, ImmutableArray.Create(empty, cutoff), ImmutableArray<FrameLoss>.Empty);

            EvidenceGap gap = Assert.Single(gaps);
            Assert.Equal(ValueDigest.Of(ImmutableArray.Create(ExecutionId, "capture", "BrowserFrames", "3", "frame-loss", "Ingress", "Cutoff")), gap.GapId);
            Assert.Equal(GapKind.Degraded, gap.Kind);
            Assert.Equal(EvidenceRequirement.Optional, gap.Requirement);
            Assert.Equal(EvidenceSourceKind.BrowserFrames, gap.Obligation.Source);
            Assert.False(gap.From.SourceKnown);
            Assert.Equal(At(15).ReceiptTick, gap.From.ReceiptTick);
            Assert.Equal(At(16).ReceiptTick, gap.To.ReceiptTick);
        }
    }
}
