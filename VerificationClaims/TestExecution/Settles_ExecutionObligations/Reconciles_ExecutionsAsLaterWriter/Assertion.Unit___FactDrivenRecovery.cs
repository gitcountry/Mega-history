//◆ Proves the later writer's course custody and open standings; declares the owed recovery decisions.
//◆ Best-known arts: idempotency testing; deterministic fault injection; narrow collaboration.
//◇ Minimal sufficiency: One accepted-fact fold replaces catalog, census, projection and grant adapters.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    //◆ Proof scope: course taking, retention, the course's own open standing and Retire's observed closes, over
    //◆ a controlled record course. A scripted answer is no native exclusion and no released handle, so the real
    //◆ later-writer custody stays a real-Record claim elsewhere. Classification onwards is owed and throws.
    public sealed class FactDrivenRecoveryTest
    {
        //◆ Crash after windows/closure and before job append; recovery derives the same JobIds through the
        //◆ actual pure port.
        [Fact]
        public void ReconcileExecution_RebuildsClosedJobsWithTheSameWindowUnionRule()
        { throw new System.NotImplementedException(); }

        //◆ The dead attempt remains verbatim; successor status follows actual writer/exclusion lifetime.
        [Fact]
        public void ReconcileExecution_PreservesOriginalFailedAttemptWithoutForgedDeferral()
        { throw new System.NotImplementedException(); }

        //◆ Resource/unknown failure remains Pending; only established corruption or unsupported promised
        //◆ profile is irrecoverable.
        [Fact]
        public void ReconcileExecution_SeparatesNativeScarcityFromDefiniteCorruption()
        { throw new System.NotImplementedException(); }

        //◆ Count actual source read-port work; no per-frame genesis scan or whole-history payload
        //◆ materialization.
        [Fact]
        public void ReconcileExecution_UsesOneFactFoldAndBoundedSelectedPayloadReads()
        { throw new System.NotImplementedException(); }

        //◆ Same identity/value converges; changed job/output/source conflicts and cannot replace accepted
        //◆ meaning.
        [Fact]
        public void ReconcileExecution_RetriesExactAcceptedFactsAcrossLostReplies()
        { throw new System.NotImplementedException(); }

        //◆ Crash across verify/commit/delete; failed deletion stays owed and retained stills/shared consumers
        //◆ remain intact.
        [Fact]
        public void ReconcileExecution_RecordsVerifiedArtifactBeforeObservedInputAbsence()
        { throw new System.NotImplementedException(); }

        //◆ Use the shared pure Review assessment, then exact stable source pair; no Finalized prerequisite for
        //◆ its own input.
        [Fact]
        public void ReconcileExecution_ComputesCompletenessBeforeFinalizedWithoutCycle()
        { throw new System.NotImplementedException(); }

        //◆ Release removes genuine holdings; discovered history or finished jobs cannot grow a retained-work
        //◆ registry.
        [Fact]
        public void ReadRetainedBindings_ListsOnlyActualUnclosedNativeCourses()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            Assert.Empty(recovery.ReadRetainedBindings());
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            //◆ Exactly the taken courses, once each: an exact retry takes no second course and grows no list.
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(2, offers.Created.Count);
            //◆ A confirmed Close is the only thing that shortens it.
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Retire observes each actual course Close; a lapsed wait or cancellation cannot clear held native custody.
        //◆ The returned ReconcileAnswer discloses unfinished ownership while an independently healthy course can close.
        [Fact]
        public void Retire_DisclosesEveryUnclosedCourseWithoutClearingTimedOutNativeCustody()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Reached(recovery, Request(Binding("exec-02", "activation-01")));
            ScriptedCourse held = offers.Created[0];
            ScriptedCourse healthy = offers.Created[1];
            held.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            ReconcileAnswer disclosed = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, disclosed.Status);
            Assert.True(disclosed.NativeCustodyOwed);
            Assert.Equal(new[] { ReconcilePending.NativeCustodyOwed }, disclosed.Pending);
            //◆ The independently healthy course closed in the same pass; only the held one stays retained.
            Assert.Equal(1, healthy.Closes);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            //◆ A lapsed cut and a withdrawn caller still attempt the close and still cannot clear the custody.
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Lapsed, CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), withdrawn.Token).Status);
            }
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            //◆ Once that owner's own Close actually observes both streams closed, custody clears.
            held.ScriptClose(ScriptedCourse.BothClosed());
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◇ The unfinished branch, not a product answer: classification is owed, so the call throws instead of
        //◇ returning a status a caller could read as a settled or pending recovery. The case pins that the
        //◇ course was still taken and opened first, and that Retire therefore closes exactly what it opened.
        [Fact]
        public void ReconcileExecution_TakesAndOpensItsCourse_ThenThrowsTheUnfinishedClassificationBranch()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            Assert.Throws<NotImplementedException>(
                () => { recovery.ReconcileExecution(Request(binding), CancellationToken.None); });
            ScriptedCourse course = Assert.Single(offers.Created);
            Assert.Equal(1, course.Opens);
            Assert.Equal(RecordOpenPurpose.Recovery, course.OpenedPurpose);
            Assert.Same(binding, course.OpenedBinding);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(1, course.Closes);
        }

        //◆ The course's own refusal to open is this operation's answer of the same name, and the course it
        //◆  already retained stays retained and disclosed so Retire still closes it.
        [Fact]
        public void ReconcileExecution_ReportsTheCoursesOwnOpenStanding_AndKeepsTheRetainedCustody()
        {
            var refusals = new[]
            {
                RecordOpenStatus.Busy, RecordOpenStatus.Refused, RecordOpenStatus.Unavailable,
                RecordOpenStatus.Expired, RecordOpenStatus.Cancelled,
            };
            var expected = new[]
            {
                ReconcileStatus.Busy, ReconcileStatus.Refused, ReconcileStatus.Unavailable,
                ReconcileStatus.Expired, ReconcileStatus.Cancelled,
            };
            for (int i = 0; i < refusals.Length; i++)
            {
                var offers = new RecordCourseOffers();
                var custody = new RecoveryCustody();
                offers.ScriptOpen(ScriptedCourse.Unopened(refusals[i], RecordFault.Busy));
                IRecovery recovery = Recovery(offers, custody);
                ReconcileAnswer answer = recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), CancellationToken.None);
                Assert.True(answer.Status == expected[i],
                    "open " + refusals[i] + " answered " + answer.Status);
                Assert.True(answer.NativeCustodyOwed, "open " + refusals[i] + " hid its retained custody");
                Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            }
        }

        //◆ A request this component refuses takes no course at all, so nothing is retained and nothing opened.
        [Fact]
        public void ReconcileExecution_RefusesAForeignOrIncompleteRequest_AndTakesNoCourse()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            var refused = new[]
            {
                recovery.ReconcileExecution(null, CancellationToken.None),
                recovery.ReconcileExecution(new ReconcileRequest(null, Healthy()), CancellationToken.None),
                recovery.ReconcileExecution(Request(new ExecutionBinding(null, "exec-01", "activation-01")), CancellationToken.None),
                recovery.ReconcileExecution(Request(Binding("", "activation-01")), CancellationToken.None),
                recovery.ReconcileExecution(Request(new ExecutionBinding(new StorageRoot("C:\\other-root"), "exec-01", "activation-01")), CancellationToken.None),
            };
            for (int i = 0; i < refused.Length; i++)
            {
                Assert.True(refused[i].Status == ReconcileStatus.Refused,
                    "refusal " + i + " answered " + refused[i].Status);
                Assert.False(refused[i].NativeCustodyOwed, "refusal " + i + " claimed custody it never took");
            }
            //◆ An ended cut is reported as itself and still takes no course.
            Assert.Equal(ReconcileStatus.Expired, recovery.ReconcileExecution(
                new ReconcileRequest(Binding("exec-01", "activation-01"), Lapsed), CancellationToken.None).Status);
            using (var withdrawn = new CancellationTokenSource())
            {
                withdrawn.Cancel();
                Assert.Equal(ReconcileStatus.Cancelled, recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), withdrawn.Token).Status);
            }
            Assert.Empty(offers.Created);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ One execution's held open never gates another's: the second execution takes and opens its own course
        //◆  while the first course's Open has not returned.
        //◇ The first Open is held inside the subject's own call, on this thread, by a scripted course that
        //◇  re-enters the subject before answering. A held call that the subject could only serve by releasing a
        //◇  process-wide gate would deadlock or refuse here instead of answering.
        [Fact]
        public void ReconcileExecution_LetsAnIndependentExecutionTakeAndOpenItsCourse_UnderAHeldOpen()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            ReconcileAnswer inner = null;
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            var reentrant = new ReentrantOpenCourse(() =>
            {
                inner = recovery.ReconcileExecution(Request(Binding("exec-02", "activation-01")),
                    CancellationToken.None);
            });
            custody.Retain(Binding("exec-01", "activation-01"), reentrant, reentrant, reentrant);
            Assert.Equal(ReconcileStatus.Busy, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Equal(1, reentrant.Opens);
            Assert.NotNull(inner);
            Assert.Equal(ReconcileStatus.Busy, inner.Status);
            Assert.True(inner.NativeCustodyOwed);
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
        }

        //◆ The canonical course is read back from custody after Retain, because Retain is void and the first
        //◆  caller for an execution wins. An exact retry reuses that one course; a foreign activation of the
        //◆  same execution takes none and is told the execution is Busy.
        [Fact]
        public void ReconcileExecution_ReusesTheCanonicalCourse_AndRefusesAForeignActivationOfTheSameExecution()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            IRecovery recovery = Recovery(offers, custody);
            offers.ScriptOpen(ScriptedCourse.Unopened(RecordOpenStatus.Busy, RecordFault.Busy));
            Assert.Equal(ReconcileStatus.Busy, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Equal(ReconcileStatus.Busy, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            ScriptedCourse canonical = Assert.Single(offers.Created);
            Assert.Equal(2, canonical.Opens);
            ReconcileAnswer foreign = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-02")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, foreign.Status);
            Assert.True(foreign.NativeCustodyOwed);
            //◆ The foreign activation's constructed course was never retained and never opened.
            Assert.Equal(2, offers.Created.Count);
            Assert.Equal(0, offers.Created[1].Opens);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
        }

        //◆ A factory that hands back no usable course leaves nothing retained and is reported Unavailable.
        [Fact]
        public void ReconcileExecution_AnswersUnavailable_WhenNoUsableCourseIsConstructed()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            offers.ScriptNoCourse();
            IRecovery recovery = Recovery(offers, custody);
            ReconcileAnswer answer = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            Assert.False(answer.NativeCustodyOwed);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ One forward fold over the accepted evidence prefix forms exactly the closed capture's jobs through
        //◆  the received union and appends each once, before the remaining recovery stages stay owed.
        //◆ This proves rebuilt durable jobs only. It is not a settled Reconcile: the call still throws its owed
        //◆  remaining-recovery branch, and the course stays retained.
        [Fact]
        public void ReconcileExecution_RebuildsEachClosedCaptureJobOnce_FromOneForwardEvidenceFold()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"), WindowRow(2, "window-b"),
                CaptureClosedRow(3, ImmutableArray.Create(new[] { "window-a", "window-b" }))),
                RecordReadStatus.End);
            union.ScriptJobs(Jobs("job-1", "job-2"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            ScriptedCourse course = Assert.Single(offers.Created);
            //◆ Exactly the closed capture's own windows reached the received union, which merged once.
            Assert.Equal(1, union.Merges);
            Assert.Equal(new[] { "window-a", "window-b" }, WindowIds(union.Merged));
            Assert.Equal(new[] { "job-1", "job-2" }, course.DefinedJobs);
            //◆ One cursor, one forward walk, and its close observed before any job was appended.
            ScriptedEvidenceCursor cursor = Assert.Single(read.Opened);
            Assert.Equal(1, cursor.Closes);
            //◆ The cursor was released, so only the course itself still holds custody.
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◇ An exact retry must converge on the same durable jobs: a job the accepted prefix already holds is
        //◇ never appended a second time, and the record's own Existing answer counts as committed.
        [Fact]
        public void ReconcileExecution_AppendsOnlyTheJobsItsAcceptedPrefixDoesNotAlreadyHold()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" })), JobRow(3, "job-1")),
                RecordReadStatus.End);
            union.ScriptJobs(Jobs("job-1", "job-2"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            Assert.Equal(new[] { "job-2" }, Assert.Single(offers.Created).DefinedJobs);
            //◆ A record answering Existing for an exact repeat is accepted, not treated as a rejection.
            offers.Created[0].ScriptWrite(new FactWriteAnswer(FactWriteStatus.Existing, RecordFault.None, null));
            Reached(recovery, Request(binding));
            Assert.Equal(new[] { "job-2", "job-2" }, offers.Created[0].DefinedJobs);
        }

        //◆ Zero windows, an unclosed capture, a capture naming a window this fold never read, and an
        //◆  unestablished union each form no job at all. None of them is an empty healthy completed job set.
        [Fact]
        public void ReconcileExecution_FormsNoJob_ForZeroUnclosedPartialOrUnestablishedCapture()
        {
            ImmutableArray<string> named = ImmutableArray.Create(new[] { "window-a" });
            for (int arrangement = 0; arrangement < 4; arrangement++)
            {
                var offers = new RecordCourseOffers();
                var custody = new RecoveryCustody();
                var read = new ScriptedRecordRead();
                var union = new ScriptedWindowUnion();
                ExecutionBinding binding = Binding("exec-01", "activation-01");
                if (arrangement == 0)
                    read.ScriptRows(Rows(CaptureClosedRow(1, ImmutableArray<string>.Empty)),
                        RecordReadStatus.End);
                else if (arrangement == 1)
                    read.ScriptRows(Rows(WindowRow(1, "window-a")), RecordReadStatus.End);
                else if (arrangement == 2)
                    read.ScriptRows(Rows(CaptureClosedRow(1, named)), RecordReadStatus.End);
                else
                    read.ScriptRows(Rows(WindowRow(1, "window-a"), CaptureClosedRow(2, named)),
                        RecordReadStatus.End);
                //◆ A genuinely empty closed set merges to an empty job set, and an unestablished union stays
                //◆  unestablished; neither becomes a healthy completed job.
                if (arrangement == 0) union.ScriptJobs(Jobs());
                else if (arrangement == 3) union.ScriptJobs(default(ImmutableArray<VideoJob>));
                else union.ScriptJobs(Jobs("job-1"));
                IRecovery recovery = Recovery(offers, custody, read, union);
                Reached(recovery, Request(binding));
                Assert.True(offers.Created[0].DefinedJobs.Count == 0,
                    "arrangement " + arrangement + " appended " + offers.Created[0].DefinedJobs.Count + " job(s)");
            }
        }

        //◆ A read standing other than the accepted end is answered as itself and forms no job, and its cursor is
        //◆  still closed and released.
        [Fact]
        public void ReconcileExecution_AnswersTheReadsOwnStanding_WhenTheFoldCannotReachTheAcceptedEnd()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a")), RecordReadStatus.Incomplete);
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            ReconcileAnswer answer = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            Assert.True(answer.NativeCustodyOwed);
            Assert.Equal(0, union.Merges);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            Assert.Equal(1, Assert.Single(read.Opened).Closes);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ A cursor whose own close is not observed Retired keeps its course retained however the streams
        //◆  answered, refuses a competing read of that same course, and clears only on an actual later Retired.
        //◇ A scripted Owed close is a controlled cursor, not an operating-system stall: this discriminates what
        //◇ this custody does with an unobserved close, never that a native close can hang.
        [Fact]
        public void ReconcileExecution_KeepsAnUnreturnedCursorRetained_WhileAnotherBindingStillProgresses()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            read.ScriptClose(ScriptedEvidenceCursor.Unreturned(RecordFault.Busy));
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            ScriptedEvidenceCursor cursor = Assert.Single(read.Opened);
            //◆ A competing read of this same course is refused honestly while that cursor is owed.
            Assert.Equal(ReconcileStatus.Busy,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Equal(1, read.Opened.Count);
            //◆ An independent execution still takes, folds and finishes its own course beside the owed cursor.
            read.ScriptClose(ScriptedEvidenceCursor.Retired());
            ExecutionBinding other = Binding("exec-02", "activation-01");
            Reached(recovery, Request(other));
            Assert.Equal(new[] { "job-1" }, offers.Created[1].DefinedJobs);
            Assert.Equal(new[] { "exec-01", "exec-02" }, Executions(recovery.ReadRetainedBindings()));
            //◆ The streams closing does not discard the owned cursor: exec-01 stays retained.
            ReconcileAnswer disclosed = recovery.Retire(Healthy(), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, disclosed.Status);
            Assert.True(disclosed.NativeCustodyOwed);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            //◆ Only an actually observed Retired close of that exact cursor releases it.
            cursor.NextClose = ScriptedEvidenceCursor.Retired();
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ An open that hands back no cursor leaves no reservation behind, so the same course can be folded
        //◆  again rather than being wedged by a read that never existed.
        [Fact]
        public void ReconcileExecution_LeavesNoReservation_WhenTheEvidenceOpenHandsBackNoCursor()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            //◆ The evidence prefix is established, so the fold does reach the open that hands nothing back.
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            read.ScriptOpen(RecordReadStatus.Unavailable, true);
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            ReconcileAnswer answer = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            Assert.True(answer.NativeCustodyOwed);
            Assert.Empty(read.Opened);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            //◆ The pass was released, so a healthy retry of the same course folds and forms its jobs.
            read.ScriptOpen(RecordReadStatus.Read, false);
            Reached(recovery, Request(binding));
            Assert.Equal(new[] { "job-1" }, offers.Created[0].DefinedJobs);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ Retirement admits no further recovery pass, so a later pass of a still-retained course opens nothing
        //◆  native at all: no second course open, no source read and no cursor.
        //◇ Admission is checked before the native open, not merely before the cursor, because the course open
        //◇ is itself native work that retirement must already have shut out.
        [Fact]
        public void ReconcileExecution_StartsNoNativeWork_OnceRetirementClosedAdmission()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            //◆ Its streams stay held, so this course remains retained across retirement and a later pass can
            //◆  actually reach it.
            offers.ScriptClose(ScriptedCourse.StillHeld(RecordFault.Busy));
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            ScriptedCourse course = Assert.Single(offers.Created);
            int opensBefore = course.Opens;
            int sourceReadsBefore = read.SourceReads;
            Assert.Equal(ReconcileStatus.Pending, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            //◆ Even with evidence now established, nothing native is started after shutdown.
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            ReconcileAnswer afterShutdown = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, afterShutdown.Status);
            Assert.Equal(opensBefore, course.Opens);
            Assert.Equal(sourceReadsBefore, read.SourceReads);
            Assert.Empty(read.Opened);
            Assert.Equal(0, course.DefinedJobs.Count);
        }

        //◆ The record refuses a second open of a course it already opened, so a repeated pass of the same
        //◆  course resumes the open it accepted once instead of asking for another.
        //◇ This is the real-box rule: ExecutionFactRecord.Acquire answers Refused/Invalid while its own state
        //◇ says Opened, so a per-pass open would make every retry fail against a real record.
        [Fact]
        public void ReconcileExecution_OpensItsCourseOnce_AndResumesThatAcceptedOpenOnEveryLaterPass()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            Reached(recovery, Request(binding));
            Reached(recovery, Request(binding));
            ScriptedCourse course = Assert.Single(offers.Created);
            //◆ One accepted open for three passes, and one course throughout.
            Assert.Equal(1, course.Opens);
            //◆ Each pass discovered the prefix pair freshly, so an earlier pass's own appends are visible.
            Assert.Equal(3, read.SourceReads);
            Assert.Equal(3, read.Opened.Count);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ The real open always answers a null evidence prefix, so the pair is discovered from the record's own
        //◆  source read. An established read with no evidence prefix is lazy absence and forms no job; a source
        //◆  read that is not Read is answered as itself.
        [Fact]
        public void ReconcileExecution_DiscoversThePrefixPairFromTheSourceRead_NotFromTheOpenAnswer()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            //◆ Lazy absence: the pair is established and holds no evidence yet, so nothing is folded or formed.
            Reached(recovery, Request(binding));
            Assert.Equal(1, read.SourceReads);
            Assert.Empty(read.Opened);
            Assert.Equal(0, union.Merges);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            //◆ A damaged pair is answered as itself and still forms nothing.
            read.ScriptSources(new SourceRead(RecordReadStatus.Incomplete, RecordFault.IncompleteTail, null, null,
                null, null));
            ReconcileAnswer damaged = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, damaged.Status);
            Assert.True(damaged.NativeCustodyOwed);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            //◆ A pair bound to another execution is refused rather than folded.
            read.ScriptSources(new SourceRead(RecordReadStatus.Read, RecordFault.None,
                ScriptedCourse.PrefixFor(Binding("exec-99", "activation-01"), RecordStream.Commands), null,
                null, null));
            Assert.Equal(ReconcileStatus.Refused,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Equal(0, offers.Created[0].DefinedJobs.Count);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ A cursor this course still owes a close for refuses the next pass before any native work, so no second
        //◆  cursor is ever opened on it and the owed one stays the only one.
        //◇ The earlier guard read the pass flag alone, so a later pass passed admission, opened a second real
        //◇ cursor, could not be given it, and answered Unavailable after orphan-closing it. The refusal has to
        //◇ come before that open, which is what this case discriminates.
        [Fact]
        public void ReconcileExecution_OpensNoSecondCursor_WhileTheFirstOnesCloseIsStillOwed()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            read.ScriptRows(Rows(WindowRow(1, "window-a"),
                CaptureClosedRow(2, ImmutableArray.Create(new[] { "window-a" }))), RecordReadStatus.End);
            read.ScriptClose(ScriptedEvidenceCursor.Unreturned(RecordFault.Busy));
            union.ScriptJobs(Jobs("job-1"));
            IRecovery recovery = Recovery(offers, custody, read, union);
            Reached(recovery, Request(binding));
            ScriptedEvidenceCursor owed = Assert.Single(read.Opened);
            int sourceReadsAfterFirst = read.SourceReads;
            //◆ Busy, not Unavailable: the refusal happens before the open, so nothing native was started.
            ReconcileAnswer second = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, second.Status);
            Assert.True(second.NativeCustodyOwed);
            Assert.Equal(1, read.Opened.Count);
            Assert.Equal(sourceReadsAfterFirst, read.SourceReads);
            Assert.Equal(1, owed.Closes);
            //◆ The owed cursor is preserved exactly, and only its own observed Retired close releases it.
            Assert.Equal(new[] { "exec-01" }, Executions(recovery.ReadRetainedBindings()));
            owed.NextClose = ScriptedEvidenceCursor.Retired();
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            Assert.Empty(recovery.ReadRetainedBindings());
        }

        //◆ Retirement closed admission, so a never-seen execution gains no custody at all: the course its pass
        //◆  constructed is not retained and never appears as unclosed native work.
        //◇ Retain itself refuses inside the same gate as the add, so a retirement running beside a late caller
        //◇ cannot leave one newly held course behind it.
        [Fact]
        public void ReconcileExecution_RetainsNoNewCourse_ForAnUnseenExecutionAfterRetirement()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var union = new ScriptedWindowUnion();
            IRecovery recovery = Recovery(offers, custody, read, union);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
            ReconcileAnswer late = recovery.ReconcileExecution(
                Request(Binding("exec-99", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Busy, late.Status);
            Assert.Empty(recovery.ReadRetainedBindings());
            //◆ Nothing native was started for it: no course open, no source read, no cursor.
            Assert.Equal(0, offers.Created[0].Opens);
            Assert.Equal(0, read.SourceReads);
            Assert.Empty(read.Opened);
            //◆ A later retirement still answers Settled: the late caller left nothing behind to retire.
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ An accepted terminal already stands in this execution's own accepted prefix, so the fold proposes
        //◆  nothing over it and appends no lifecycle of its own: the recorded outcome is preserved verbatim.
        [Fact]
        public void ReconcileExecution_PreservesAnAcceptedTerminalAndProposesNothingOverIt()
        {
            var offers = new RecordCourseOffers();
            var custody = new RecoveryCustody();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", null, Latched("term-1"))), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, custody, read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Empty(outcomes.Proposed);
            Assert.Empty(offers.Created[0].RecoveredCauses);
            //◆ The commands cursor this pass opened is its own, and its close was observed inside that pass.
            Assert.Equal(1, Assert.Single(read.OpenedCommands).Closes);
            Assert.Equal(ReconcileStatus.Settled, recovery.Retire(Healthy(), CancellationToken.None).Status);
        }

        //◆ A cause that positively names a command selects that EXACT reference's latest accepted revision and
        //◆  that command's own succeeded session end; the admitted frontier is still disclosed as the sequence
        //◆  admitted through, and no nearest or newest command is substituted for the named one.
        [Fact]
        public void ReconcileExecution_SelectsTheExactCommandItsCauseNamesWithThatCommandsOwnSessionEnd()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                CommandRow(2, Accepted("admission-2", 2, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded)),
                CommandRow(3, Accepted("admission-3", 3, CommandStage.Completed, CommandIntent.EndSession,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded)),
                LifecycleRow(4, "cause-1", Reference("admission-1", 1), null)), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            OutcomeFacts facts = Assert.Single(outcomes.Proposed);
            Assert.Equal("admission-1", facts.PriorCommand.Command.AdmissionId);
            Assert.Equal("admission-3", facts.SessionEndCommand.Command.AdmissionId);
            Assert.Equal(3L, facts.AdmittedThroughSequence);
            //◆ No terminal stands yet, and this pass states that rather than carrying one it did not read.
            Assert.Null(facts.AcceptedTerminal);
            //◆ The cause this record actually holds is appended exactly once.
            Assert.Equal(new[] { "cause-1" }, offers.Created[0].RecoveredCauses);
        }

        //◆ A fully read prefix that does not hold the command its own cause names leaves that cause genuinely
        //◆  unestablished: nothing is proposed, nothing is appended, and the custody stays disclosed.
        [Fact]
        public void ReconcileExecution_LeavesACauseUnestablished_WhenItsOwnPrefixDoesNotHoldTheNamedCommand()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded)),
                LifecycleRow(2, "cause-1", Reference("admission-9", 9), null)), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            ReconcileAnswer answer = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Unavailable, answer.Status);
            Assert.True(answer.NativeCustodyOwed);
            Assert.Empty(outcomes.Proposed);
            Assert.Empty(offers.Created[0].RecoveredCauses);
        }

        //◆ With no recorded cause the final admitted command is the frontier, answered as its own latest accepted
        //◆  state, and no lifecycle is appended because this pass holds no cause of its own.
        [Fact]
        public void ReconcileExecution_SelectsTheFinalAdmittedCommand_WithoutARecordedCause()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded)),
                CommandRow(2, Accepted("admission-2", 2, CommandStage.Completed, CommandIntent.EndSession,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded))), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            OutcomeFacts facts = Assert.Single(outcomes.Proposed);
            Assert.Equal("admission-2", facts.PriorCommand.Command.AdmissionId);
            Assert.Equal(2L, facts.AdmittedThroughSequence);
            Assert.Empty(offers.Created[0].RecoveredCauses);
        }

        //◆ Successive revisions of one command are folded against that same command's own previous state, so one
        //◆  command's history never counts against another's and the later revision is the state carried.
        [Fact]
        public void ReconcileExecution_FoldsEachRevisionAgainstItsOwnCommandsPreviousState()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Admitted, CommandIntent.EnterText,
                    Session("session-1", 1), null)),
                CommandRow(2, Accepted("admission-2", 2, CommandStage.Admitted, CommandIntent.EnterText,
                    Session("session-1", 1), null)),
                CommandRow(3, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Succeeded))), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            Assert.Equal(3, outcomes.FoldedAccepted.Count);
            //◆ Each command's first revision has no previous state, and the third step's previous state is the
            //◆  first command's own earlier revision, never the command folded just before it.
            Assert.Null(outcomes.FoldedPrevious[0]);
            Assert.Null(outcomes.FoldedPrevious[1]);
            Assert.Equal("admission-1", outcomes.FoldedPrevious[2].Command.AdmissionId);
            Assert.Equal(CommandStage.Admitted, outcomes.FoldedPrevious[2].Stage);
            Assert.Equal(CommandStage.Completed, outcomes.FoldedAccepted[2].Stage);
            //◆ The frontier is still the command of greatest sequence, not the most recently folded row.
            Assert.Equal("admission-2", Assert.Single(outcomes.Proposed).PriorCommand.Command.AdmissionId);
        }

        //◆ A succeeded session end of a DIFFERENT session is not this probe's end: its own session identity and
        //◆  occurrence must match, so no last or global end is accepted in its place.
        [Fact]
        public void ReconcileExecution_RejectsASessionEndOfAnotherSession()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                CommandRow(2, Accepted("admission-2", 2, CommandStage.Completed, CommandIntent.EndSession,
                    Session("session-1", 2), ObjectiveResultKind.Succeeded)),
                LifecycleRow(3, "cause-1", Reference("admission-1", 1), null)), RecordReadStatus.End);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            Reached(recovery, Request(Binding("exec-01", "activation-01")));
            OutcomeFacts facts = Assert.Single(outcomes.Proposed);
            Assert.Equal("admission-1", facts.PriorCommand.Command.AdmissionId);
            //◆ Same session id, different occurrence: a re-entered session's end is another session's end.
            Assert.Null(facts.SessionEndCommand);
        }

        //◆ The lifecycle appended carries the policy's own proposed terminal unchanged, and a record that refuses
        //◆  that append is reported as that same refusal, never as a settled outcome.
        [Fact]
        public void ReconcileExecution_AppendsThePolicysOwnProposedTerminalAndReportsARefusedAppend()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var outcomes = new ScriptedOutcomePolicy();
            var proposal = new TerminalProposal(TerminalOutcome.Failed, 1L, null,
                new TerminalBasis(BasisKind.Lifecycle, "cause-1"));
            outcomes.ScriptDecision(new ExecutionDecision(ContinuationKind.Stop, null, proposal));
            read.ScriptCommandRows(CommandRows(
                CommandRow(1, Accepted("admission-1", 1, CommandStage.Completed, CommandIntent.EnterText,
                    Session("session-1", 1), ObjectiveResultKind.Failed)),
                LifecycleRow(2, "cause-1", Reference("admission-1", 1), null)), RecordReadStatus.End);
            offers.ScriptWrite(new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.None, null));
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, new ScriptedWindowUnion(), outcomes);
            ReconcileAnswer answer = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Refused, answer.Status);
            Assert.True(answer.NativeCustodyOwed);
            Assert.Equal(new[] { "cause-1" }, offers.Created[0].RecoveredCauses);
            Assert.Same(proposal, Assert.Single(offers.Created[0].RecoveredTerminals));
        }

        private static string[] WindowIds(ImmutableArray<WindowFact> windows)
        {
            var ids = new string[windows.Length];
            for (int i = 0; i < windows.Length; i++) ids[i] = windows[i].WindowId;
            return ids;
        }

        //◆ Reaches the subject and discards the owed classification throw, for a case whose claim is the custody
        //◆  the call left behind rather than its answer. It never converts that throw into an answer.
        private static void Reached(IRecovery recovery, ReconcileRequest request)
        {
            Assert.Throws<NotImplementedException>(
                () => { recovery.ReconcileExecution(request, CancellationToken.None); });
        }

        //◆ The default arrangement opens a course whose answer carries no evidence prefix, so a case about
        //◆  course custody alone reaches the owed remaining-recovery branch without any read.
        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody)
        {
            return Recovery(offers, custody, new ScriptedRecordRead(), new ScriptedWindowUnion());
        }

        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union)
        {
            return Recovery(offers, custody, read, union, new ScriptedOutcomePolicy());
        }

        //◆ The outcome policy is a required collaborator, so every case supplies one. A case whose claim is the
        //◆  fold's own selection passes its own, reads what it was asked, and asserts nothing about the decision.
        private static IRecovery Recovery(RecordCourseOffers offers, RecoveryCustody custody,
            ScriptedRecordRead read, ScriptedWindowUnion union, ScriptedOutcomePolicy outcomes)
        {
            return new ExecutionRecovery(Root, offers, read, outcomes, union, null, null, null, null, null, null,
                null, null, null, null, custody, null, TimeProvider.System);
        }

        private static RecordedEvidence WindowRow(long sequence, string windowId)
        {
            var window = new WindowFact(windowId, null, TriggerClass.ContinuedFailure, null,
                "profile-digest", null, null, false, null, ImmutableArray<FrameReference>.Empty,
                ImmutableArray<MissingExtent>.Empty);
            return new RecordedEvidence(sequence, EvidenceFactKind.Window, null, window, null, null, null, null,
                null, null, null, null);
        }

        private static RecordedEvidence CaptureClosedRow(long sequence, ImmutableArray<string> windowIds)
        {
            var closed = new CaptureClosure("capture-01", 1, null, CaptureClosureReason.Ended, windowIds,
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
            return new RecordedEvidence(sequence, EvidenceFactKind.CaptureClosed, closed, null, null, null, null,
                null, null, null, null, null);
        }

        private static RecordedEvidence JobRow(long sequence, string jobId)
        {
            return new RecordedEvidence(sequence, EvidenceFactKind.Job, null, null, null, null, null, Job(jobId),
                null, null, null, null);
        }

        private static VideoJob Job(string jobId)
        {
            return new VideoJob(jobId, "profile-digest", "clock-domain-1", 10, 20, ImmutableArray<string>.Empty);
        }

        private static ImmutableArray<RecordedEvidence> Rows(params RecordedEvidence[] rows)
        {
            return ImmutableArray.Create(rows);
        }

        private static ImmutableArray<RecordedCommand> CommandRows(params RecordedCommand[] rows)
        {
            return ImmutableArray.Create(rows);
        }

        //◆ One accepted command row of this execution's own commands prefix, declared as the kind its stage
        //◆  actually reached, so a revision of one command is read back as that same command's later state.
        private static RecordedCommand CommandRow(long sequence, CommandFact fact)
        {
            CommandFactKind kind = fact.Stage == CommandStage.Uncertain ? CommandFactKind.Uncertainty
                : fact.Result != null ? CommandFactKind.Result : CommandFactKind.Admission;
            return new RecordedCommand(sequence, kind, null, fact, null, null, null, null, null, null, null, null);
        }

        //◆ One recorded lifecycle row, naming a command or naming none, with the terminal latched on it where
        //◆  this execution already reached one.
        private static RecordedCommand LifecycleRow(long sequence, string identity, CommandReference named,
            TerminalSnapshot terminal)
        {
            var fact = new LifecycleFact(identity, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                named, null, null, null, OwnClosureScope.None, null, null, 1L);
            return new RecordedCommand(sequence, CommandFactKind.Lifecycle, null, null, fact, terminal, null, null,
                null, null, null, null);
        }

        private static TerminalSnapshot Latched(string identity)
        {
            return new TerminalSnapshot(identity, TerminalOutcome.Failed, 1L, 1L, null,
                new TerminalBasis(BasisKind.Lifecycle, identity));
        }

        //◆ One accepted command state of this execution, carrying its own reference, intent, session and result.
        //◇ Observation times are left unestablished: these cases claim which command the fold selects, which the
        //◇ record decides by reference, intent, session and result alone, never by a timestamp.
        private static CommandFact Accepted(string admissionId, long sequence, CommandStage stage,
            CommandIntent intent, ObservedSession session, ObjectiveResultKind? result)
        {
            CommandObservations observations = Observations(session);
            return new CommandFact(
                new CommandAdmission(Reference(admissionId, sequence), Meaning(intent),
                    EffectiveClassification.Blocking, null, 1),
                stage, null,
                result.HasValue ? new ObjectiveResult(result.Value, observations) : null,
                UncertaintyKind.None, observations, ContinuationKind.Continue, 0, 1);
        }

        private static CommandReference Reference(string admissionId, long sequence)
        {
            return new CommandReference("exec-01", admissionId, sequence);
        }

        private static ObservedSession Session(string sessionId, int occurrence)
        {
            return new ObservedSession(sessionId, occurrence);
        }

        private static ProtectedCommandMeaning Meaning(CommandIntent intent)
        {
            return new ProtectedCommandMeaning("authored-1", 14, intent, "authored line", "target", "group-A",
                "session-1", "input-digest-9", WaitIntent.NotAWait, "LoginPage", ImmutableArray<string>.Empty,
                null, TimeSpan.FromSeconds(30), "authored", null);
        }

        private static CommandObservations Observations(ObservedSession session)
        {
            return new CommandObservations(null, ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable,
                ImmutableArray<ResultPoll>.Empty, session, null, false, false, null, null);
        }

        private static ImmutableArray<VideoJob> Jobs(params string[] jobIds)
        {
            var jobs = new VideoJob[jobIds.Length];
            for (int i = 0; i < jobIds.Length; i++) jobs[i] = Job(jobIds[i]);
            return ImmutableArray.Create(jobs);
        }

        private static readonly StorageRoot Root = new StorageRoot("C:\\owned-recovery-root");

        private static ExecutionBinding Binding(string executionId, string activationId)
        {
            return new ExecutionBinding(Root, executionId, activationId);
        }

        private static ReconcileRequest Request(ExecutionBinding binding)
        {
            return new ReconcileRequest(binding, Healthy());
        }

        private static string[] Executions(ImmutableArray<ExecutionBinding> bindings)
        {
            var executions = new string[bindings.Length];
            for (int i = 0; i < bindings.Length; i++) executions[i] = bindings[i].ExecutionId;
            return executions;
        }

        private static MonotonicCut Healthy()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

        //◆ A zero bound is lapsed at once for any elapsed reading, so the cut has ended before the call.
        private static readonly MonotonicCut Lapsed = new MonotonicCut(0, TimeSpan.Zero);
    }
}
