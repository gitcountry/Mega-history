//◆ Proves a held recovery course keeps its custody while an independent binding recovers; locates the rest.
//◆ Best-known arts: public contract testing; OS-level fault injection; exact native ownership.
//◇ Minimal sufficiency: Accepted facts need no durable scheduler, grant store or second job catalog.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    //◆ Proves too that an attempt whose own session ended with nothing retained frees this course's one attempt slot.
    //◆ Proves too that this later writer binds a departed owner's handoff and gives the origin's Commands writer
    //◆ back at its own pass boundary, keeping any retained media attempt across that reopen, and that a record
    //◆ finalized before its first publication row is published, settled and discharged from a reopened course.
    //◆ BoundedWorkDispatchTest owns missed/Busy kick discovery; FactDrivenRecoveryTest owns held-course custody
    //◆ and verified completion; WorkFilesUnitTest owns selective input removal and crash-convergent publication.
    //◆ RecoverAcceptedEvidenceProductTest owns the real killed-owner course.
    public sealed class RecordedWorkRecoveryTest
    {
        private const long MaximumRowBytes = 256 * 1024;
        private const string WindowId = "window-held-course";
        private const string Cause = "deadline-held-course";
        private const string ClockDomain = "box-clock-1";
        //◆ The two non-overlapping accepted windows the sibling-release cases give their two-job execution, so
        //◆ the real shared union forms one job per window instead of merging them.
        private const string FirstWindowId = "window-sibling-first";
        private const string SecondWindowId = "window-sibling-second";
        //◆ The bytes the substituted media port writes at the locator the real WorkFiles named. They are NOT an
        //◆ MP4 and no claim to be one: nothing here decodes, frames or qualifies them.
        private static readonly byte[] KnownBytes = new byte[] { 3, 3, 3, 3, 3, 3, 3, 3 };
        private static readonly TimeSpan Budget = TimeSpan.FromMinutes(2);
        //◆ The break must arrive well inside its wait, a held pass must still be outstanding after its quiet
        //◆ window, the healthy pass gets one bounded opportunity, and the join outlasts the break timeout.
        private static readonly TimeSpan BreakBound = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan ProgressBound = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(120);

        //◆ Actual held I/O on A must not prevent an independent B course from opening and completing supported
        //◆ work. One real recovery, composed through ExecutionObligationsBox.CreateWorker over the real record box
        //◆ and the shared pure union, serves two departed executions of one storage root. A real Windows oplock
        //◆ holds A's own recovery Open inside CreateFile. Meanwhile B, on its own thread, opens its course, folds
        //◆ its evidence and appends its rebuilt job, read back from its record. Released, A does the same.
        //◆ This composition supplies no completeness or media surface, so each pass answers Pending with its
        //◆ finalization owed. Finalization and publication beside a held course are not claimed here.
        //◇ B runs on another thread than A: a gate held across A's pass keeps B from returning within its bound,
        //◇ and a worker-wide refusal answers B Busy. FactDrivenRecovery's same-thread re-entry sees neither a
        //◇ reentrant lock nor B's own completed work.
        [Fact]
        public void Recovery_KeepsHeldCourseNativeCustodyWhileHealthyBindingProgresses()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "held-course-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding held = ExecutionIdentity.BindInvocation(root, "invocation-held-" + Token());
            ExecutionBinding healthy = ExecutionIdentity.BindInvocation(root, "invocation-healthy-" + Token());
            var producers = new List<IRecordControl>();
            FileOpenOplock hold = null;
            IRecovery recovery = null;
            Task heldPass = null;
            Task healthyPass = null;
            bool retired = false;
            try
            {
                //◆ A's exact Commands file is the sole file of its own published prefix length while A is this
                //◆ root's only execution, so no file name is assumed. B departs beside it afterwards.
                long heldCommands;
                ExecutionFactsOffer heldRecord = Departed(root, held, producers, out heldCommands);
                string heldPath = SoleFileOfLength(rootPath, heldCommands);
                ExecutionFactsOffer healthyRecord = Departed(root, healthy, producers, out _);
                recovery = Worker(root, rootPath);

                //◆ A's pass reaches its own course Open, whose CreateFile Windows holds. The break is the positive
                //◆ sign that a real open arrived, and the pass is still outstanding after its quiet window.
                hold = FileOpenOplock.Open(heldPath);
                IRecovery subject = recovery;
                ReconcileAnswer heldAnswer = null;
                heldPass = Task.Factory.StartNew(() => heldAnswer = subject.ReconcileExecution(
                    new ReconcileRequest(held, Cut()), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(hold.WaitBreak(BreakBound), "no real open reached A's held Commands file " + heldPath);
                Assert.False(heldPass.Wait(Quiet), "A's held recovery pass already returned");
                //◆ The semantic rendezvous: that unreturned call still holds A's one pass, so a competing pass of A
                //◆ is refused Busy with its custody disclosed. This attributes the kernel's hold to A's own pass.
                ReconcileAnswer competing = recovery.ReconcileExecution(new ReconcileRequest(held, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Busy, competing.Status);
                Assert.True(competing.NativeCustodyOwed);

                //◆ B opens, folds and durably appends its own job while A's open is still inside the kernel.
                ReconcileAnswer healthyAnswer = null;
                healthyPass = Task.Factory.StartNew(() => healthyAnswer = subject.ReconcileExecution(
                    new ReconcileRequest(healthy, Cut()), CancellationToken.None), TaskCreationOptions.LongRunning);
                Assert.True(healthyPass.Wait(ProgressBound),
                    "B's recovery did not return within " + ProgressBound + " while A's open was held");
                PendingWithCustody("B", healthyAnswer);
                Assert.Equal(WindowId, Assert.Single(Assert.Single(JobsOf(healthyRecord, root, healthy)).WindowIds));

                //◆ A's custody is kept, neither taken over nor dropped: its pass is still unreturned, and both
                //◆ courses stay retained beside each other.
                Assert.False(heldPass.Wait(Quiet), "A's held recovery pass returned before its hold was released");
                string[] retained = Executions(recovery.ReadRetainedBindings());
                Assert.Equal(2, retained.Length);
                Assert.Contains(held.ExecutionId, retained);
                Assert.Contains(healthy.ExecutionId, retained);

                //◆ Released, A's same pass converges on its own job, and retirement then closes both courses.
                hold.Close();
                hold = null;
                Assert.True(heldPass.Wait(JoinBound), "A's recovery pass did not return after its hold was released");
                PendingWithCustody("A", heldAnswer);
                Assert.Equal(WindowId, Assert.Single(Assert.Single(JobsOf(heldRecord, root, held)).WindowIds));
                ReconcileAnswer closed = recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Empty(recovery.ReadRetainedBindings());
            }
            catch (Exception primary)
            {
                //◆ The body already failed, so its raw inputs are kept and both errors are reported together; the
                //◆ hold is still released and both passes joined before anything is retired or closed.
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(hold, new[] { heldPass, healthyPass }, retired ? null : recovery,
                    producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            List<string> unconfirmed = Cleanup(null, new[] { heldPass, healthyPass }, null, producers);
            if (unconfirmed.Count == 0)
            {
                try { Directory.Delete(owned, true); }
                catch (IOException failure) { unconfirmed.Add("owned root removal failed: " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { unconfirmed.Add("owned root removal failed: " + failure.Message); }
            }
            if (unconfirmed.Count > 0)
                throw new InvalidOperationException("cleanup was not confirmed; owned inputs are retained at " + owned
                    + ": " + string.Join("; ", unconfirmed));
        }

        //◆ One attempt of one execution whose own native session ENDED with nothing of it retained must not go
        //◆ on holding that course's one attempt slot: the SIBLING job of the same execution is encoded and
        //◆ published on that very pass, and a different execution on a LATER folder page progresses on the pass
        //◆ its page comes up. Both run through the real dispatcher, the real recovery, the real custody, the
        //◆ real record and the real no-replace publication.
        //◆ Nothing terminal is recorded for the ended attempt's own job. It gets no completion, no artifact and
        //◆ no input absence, so it stays Pending and its execution stays unfinalized while its sibling's output
        //◆ stands published. That is the whole designed cost, stated here rather than assumed.
        //◆ A later pass asks that job again under the SAME attempt key and the SAME scratch locator, because
        //◆ both are pure derivations of this binding, this job and this worker process rather than values the
        //◆ dropped slot was holding: what is given back is a reservation, and no identity goes with it.
        //◇ The media seam is the one substitution. The port answers one named job of one named execution with
        //◇ the shape the real encoder answers only after an ended session, an established scratch absence and a
        //◇ returned hold, and for every other request writes known bytes where that encoder's output would go.
        //◇ So the publication, the record writes, the custody and the paging are real; the encode is not, and a
        //◇ Verified answer here certifies only that these known bytes were written at the locator the real
        //◇ WorkFiles named. The stamps are not exercised either: this composition reads no host clock
        //◇ (NoHostReading), so every row it records carries no observation at all.
        //◇ That a REAL provider actually answers this value over a real image-decode refusal is
        //◇ Assertion.Box___VideoProcessing's own claim; no single Fact spans that refusal and this dispatcher.
        //◇ The pass count is the real page and fold shape, not an arrangement convenience: one bounded page per
        //◇ pass at maximumItems 1, the kicked target attempted before the page and skipped inside it, the
        //◇ cursor advancing only on a fully attempted page, and media reachable only on a pass that folds an
        //◇ ALREADY accepted terminal - so each execution spends its first pass recording that terminal.
        [Fact]
        public void Recovery_AdmitsASiblingJobAndThenALaterPageExecution_WhenOneAttemptsSessionEndedWithNothingRetained()
        {
            TwoJobRoot prepared = Prepared();
            bool retired = false;
            try
            {
                //◆ Pass one of the kicked target records the terminal its departed producer never wrote and
                //◆ rebuilds its two jobs. No media is reachable before that terminal is an ACCEPTED fact, which
                //◆ is why the ended-session script below is named against job identities this record already
                //◆ holds rather than against an ask order.
                DispatchSummary first = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, first.Standing);
                Assert.True(first.NativeCustodyOwed);
                Assert.Empty(prepared.Media.Asked);
                VideoJob[] jobs = JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target);
                Assert.Equal(2, jobs.Length);
                string ended = JobNaming(jobs, FirstWindowId);
                string sibling = JobNaming(jobs, SecondWindowId);
                //◆ The later page was not reached at all on this pass: page zero holds only the target, which
                //◆ the sweep skips as the execution it already attempted.
                Assert.Empty(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                prepared.Media.Ends(prepared.Target, ended, VideoPendingReason.AttemptEnded,
                    CleanupOutcome.Removed);

                //◆ Pass two: the first job's attempt ends its own session, and the sibling of that SAME
                //◆ execution takes the freed slot and completes within this one pass.
                DispatchSummary second = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, second.Standing);
                Assert.True(second.NativeCustodyOwed);
                Assert.True(prepared.Media.Asked.Count == 2, "the sibling job of this same execution was not"
                    + " asked on the pass that ended the first attempt: " + prepared.Media.Asked.Count
                    + " media request(s), the pass answered " + second.Standing + " over " + second.Visited
                    + " execution(s)");
                Assert.Equal(new[] { ended, sibling }, AskedJobs(prepared.Media));
                //◆ Both asks were THIS execution's own. The later page's one job carries the very same id as
                //◆ the ended job here, so the ids alone cannot tell the two executions' jobs apart.
                Assert.Equal(prepared.Target.ExecutionId, prepared.Media.Asked[0].Binding.ExecutionId);
                Assert.Equal(prepared.Target.ExecutionId, prepared.Media.Asked[1].Binding.ExecutionId);
                //◆ The sibling's own completion stands, on the artifact of the bytes that were really published
                //◆ to this execution's own folder, and the artifact was recorded before the completion.
                JobProgress completed = Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root,
                    prepared.Target));
                Assert.Equal(sibling, completed.JobId);
                Assert.Equal(JobStanding.Completed, completed.Standing);
                QualifiedArtifact artifact = Assert.Single(ArtifactsOf(prepared.TargetRecord, prepared.Root,
                    prepared.Target));
                Assert.Equal(sibling, artifact.JobId);
                Assert.Equal(completed.Output.ArtifactId, artifact.ArtifactId);
                Assert.Equal(Bound(KnownBytes).Sha256, artifact.Content.Sha256);
                string published = Path.Combine(prepared.RootPath, prepared.Target.ExecutionId,
                    artifact.RelativePath);
                Assert.True(File.Exists(published), "the artifact's own relative path must name a published file");
                //◆ Nothing terminal, and no reclamation, for the ended attempt's own job: the single completion
                //◆ above is the sibling's, and no input absence stands for either execution.
                Assert.Empty(AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Empty(AbsencesOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                //◆ The later-page execution came up on this pass and rebuilt its own job; its media waits for
                //◆ the pass that folds its own accepted terminal, exactly as the target's did.
                Assert.Single(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));
                Assert.True(second.TraversalComplete);

                //◆ Pass three asks the ended attempt's job again under the SAME rederived key and locator, and
                //◆ does not re-encode the sibling whose own completion already stands.
                Swept(prepared);
                Assert.Equal(3, prepared.Media.Asked.Count);
                Assert.Equal(ended, prepared.Media.Asked[2].Job.JobId);
                Assert.Equal(prepared.Media.Asked[0].AttemptId, prepared.Media.Asked[2].AttemptId);
                Assert.Equal(prepared.Media.Asked[0].ScratchLocator, prepared.Media.Asked[2].ScratchLocator);
                Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                //◆ Pass four: the different execution's own page comes up again, now with its terminal accepted,
                //◆ and its job encodes and completes while the target's ended job is still pending.
                Swept(prepared);
                JobProgress later = Assert.Single(ProgressOf(prepared.LaterRecord, prepared.Root,
                    prepared.LaterPage));
                Assert.Equal(JobStanding.Completed, later.Standing);
                Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                //◆ Both owners give their native custody back: the recovery courses and the dispatcher's own
                //◆ Run and Waiter exclusion handles.
                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Empty(prepared.Worker.Recovery.ReadRetainedBindings());
                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ The retention control, on the same arrangement with one changed script: an attempt whose own native
        //◆ tail is still retained keeps this course's one attempt slot, so the sibling job of that same
        //◆ execution is never asked and nothing at all is recorded for either of them. The slot is kept, so a
        //◆ later pass is handed back that exact attempt key and scratch rather than naming a second one.
        //◆ This is what keeps the release narrow: only an ended session with nothing retained frees the slot,
        //◆ and this Fact holds whether or not the release arm exists.
        //◇ The dispatcher gives no reason text back, so the owed sentence this arm produces is not readable
        //◇ here; what is observable, and what this Fact states, is that the second job reached no media request
        //◇ and no row, and that the first job's own key and locator never changed.
        //◇ It states nothing about the later-page execution: three passes are not enough for that execution's
        //◇ own media, and the junction is W1's claim, not this control's.
        [Fact]
        public void Recovery_StartsNoSecondAttemptBesideAnOwedNativeTail_AndKeepsThatExactAttemptSlot()
        {
            TwoJobRoot prepared = Prepared();
            bool retired = false;
            try
            {
                DispatchSummary first = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, first.Standing);
                Assert.Empty(prepared.Media.Asked);
                VideoJob[] jobs = JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target);
                Assert.Equal(2, jobs.Length);
                string owing = JobNaming(jobs, FirstWindowId);
                //◆ An owed native tail keeps its own partial scratch, so the port answers the retained shape
                //◆ rather than an established removal.
                prepared.Media.Ends(prepared.Target, owing, VideoPendingReason.NativeTail,
                    CleanupOutcome.Remaining);

                //◆ Exactly one job of this execution reached the media surface on the pass that found the
                //◆ encoder owing, and the sibling was not asked beside it.
                DispatchSummary second = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, second.Standing);
                Assert.Equal(new[] { owing }, AskedJobs(prepared.Media));
                //◆ Neither job of this execution reached a row of any kind: no completion, no artifact and no
                //◆ absence was recorded for the deferral.
                Assert.Empty(ProgressOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Empty(ArtifactsOf(prepared.TargetRecord, prepared.Root, prepared.Target));
                Assert.Empty(AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                //◆ The slot was never cleared, so the later pass is handed back that exact attempt: the same
                //◆ key and the same scratch locator, and still no second job beside it.
                Swept(prepared);
                Assert.Equal(2, prepared.Media.Asked.Count);
                Assert.Equal(owing, prepared.Media.Asked[1].Job.JobId);
                Assert.Equal(prepared.Media.Asked[0].AttemptId, prepared.Media.Asked[1].AttemptId);
                Assert.Equal(prepared.Media.Asked[0].ScratchLocator, prepared.Media.Asked[1].ScratchLocator);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ REQ-017 on the exact P-GAP-1 state, from ORDINARY worker progress: an execution whose own owner
        //◆ departed without binding its handoff gets one durably bound by this later writer, and the origin's
        //◆ Commands writer is actually given back at that pass's own boundary — while this execution's own
        //◆ video job is still pending and its finalization is still absent. No Retire is asked by anyone.
        //◆ The gate is observed from the other side by the REAL release observer over the REAL record, so the
        //◆ three standings it reports here are the origin's own file and this test process's own facts: shut
        //◆ for the missing handoff before any course exists, shut because a writer holds that exact file while
        //◆ the pass owns it, and discharged once that writer let go.
        //◆ Nothing of this execution's materialization is claimed: its job reaches no terminal observation, its
        //◆ prefix is never sealed, and the answer still names what it owes.
        //◇ The media surface is never reached at all: this composition establishes no self process identity, so
        //◇ no attempt of this job is ever named and the entry holds nothing but its course. That is why the
        //◇ released pass can truthfully stop disclosing native custody, and it is also the honest limit of this
        //◇ Fact — the encoder, the qualifier and the host clock all stay unestablished here.
        [Fact]
        public void Recovery_BindsTheRecoveredHandoffAndFreesTheStrandedRunnerInOrdinaryProgress_WhileItsOwnVideoJobIsStillPending()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "stranded-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-stranded-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery recovery = null;
            bool retired = false;
            try
            {
                ExecutionFactsOffer record = Departed(root, binding, producers, out _);
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"));
                ILiveHandoff observer = Observer(record, binding);

                //◆ Before any recovery course exists: the origin's own file is readable and UNHELD, and the one
                //◆ thing missing is the handoff. That is the stranding, stated as the gate's own answer.
                Assert.Empty(recovery.ReadRetainedBindings());
                SettlementAnswer unbound = observer.ReadSettlement(Settlement(binding, null), CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, unbound.Status);
                Assert.Equal(SettlementBlocker.HandoffNotBound, Assert.Single(unbound.Blockers));

                //◆ Pass one rebuilds this execution's job and records the terminal its producer never wrote, so
                //◆ no ending is bound yet and the course is still held with its custody disclosed.
                ReconcileAnswer first = recovery.ReconcileExecution(new ReconcileRequest(binding, Cut()),
                    CancellationToken.None);
                PendingWithCustody("the stranded execution", first);
                Assert.Contains(ReconcilePending.FinalizationOwed, first.Pending);
                Assert.Empty(HandoffsOf(record, root, binding));
                Assert.Single(recovery.ReadRetainedBindings());
                //◆ And while this worker holds that exact file the gate names the holder it is, which is the
                //◆ one blocker a caller may read as transient. It is no handoff and no release.
                SettlementAnswer held = observer.ReadSettlement(Settlement(binding, null), CancellationToken.None);
                Assert.Equal(SettlementStatus.Owed, held.Status);
                Assert.Equal(SettlementBlocker.OriginWriterBusy, Assert.Single(held.Blockers));

                //◆ Pass two binds the ending pair, answers the one arm it still owes, and gives the record
                //◆ course back at its own boundary with nothing native left to disclose.
                ReconcileAnswer second = recovery.ReconcileExecution(new ReconcileRequest(binding, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Pending, second.Status);
                Assert.Contains(ReconcilePending.JobsPending, second.Pending);
                Assert.False(second.NativeCustodyOwed);
                Assert.Empty(recovery.ReadRetainedBindings());

                //◆ Exactly one handoff row, every field of it either a durable row's or a fixed unclaimed value.
                TerminalSnapshot terminal = TerminalOf(record, root, binding);
                HandoffFact bound = Assert.Single(HandoffsOf(record, root, binding));
                Assert.Equal("recovered-handoff-" + binding.ExecutionId, bound.Identity);
                Assert.Equal(terminal.Basis.FactId, bound.Terminal.FactId);
                Assert.Equal(terminal.Basis.Kind, bound.Terminal.Kind);
                Assert.Equal(4120, bound.Host.Pid);
                Assert.True(SameInstant(terminal.Observed, bound.Observed),
                    "the handoff must hand over the durable terminal row's own observation");
                Assert.Equal(ObservedEffect.Unknown, bound.ForegroundCleanup);
                Assert.Equal(TerminalDeliveryStanding.None, bound.Delivery);
                Assert.Null(bound.Capture);
                Assert.Null(bound.Evidence);
                Assert.Equal(RecordFault.Unestablished, bound.EvidenceFault);

                //◆ Still pending and still unsealed: no finalization, and no terminal observation of its job.
                SourceRead sources = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Null(sources.Finalized);
                Assert.Empty(ProgressOf(record, root, binding));
                Assert.Single(JobsOf(record, root, binding));

                //◆ The other side, over the real origin file: discharged. That is the runner freed, with this
                //◆ execution's own video still pending.
                SettlementAnswer settled = observer.ReadSettlement(
                    Settlement(binding, terminal.Identity), CancellationToken.None);
                Assert.Equal(SettlementStatus.Settled, settled.Status);
                Assert.Equal(SettlementBasis.Discharged, settled.Basis);
                Assert.Empty(settled.Blockers);

                //◆ Idempotent: a further pass on the same live worker reacquires the course, answers the same
                //◆ arm, adds no second handoff row and leaves the gate discharged.
                ReconcileAnswer third = recovery.ReconcileExecution(new ReconcileRequest(binding, Cut()),
                    CancellationToken.None);
                Assert.Equal(ReconcileStatus.Pending, third.Status);
                Assert.Contains(ReconcilePending.JobsPending, third.Pending);
                Assert.Single(HandoffsOf(record, root, binding));
                Assert.Equal(SettlementStatus.Settled, observer.ReadSettlement(
                    Settlement(binding, terminal.Identity), CancellationToken.None).Status);

                ReconcileAnswer closed = recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], retired ? null : recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], null, producers));
        }

        //◆ The rebind, proven where it can actually fail: a retained media attempt crosses this course's own
        //◆ tenure boundary, and the next tenure's RELEASE of that attempt uses the control the entry holds NOW.
        //◆ A release called with the pre-reopen control answers false and the sibling job never progresses.
        //◆ So: attempt A is retained on a lawful owed native tail, the real course is closed and a later one is
        //◆ opened on the same logical binding, the next encode of A carries the SAME attempt id and the SAME
        //◆ scratch locator, and on that reopened course A's own session ends and the SIBLING job takes the
        //◆ freed slot, publishes its own bytes and reaches Completed on that very pass — with nothing terminal
        //◆ recorded for A and every owner's native custody given back at the end.
        //◇ The media seam is the one substitution, keyed on execution AND job because a job id is a digest of
        //◇ profile, clock domain and window ids and never of the execution. The record, the custody, the
        //◇ publication and the paging are all real, and the close and the reopen are observed on the origin's
        //◇ own file rather than counted.
        [Fact]
        public void Recovery_KeepsItsRetainedAttemptAcrossTheBoundaryAndAdmitsTheSiblingOnTheReopenedCourse_WhenThatAttemptsSessionEnds()
        {
            TwoJobRoot prepared = Prepared();
            bool retired = false;
            try
            {
                Swept(prepared);
                VideoJob[] jobs = JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target);
                Assert.Equal(2, jobs.Length);
                string retainedJob = JobNaming(jobs, FirstWindowId);
                string sibling = JobNaming(jobs, SecondWindowId);
                //◆ A writer holds the origin's own Commands file while that first pass owns the course.
                Assert.Equal(ReleaseReadStatus.Busy, Exclusion(prepared).Status);

                //◆ Pass two: attempt A is retained on its own owed native tail, so the sibling waits and this
                //◆ pass's only owed arm is accepted materialization. The course is given back with A kept.
                prepared.Media.Ends(prepared.Target, retainedJob, VideoPendingReason.NativeTail,
                    CleanupOutcome.Remaining);
                DispatchSummary second = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, second.Standing);
                Assert.Equal(new[] { retainedJob }, AskedJobs(prepared.Media));
                //◆ The real close, positively observed on the origin's own file; and the retained attempt keeps
                //◆ this execution named, because a held media attempt IS native custody.
                ReleaseRead released = Exclusion(prepared);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                Assert.NotNull(released.Handoff);
                Assert.Contains(prepared.Target.ExecutionId,
                    Executions(prepared.Worker.Recovery.ReadRetainedBindings()));
                Assert.True(second.NativeCustodyOwed);

                //◆ Pass three opens a later course on the same logical binding and is handed back that exact
                //◆ attempt: the same key and the same locator, never a second one. On that reopened course A's
                //◆ own session ends with nothing retained, and the sibling takes the freed slot at once.
                prepared.Media.Ends(prepared.Target, retainedJob, VideoPendingReason.AttemptEnded,
                    CleanupOutcome.Removed);
                DispatchSummary third = Swept(prepared);
                Assert.Equal(DispatchStanding.Pending, third.Standing);
                Assert.True(prepared.Media.Asked.Count == 3, "the sibling job of this same execution was not"
                    + " asked on the reopened course's pass that ended the retained attempt: "
                    + prepared.Media.Asked.Count + " media request(s), the pass answered " + third.Standing);
                Assert.Equal(retainedJob, prepared.Media.Asked[1].Job.JobId);
                Assert.Equal(sibling, prepared.Media.Asked[2].Job.JobId);
                Assert.Equal(prepared.Media.Asked[0].AttemptId, prepared.Media.Asked[1].AttemptId);
                Assert.Equal(prepared.Media.Asked[0].ScratchLocator, prepared.Media.Asked[1].ScratchLocator);

                //◆ The sibling's own durable publication and completion stand on that same pass, on the bytes
                //◆ that were really published to this execution's own folder; nothing terminal names A.
                JobProgress completed = Assert.Single(ProgressOf(prepared.TargetRecord, prepared.Root,
                    prepared.Target));
                Assert.Equal(sibling, completed.JobId);
                Assert.Equal(JobStanding.Completed, completed.Standing);
                QualifiedArtifact artifact = Assert.Single(ArtifactsOf(prepared.TargetRecord, prepared.Root,
                    prepared.Target));
                Assert.Equal(sibling, artifact.JobId);
                Assert.Equal(completed.Output.ArtifactId, artifact.ArtifactId);
                Assert.True(File.Exists(Path.Combine(prepared.RootPath, prepared.Target.ExecutionId,
                    artifact.RelativePath)), "the artifact's own relative path must name a published file");
                Assert.Empty(AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Empty(prepared.Worker.Recovery.ReadRetainedBindings());
                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ The crash window an owner leaves when it died AFTER its own finalization and BEFORE its first
        //◆ publication row: the reopened course publishes against the finalized row's own accepted pair, the
        //◆ pass settles, the recovered handoff binds in the operational tail, and the finalization is left
        //◆ exactly as it stood. Then a fresh recovery over the same root converges on that same pair, and the
        //◆ predecessor's own settlement is discharged once the release is positively observed.
        //◆ Said plainly, because it is easy to overclaim: the Retire here proves that this course CLOSES and
        //◆ discharges, not that the shipping Drain ever reaches it, and an exclusion observed after a
        //◆ deliberate retire is no base-red oracle. The shipping worker is its own separate claim.
        //◇ The staging is sample-only on purpose. A resource sample establishes a real Evidence stream with a
        //◇ non-null prefix, which is what makes the publication arm reproduce the defect, while leaving NO
        //◇ capture closure: a closed capture with no durable Job row is refused at the post-finalization seal
        //◇ in Classified, and that sibling shape is this freeze's separately recorded Record shape, not this
        //◇ case's subject. Nothing here changes refusal semantics.
        //◇ A foreign or changed publication is refused at the Record owner and is proven there, over its own
        //◇ course, rather than cloned at this scope.
        [Fact]
        public void Recovery_PublishesTheFinalizedPairAndBindsItsHandoffAndSettles_WhenItsOwnerDiedAfterFinalizingAndBeforeItsFirstPublicationRow()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "crash-window-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            string destination = Path.Combine(owned, "published");
            Directory.CreateDirectory(rootPath);
            Directory.CreateDirectory(destination);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-crash-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery recovery = null;
            IRecovery fresh = null;
            bool retired = false;
            try
            {
                ExecutionFactsOffer record = FinalizedWithoutPublication(root, binding, producers);
                recovery = Worker(root, rootPath, destination);
                ILiveHandoff observer = Observer(record, binding);

                //◆ Before: finalized, with its own bound Evidence extent, and no publication and no handoff.
                SourceRead before = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.NotNull(before.Finalized);
                Assert.NotNull(before.Finalized.Evidence);
                Assert.NotNull(before.FinalizedCommands);
                Assert.Empty(PublicationsOf(record, root, binding));
                Assert.Empty(HandoffsOf(record, root, binding));

                //◆ One ordinary pass settles it.
                ReconcileAnswer settled = recovery.ReconcileExecution(new ReconcileRequest(binding, Cut()),
                    CancellationToken.None);
                Assert.True(settled.Status == ReconcileStatus.Settled,
                    "the reopened finalized course answered " + settled.Status + ": " + settled.Reason);
                Assert.Contains("reconciled, finalized and published", settled.Reason);

                //◆ Exactly one published pair, each row naming the FINALIZED row's own two extents, read back
                //◆ through the record's own file and reader rather than counted.
                PublicationFact[] published = PublicationsOf(record, root, binding);
                Assert.Equal(2, published.Length);
                PublicationFact local = Scoped(published, PublicationScope.Local);
                PublicationFact configured = Scoped(published, PublicationScope.Configured);
                Assert.Equal("recovered-published-local-" + binding.ExecutionId, local.Identity);
                Assert.Equal("recovered-published-configured-" + binding.ExecutionId, configured.Identity);
                Assert.Equal(PublicationStanding.Verified, local.Standing);
                Assert.Equal(PublicationStanding.Verified, configured.Standing);
                Assert.Equal(destination, configured.Destination);
                foreach (PublicationFact pair in published)
                {
                    Assert.Equal(before.FinalizedCommands.End, pair.Commands.End);
                    Assert.Equal(before.FinalizedCommands.ChainDigest, pair.Commands.ChainDigest);
                    Assert.Equal(before.Finalized.Evidence.End, pair.Evidence.End);
                    Assert.Equal(before.Finalized.Evidence.ChainDigest, pair.Evidence.ChainDigest);
                }

                //◆ Exactly one recovered handoff, in the operational tail the record declares it may still
                //◆ reach, over an UNCHANGED finalization: the same identity, the same terminal and the same
                //◆ bound Evidence extent as before the pass.
                HandoffFact bound = Assert.Single(HandoffsOf(record, root, binding));
                Assert.Equal("recovered-handoff-" + binding.ExecutionId, bound.Identity);
                Assert.Null(bound.Evidence);
                Assert.Equal(RecordFault.Unestablished, bound.EvidenceFault);
                SourceRead after = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(before.Finalized.Identity, after.Finalized.Identity);
                Assert.Equal(before.Finalized.Terminal.FactId, after.Finalized.Terminal.FactId);
                Assert.Equal(before.Finalized.Evidence.End, after.Finalized.Evidence.End);
                Assert.Equal(before.Finalized.Evidence.ChainDigest, after.Finalized.Evidence.ChainDigest);
                Assert.Equal(before.FinalizedCommands.End, after.FinalizedCommands.End);

                //◆ The first retained course is closed BEFORE a fresh recovery exists: a second course while
                //◆ this one still owns Commands would test Busy instead of the retry.
                ReconcileAnswer closed = recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
                Assert.Empty(recovery.ReadRetainedBindings());

                //◆ The retry: a fresh recovery over the same root answers Settled again, adds no row of either
                //◆ kind and binds the same accepted pair.
                fresh = Worker(root, rootPath, destination);
                ReconcileAnswer again = fresh.ReconcileExecution(new ReconcileRequest(binding, Cut()),
                    CancellationToken.None);
                Assert.True(again.Status == ReconcileStatus.Settled,
                    "the fresh recovery answered " + again.Status + ": " + again.Reason);
                PublicationFact[] converged = PublicationsOf(record, root, binding);
                Assert.Equal(2, converged.Length);
                Assert.Equal(local.Identity, Scoped(converged, PublicationScope.Local).Identity);
                Assert.Equal(configured.Identity, Scoped(converged, PublicationScope.Configured).Identity);
                Assert.Equal(before.Finalized.Evidence.End,
                    Scoped(converged, PublicationScope.Local).Evidence.End);
                Assert.Single(HandoffsOf(record, root, binding));
                Assert.Equal(ReconcileStatus.Settled, fresh.Retire(Cut(), CancellationToken.None).Status);

                //◆ After a positively observed release, the predecessor's own settlement is discharged: the
                //◆ origin excludes every writer and the handoff this correction bound hands over its terminal.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, record.Read.ReadReleasedHandoff(binding,
                    after.Commands, Cut(), CancellationToken.None).Status);
                SettlementAnswer discharged = observer.ReadSettlement(
                    Settlement(binding, TerminalOf(record, root, binding).Identity), CancellationToken.None);
                Assert.Equal(SettlementStatus.Settled, discharged.Status);
                Assert.Equal(SettlementBasis.Discharged, discharged.Basis);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], retired ? null : recovery, producers);
                if (fresh != null && !retired) owed.Add("the fresh recovery's own courses were not retired");
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], null, producers));
        }

        //◆ Owner-first cleanup: the native hold is released first, because a pass may be waiting for it inside the
        //◆ kernel; both passes are joined, recovery retires its courses, and every producer course is closed with
        //◆ its answer observed. Each owner is attempted on its own, and what stays owed is named.
        private static List<string> Cleanup(FileOpenOplock hold, Task[] passes, IRecovery recovery,
            List<IRecordControl> producers)
        {
            var failures = new List<string>();
            try { if (hold != null) hold.Close(); }
            catch (Exception failure) { failures.Add("native hold release failed: " + failure.Message); }
            foreach (Task pass in passes)
            {
                if (pass == null) continue;
                try
                {
                    if (!pass.Wait(JoinBound)) failures.Add("a recovery pass did not return after the hold ended");
                }
                catch (AggregateException failure) { failures.Add("a recovery pass failed: " + failure.Message); }
            }
            if (recovery != null)
            {
                try
                {
                    ReconcileAnswer retired = recovery.Retire(Cut(), CancellationToken.None);
                    if (retired.Status != ReconcileStatus.Settled)
                        failures.Add("recovery retirement answered " + retired.Status + ": " + retired.Reason);
                }
                catch (Exception failure) { failures.Add("recovery retirement threw: " + failure.Message); }
            }
            foreach (IRecordControl course in producers)
            {
                try
                {
                    RecordCloseAnswer closed = course.Close(Cut(), CancellationToken.None);
                    if (!closed.CommandsClosed || !closed.EvidenceClosed)
                        failures.Add("a producer course close left " + closed.Fault);
                }
                catch (Exception failure) { failures.Add("a producer course close threw: " + failure.Message); }
            }
            return failures;
        }

        //◆ The real background recovery, through the public worker factory only, over this root with its own real
        //◆ record courses and reader and the shared pure union.
        //◆ The later arms are still not this claim's subject, but construction now requires every collaborator
        //◆ the shipping composition supplies, so each is stated as what it actually is here: the real frame
        //◆ cleanup over this root, which removes only frames no accepted window or retained still promises; the
        //◆ two global native retirements, which own nothing in this claim and so truthfully answer Retired; and
        //◆ an encoder, qualifier, assessor, owned-process reader and host clock whose own standings all stay
        //◆ UNESTABLISHED, so nothing is encoded, certified, assessed, identified or stamped by them.
        //◇ No port here answers a success it did not establish, so none can carry a false green; and none
        //◇ throws, because this composition does legitimately reach its media request once a job is rebuilt —
        //◇ the activation this root's own producer wrote freezes resolved policy terms.
        //◇ The readers and assessor are local ports rather than this box's real public offers because those
        //◇ offers live in Composition projects this test home does not reference, and adding references is not
        //◇ this change's business. Their unestablished answers reproduce exactly what this claim disclosed
        //◇ before, when the same collaborators were passed as null.
        private static IRecovery Worker(StorageRoot root, string rootPath)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            var options = new WorkerOptions(root, rootPath, 16, null, TimeProvider.System);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses, facts.Read,
                facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)), new UnstartedEncoder(),
                new UnstartedVideoRetirement(), new UnstartedQualification(),
                new UnstartedQualificationRetirement(), new UnassessedCompleteness(),
                new NoOwnedSelf(), new NoHostReading());
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ The same real worker offer, with the two collaborators a pass must have to reach its own
        //◆  materialization and publication arms at all: an ESTABLISHED completeness assessment and a real
        //◆  publication destination. Everything else stays exactly what the plain overload makes it, including
        //◆  the unestablished encoder, qualifier, self identity and host clock.
        private static IRecovery Worker(StorageRoot root, string rootPath, string destination)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            var options = new WorkerOptions(root, rootPath, 16, destination, TimeProvider.System);
            WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses, facts.Read,
                facts.Outcome, CaptureBox.CreateWindowUnion(),
                CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)), new UnstartedEncoder(),
                new UnstartedVideoRetirement(), new UnstartedQualification(),
                new UnstartedQualificationRetirement(), new AssessedCompleteness(),
                new NoOwnedSelf(), new NoHostReading());
            Assert.NotNull(worker.Recovery);
            return worker.Recovery;
        }

        //◆ An assessment this claim does establish, at the degraded standing its own staged evidence earns: the
        //◆  assessor's Established says its scan and probe facts were established, which is the prerequisite a
        //◆  pass needs before it may reach its own materialization gate at all. It says nothing about whether
        //◆  this execution's accepted materialization is finished, and nothing here reads it that way.
        private sealed class AssessedCompleteness : IEvidenceCompleteness
        {
            public CompletenessAssessment Assess(CompletenessFacts facts)
            {
                return new CompletenessAssessment(EvidenceCompleteness.Owed,
                    ImmutableArray<CoverageItem>.Empty, true);
            }
        }

        //◆ The REAL release observer, composed through the public foreground offer this test project already
        //◆  references, over this execution's own real record read and a reading of exactly the identity its
        //◆  accepted activation recorded as its runtime host.
        //◇ CreateLive also builds the kick that offer carries, which needs an independent launch port. No case
        //◇ here asks for a kick, so that port creates nothing and answers the refusal of a composition with no
        //◇ independent image configured; the one claim below is what ReadSettlement answers.
        private static ILiveHandoff Observer(ExecutionFactsOffer record, ExecutionBinding binding)
        {
            LiveObligationsOffer live = ExecutionObligationsBox.CreateLive(Budget, TimeProvider.System,
                record.Read, new BoxHostReading(StagedHost(binding)), new UnlaunchedWorker());
            Assert.NotNull(live.Handoff);
            return live.Handoff;
        }

        //◆ An independent launch this claim never asks for: no case here kicks a worker, so nothing is created
        //◆  and the answer is the honest refusal of a composition that configured no independent image. It
        //◆  reports no creation and invents no process identity.
        private sealed class UnlaunchedWorker : IIndependentLaunch
        {
            public IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request,
                CancellationToken cancellation)
            {
                return new IndependentLaunchResult(IndependentLaunchDisposition.Refused,
                    IndependentCreation.NotCreated, null, 0, OwnedRefusal.InvalidImage);
            }
        }

        //◆ One real host reading of exactly the identity it is asked about, answering that no process holds it
        //◆  now. NotPresent is the authorized absence the release observer requires; it is never an exit, and
        //◆  the exit code and occurrence stay unestablished because this reading established neither.
        private sealed class BoxHostReading : IHostObservation
        {
            private readonly ProcessRef _host;

            internal BoxHostReading(ProcessRef host) { _host = host; }

            public ClockReading ReadClock() { return null; }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            {
                return new ObserveProcessesResult(ReadingStatus.Found, ImmutableArray.Create(
                    new ProcessStanding(_host, ProcessState.NotPresent,
                        new Measured<int>(Disposition.Unavailable, 0), Observed(5000L), Observed(5000L))));
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("this claim samples no machine");
            }
        }

        //◆ The exact process identity this root's own producer recorded as its activation host, which is the
        //◆  one identity a release observation of this execution may be taken about.
        private static ProcessRef StagedHost(ExecutionBinding binding)
        {
            return new ProcessRef(4120, Moment(8),
                new OwnedScope(binding.ExecutionId, OwnedScopeKind.Execution));
        }

        //◆ One settlement request of this exact execution, acknowledged, naming the terminal identity a caller
        //◆  actually holds — or none, for the state before any terminal stands.
        private static SettlementRequest Settlement(ExecutionBinding binding, string terminalIdentity)
        {
            return new SettlementRequest(binding, terminalIdentity, true, StagedHost(binding), Cut());
        }

        //◆ Whether two observations name the same instant in the same clock domain. ObservationTime carries no
        //◆  equality rule of its own, so the three persisted fields are compared explicitly, and two absent
        //◆  observations are the same honest absence.
        private static bool SameInstant(ObservationTime held, ObservationTime asked)
        {
            if (held == null || asked == null) return held == null && asked == null;
            return string.Equals(held.ClockDomain, asked.ClockDomain, StringComparison.Ordinal)
                && held.SourceTick == asked.SourceTick && held.ReceiptTick == asked.ReceiptTick;
        }

        //◆ The one publication row of that scope, so a case names a row by the scope it belongs to rather than
        //◆  by the order the walk happened to return.
        private static PublicationFact Scoped(PublicationFact[] published, PublicationScope scope)
        {
            var named = new List<PublicationFact>();
            for (int at = 0; at < published.Length; at++)
                if (published[at].Scope == scope) named.Add(published[at]);
            return Assert.Single(named);
        }

        //◆ Every command row this execution's real Commands stream now holds, in appended order, read back
        //◆  through the record's own source read and commands reader with that reader's own release observed.
        private static List<RecordedCommand> CommandRows(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            SourceRead sources = facts.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the record's source read answered "
                + sources.Status);
            var rows = new List<RecordedCommand>();
            ICommandFactReader reader;
            RecordReadStatus opened = facts.Read.OpenCommands(root, sources.Commands, out reader, Cut(),
                CancellationToken.None);
            Assert.True(opened == RecordReadStatus.Read, "the record's commands reader answered " + opened);
            try
            {
                while (true)
                {
                    CommandPage page = reader.ReadNext(1, sources.Commands.End, Cut(), CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    for (int at = 0; at < page.Facts.Length; at++)
                        if (page.Facts[at] != null) rows.Add(page.Facts[at]);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(Cut(), CancellationToken.None);
                Assert.True(released.Status == ReaderCloseStatus.Retired,
                    "this case's commands reader was not released: " + released.Status);
            }
            return rows;
        }

        private static HandoffFact[] HandoffsOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<HandoffFact>();
            foreach (RecordedCommand row in CommandRows(facts, root, binding))
                if (row.Kind == CommandFactKind.Handoff && row.Handoff != null) found.Add(row.Handoff);
            return found.ToArray();
        }

        private static PublicationFact[] PublicationsOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<PublicationFact>();
            foreach (RecordedCommand row in CommandRows(facts, root, binding))
                if (row.Kind == CommandFactKind.Publication && row.Publication != null)
                    found.Add(row.Publication);
            return found.ToArray();
        }

        //◆ The first durable terminal this execution's own prefix latched, which is the one a handoff hands
        //◆  over and the one a successor's gate compares its expectation against.
        private static TerminalSnapshot TerminalOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            foreach (RecordedCommand row in CommandRows(facts, root, binding))
                if (row.Terminal != null) return row.Terminal;
            throw new InvalidOperationException("this execution's prefix latched no terminal at all");
        }

        //◆ The origin's own writer-strict exclusion probe over this execution's current accepted extent, which
        //◆  is how a real close and a real hold are observed rather than counted.
        private static ReleaseRead Exclusion(TwoJobRoot prepared)
        {
            SourceRead sources = prepared.TargetRecord.Read.ReadSources(prepared.Root, prepared.Target, Cut(),
                CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the record's source read answered "
                + sources.Status);
            return prepared.TargetRecord.Read.ReadReleasedHandoff(prepared.Target, sources.Commands, Cut(),
                CancellationToken.None);
        }

        //◆ The lawful state an owner leaves when it died AFTER its own finalization and BEFORE its first
        //◆  publication row, built entirely through the public Record offers with no fault injection: it
        //◆  activates, records a cause carrying its own terminal proposal so a terminal durably latches,
        //◆  records ONE resource sample so a real Evidence stream and prefix exist, closes its recording,
        //◆  finalizes over that exact prefix at the Owed completeness its sample earns, and departs.
        //◇ A sample and NOT a window: a closed capture with no durable Job row is refused at the
        //◇ post-finalization seal, so the sample keeps that separate Record shape out of this measurement
        //◇ while still establishing the non-null Evidence prefix the publication arm needs.
        private static ExecutionFactsOffer FinalizedWithoutPublication(StorageRoot root, ExecutionBinding binding,
            List<IRecordControl> producers)
        {
            ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(producer.Control);
            RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                CancellationToken.None);
            Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
            Committed("activate", producer.Commands.Activate(Activation(binding), Cut(), CancellationToken.None));
            var basis = new TerminalBasis(BasisKind.Lifecycle, Cause);
            Committed("lifecycle", producer.Commands.RecordLifecycle(BoundaryCause(),
                new TerminalProposal(TerminalOutcome.Failed, 1L, Observed(70000000L), basis), Cut(),
                CancellationToken.None));
            Committed("sample", producer.Capture.RecordSample(Sample(), Cut(), CancellationToken.None));
            Committed("close recording", producer.Commands.CloseRecording(
                new RecordingClosure("rc-crash-window", basis, Observed(80000000L)), Cut(),
                CancellationToken.None));
            SourceRead sources = producer.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the producer's source read answered "
                + sources.Status);
            Assert.NotNull(sources.Evidence);
            Committed("finalize", producer.Work.Finalize(new FinalizedFact("final-crash-window", basis,
                sources.Evidence, EvidenceCompleteness.Owed, ObservedEffect.Unknown, Observed(90000000L)),
                Cut(), CancellationToken.None));
            RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the producer did not release both streams: " + closed.Fault);
            return producer;
        }

        //◆ One resource sample of this execution's own series, with only the readings a sampler establishes and
        //◆  the rest declared unavailable. It establishes a real Evidence stream; it closes no capture.
        private static ResourceSample Sample()
        {
            return new ResourceSample("tick-crash-window-1",
                new Measured<double>(Disposition.Unavailable, 0.0),
                new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                new Measured<long>(Disposition.Unavailable, 0L),
                new Measured<long>(Disposition.Unavailable, 0L),
                new Measured<long>(Disposition.Unavailable, 0L),
                ImmutableArray<ProcessResources>.Empty, Observed(60000000L));
        }

        //◆ A passing case removes its own tree only once every owner confirmed its release; anything owed keeps
        //◆  the tree and fails, so leftover native custody is never reported as clean.
        private static void Removed(string owned, List<string> unconfirmed)
        {
            if (unconfirmed.Count == 0)
            {
                try { Directory.Delete(owned, true); }
                catch (IOException failure) { unconfirmed.Add("owned root removal failed: " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { unconfirmed.Add("owned root removal failed: " + failure.Message); }
            }
            if (unconfirmed.Count > 0)
                throw new InvalidOperationException("cleanup was not confirmed; owned inputs are retained at "
                    + owned + ": " + string.Join("; ", unconfirmed));
        }

        //◆ The media surfaces this claim composes without starting any of their native work, and the two global
        //◆  native retirements it owns nothing for. Each answers its own standing truthfully: an unestablished
        //◆  media answer certifies nothing and publishes nothing, and Retired is the honest standing of an owner
        //◆  that never started. None of them can report a success it did not establish.
        private sealed class UnstartedEncoder : IVideoProcessing
        {
            public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
            {
                return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null,
                    VideoPendingReason.Unknown, null, null);
            }

            public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
                CancellationToken cancellation)
            {
                return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null,
                    VideoPendingReason.Unknown, null, null);
            }
        }

        private sealed class UnstartedQualification : IRepresentationQualification
        {
            public QualificationResult QualifyRepresentation(QualificationRequest request,
                CancellationToken cancellation)
            {
                return new QualificationResult(QualificationStatus.Unavailable, QualificationRefusal.None);
            }
        }

        private sealed class UnstartedVideoRetirement : IVideoRetirement
        {
            public VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
            {
                return new VideoRetirement(VideoRetirementStatus.Retired, null, null, null);
            }
        }

        private sealed class UnstartedQualificationRetirement : IQualificationRetirement
        {
            public QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
            {
                return QualificationRetirement.Retired;
            }
        }

        //◆ An assessment this claim never establishes: no completeness is decided here, so nothing is finalized
        //◆  on one, exactly as this case disclosed when it supplied no assessor at all.
        private sealed class UnassessedCompleteness : IEvidenceCompleteness
        {
            public CompletenessAssessment Assess(CompletenessFacts facts)
            {
                return new CompletenessAssessment(EvidenceCompleteness.Owed,
                    ImmutableArray<CoverageItem>.Empty, null);
            }
        }

        //◆ No self identity established for this scope, so this worker names no producer identity of its own
        //◆  and writes none — the honest absence this claim always had, now from a present reader.
        private sealed class NoOwnedSelf : IOwnedProcessRead
        {
            public OwnedMembers ReadMembers(OwnedScope scope)
            {
                return new OwnedMembers(null, ImmutableArray<ProcessRef>.Empty);
            }
        }

        //◆ No clock reading and no process standing established: a fact this worker authors carries no stamp it
        //◆  did not read, and no participant observation is recorded from an unestablished reading.
        private sealed class NoHostReading : IHostObservation
        {
            public ClockReading ReadClock() { return null; }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
                CancellationToken cancellation)
            {
                return new ObserveProcessesResult(ReadingStatus.Unavailable,
                    ImmutableArray<ProcessStanding>.Empty);
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                throw new InvalidOperationException("this claim samples no machine");
            }
        }

        //◆ One established self identity for this scope, which is what lets a pass name an attempt of its own
        //◆  at all. The pid and birth are fixed, so the attempt key this process derives is the same on every
        //◆  pass, exactly as the real reader's own constant self identity makes it.
        private sealed class OwnedSelf : IOwnedProcessRead
        {
            public OwnedMembers ReadMembers(OwnedScope scope)
            {
                return new OwnedMembers(new ProcessRef(7304, Moment(7), scope),
                    ImmutableArray<ProcessRef>.Empty);
            }
        }

        //◆ What is real here: the scratch locator the production WorkFiles named, the file this producer
        //◆  actually writes at it, and the content binding of exactly those bytes. The real no-replace
        //◆  publication then moves that real file, so what recovery records names bytes that stand on disk.
        //◆ What is NOT real: the encode. No frame is read and no media timeline is produced, so a Verified
        //◆  answer certifies only that these known bytes were written where the encoder's output would go.
        //◆ The one named job of the one named execution answers the exact shape the real encoder answers for an
        //◆  attempt whose own session reached a terminal ending: Pending with that reason, no verified output, no
        //◆  irrecoverable cause, and the scratch disposition the case states. Every other request is encoded.
        //◇ The scratch disposition is the case's, not derived here: an ended attempt establishes its own
        //◇ absence while an owed native tail keeps its partial file, and a port that chose one for the other
        //◇ would offer a stimulus the real producer never answers.
        private sealed class EndsOneAttemptThenEncodes : IVideoProcessing
        {
            private readonly List<ProcessVideoRequest> _asked = new List<ProcessVideoRequest>();
            private string _endedExecution;
            private string _ended;
            private VideoPendingReason _reason = VideoPendingReason.Unknown;
            private CleanupOutcome _scratch = CleanupOutcome.Remaining;

            //◆ The exact media requests this pass made, in order.
            internal IList<ProcessVideoRequest> Asked { get { return _asked; } }

            internal int Verifications { get; private set; }

            //◆ The ONE job of the ONE execution whose attempt answers an ended session, with the reason and
            //◆  scratch disposition that ending carries, on every call for that pair.
            //◇ Both keys are needed: a job id is a digest of profile, clock domain and window ids and never of
            //◇ the execution, so another execution's same window forms the very same job id.
            internal void Ends(ExecutionBinding binding, string jobId, VideoPendingReason reason,
                CleanupOutcome scratch)
            {
                _endedExecution = binding.ExecutionId;
                _ended = jobId;
                _reason = reason;
                _scratch = scratch;
            }

            public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
            {
                if (request == null || request.Binding == null || request.Job == null
                    || string.IsNullOrEmpty(request.ScratchLocator))
                    return new VideoProcessingAnswer(VideoProcessingStatus.Refused, null,
                        VideoPendingReason.None, null, null);
                this._asked.Add(request);
                if (string.Equals(request.Binding.ExecutionId, _endedExecution, StringComparison.Ordinal)
                    && string.Equals(request.Job.JobId, _ended, StringComparison.Ordinal))
                    return new VideoProcessingAnswer(VideoProcessingStatus.Pending, null, _reason, null, _scratch);
                File.WriteAllBytes(request.ScratchLocator, KnownBytes);
                return new VideoProcessingAnswer(VideoProcessingStatus.Verified,
                    new VerifiedVideoCandidate(request.ScratchLocator, Bound(KnownBytes)),
                    VideoPendingReason.None, null, null);
            }

            //◆ Reached only where a deletion would otherwise stand on an accepted output. Unavailable is an
            //◆  UNESTABLISHED answer, so it withdraws no accepted completion's authority and no removal
            //◆  follows from it; the count is the only claim.
            public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request,
                CancellationToken cancellation)
            {
                this.Verifications++;
                return new VideoProcessingAnswer(VideoProcessingStatus.Unavailable, null,
                    VideoPendingReason.Unknown, null, null);
            }
        }

        //◆ The content identity of exactly the bytes this producer wrote, so the record names what stands.
        private static ContentBinding Bound(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var text = new char[hash.Length * 2];
                const string digits = "0123456789abcdef";
                for (int i = 0; i < hash.Length; i++)
                {
                    text[2 * i] = digits[hash[i] >> 4];
                    text[2 * i + 1] = digits[hash[i] & 0xF];
                }
                return new ContentBinding(bytes.Length, new string(text));
            }
        }

        //◆ The one arrangement the sibling-release Fact and its retention control share: a real storage root
        //◆  holding two departed executions, the real worker offer over it, and the media port they script.
        private sealed class TwoJobRoot
        {
            internal TwoJobRoot(string owned, string rootPath, StorageRoot root, ExecutionBinding target,
                ExecutionBinding laterPage, ExecutionFactsOffer targetRecord, ExecutionFactsOffer laterRecord,
                List<IRecordControl> producers, WorkerObligationsOffer worker,
                EndsOneAttemptThenEncodes media)
            {
                Owned = owned;
                RootPath = rootPath;
                Root = root;
                Target = target;
                LaterPage = laterPage;
                TargetRecord = targetRecord;
                LaterRecord = laterRecord;
                Producers = producers;
                Worker = worker;
                Media = media;
            }

            internal string Owned { get; }
            internal string RootPath { get; }
            internal StorageRoot Root { get; }
            //◆ The execution with TWO closed jobs, which is also the kicked target of every pass and, because
            //◆  its own identity is the ordinally smaller one, the only name on page zero.
            internal ExecutionBinding Target { get; }
            //◆ The independent execution with one job, reached only on the pass its own later page comes up.
            internal ExecutionBinding LaterPage { get; }
            internal ExecutionFactsOffer TargetRecord { get; }
            internal ExecutionFactsOffer LaterRecord { get; }
            internal List<IRecordControl> Producers { get; }
            internal WorkerObligationsOffer Worker { get; }
            internal EndsOneAttemptThenEncodes Media { get; }
        }

        //◆ Two real departed executions of one real storage root, the two-job one ordinally first so the real
        //◆  folder paging genuinely puts the other on a LATER page, and the real worker offer over both.
        //◆ The exclusion directory is a SIBLING of the storage root, not the root itself, because this claim
        //◆  drives the dispatcher: its own lock files must not be observable as execution folders.
        //◇ Which binding is which is read from the identities themselves rather than chosen: the ids are
        //◇ digests of their invocations, so the ordinal order the real enumeration pages by is not a name this
        //◇ case can pick, and page zero holding exactly the target is established rather than assumed.
        private static TwoJobRoot Prepared()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "sibling-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding one = ExecutionIdentity.BindInvocation(root, "invocation-sibling-" + Token());
            ExecutionBinding other = ExecutionIdentity.BindInvocation(root, "invocation-later-" + Token());
            bool oneIsFirst = string.CompareOrdinal(one.ExecutionId, other.ExecutionId) < 0;
            ExecutionBinding target = oneIsFirst ? one : other;
            ExecutionBinding laterPage = oneIsFirst ? other : one;
            var producers = new List<IRecordControl>();
            try
            {
                //◆ Two non-overlapping windows of one domain and profile, so the real shared union forms TWO
                //◆  jobs of this one execution; the independent execution forms one.
                ExecutionFactsOffer targetRecord = DepartedWithWindows(root, target, producers,
                    Window(FirstWindowId, 100L, 600L), Window(SecondWindowId, 900L, 1400L));
                ExecutionFactsOffer laterRecord = DepartedWithWindows(root, laterPage, producers,
                    Window(FirstWindowId, 100L, 600L));
                var media = new EndsOneAttemptThenEncodes();
                ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
                var options = new WorkerOptions(root, Path.Combine(owned, "exclusion"), 1, null,
                    TimeProvider.System);
                WorkerObligationsOffer worker = ExecutionObligationsBox.CreateWorker(options, facts.Courses,
                    facts.Read, facts.Outcome, CaptureBox.CreateWindowUnion(),
                    CaptureBox.CreateCleanup(new CaptureOptions(root, TimeProvider.System)), media,
                    new UnstartedVideoRetirement(), new UnstartedQualification(),
                    new UnstartedQualificationRetirement(), new UnassessedCompleteness(),
                    new OwnedSelf(), new NoHostReading());
                Assert.NotNull(worker.Recovery);
                Assert.NotNull(worker.Dispatch);
                return new TwoJobRoot(owned, rootPath, root, target, laterPage, targetRecord, laterRecord,
                    producers, worker, media);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Closed(producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("this arrangement was not built; its owned inputs are retained at "
                    + owned, errors);
            }
        }

        //◆ One real bounded dispatch pass of this root, with the two-job execution as its kicked target, so the
        //◆  target is attempted before the page and skipped inside it exactly as the shipping worker's is.
        private static DispatchSummary Swept(TwoJobRoot prepared)
        {
            DispatchSummary summary = prepared.Worker.Dispatch.RunDispatch(
                new RunDispatchRequest(prepared.Target, Cut()), CancellationToken.None);
            Assert.NotNull(summary);
            return summary;
        }

        //◆ Owner-first cleanup for the two dispatcher cases: the recovery courses, then the dispatcher's own
        //◆  Run and Waiter exclusion handles, then every producer course with its answer observed.
        //◇ The dispatcher keeps its Run place between passes, so its own retirement is the only call that gives
        //◇ it back and it is attempted whatever the body reached; closing handles already closed is Retired.
        private static List<string> Released(TwoJobRoot prepared, bool retired)
        {
            var failures = new List<string>();
            if (!retired)
            {
                try
                {
                    ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                    if (closed.Status != ReconcileStatus.Settled)
                        failures.Add("recovery retirement answered " + closed.Status + ": " + closed.Reason);
                }
                catch (Exception failure) { failures.Add("recovery retirement threw: " + failure.Message); }
            }
            try
            {
                ReaderCloseAnswer given = prepared.Worker.DispatchRetirement.Retire(Cut(),
                    CancellationToken.None);
                if (given.Status != ReaderCloseStatus.Retired)
                    failures.Add("dispatch retirement answered " + given.Status + "/" + given.Fault);
            }
            catch (Exception failure) { failures.Add("dispatch retirement threw: " + failure.Message); }
            failures.AddRange(Closed(prepared.Producers));
            return failures;
        }

        //◆ Every producer course closed on its own terms, with what stays owed named rather than swallowed.
        private static List<string> Closed(List<IRecordControl> producers)
        {
            var failures = new List<string>();
            foreach (IRecordControl course in producers)
            {
                try
                {
                    RecordCloseAnswer closed = course.Close(Cut(), CancellationToken.None);
                    if (!closed.CommandsClosed || !closed.EvidenceClosed)
                        failures.Add("a producer course close left " + closed.Fault);
                }
                catch (Exception failure) { failures.Add("a producer course close threw: " + failure.Message); }
            }
            return failures;
        }

        //◆ The body already failed, so its raw inputs are kept and both errors are reported together; every
        //◆  owner is still given its chance to hand native custody back first.
        private static Exception Reported(TwoJobRoot prepared, bool retired, Exception primary)
        {
            var errors = new List<Exception> { primary };
            List<string> owed = Released(prepared, retired);
            if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
            return new AggregateException("the case failed; its owned inputs are retained at " + prepared.Owned,
                errors);
        }

        //◆ A passing case releases every owner and only then removes its own tree; an unconfirmed release keeps
        //◆  the tree and fails, so leftover native custody is never reported as clean.
        private static void Discarded(TwoJobRoot prepared, bool retired)
        {
            List<string> unconfirmed = Released(prepared, retired);
            if (unconfirmed.Count == 0)
            {
                try { Directory.Delete(prepared.Owned, true); }
                catch (IOException failure) { unconfirmed.Add("owned root removal failed: " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { unconfirmed.Add("owned root removal failed: " + failure.Message); }
            }
            if (unconfirmed.Count > 0)
                throw new InvalidOperationException("cleanup was not confirmed; owned inputs are retained at "
                    + prepared.Owned + ": " + string.Join("; ", unconfirmed));
        }

        //◆ The JobId of the one rebuilt job whose own window set names that exact window, so a case addresses a
        //◆  job by the window it was built from rather than by a derived identity it would have to reproduce.
        private static string JobNaming(VideoJob[] jobs, string windowId)
        {
            var named = new List<string>();
            for (int at = 0; at < jobs.Length; at++)
                if (!jobs[at].WindowIds.IsDefault && jobs[at].WindowIds.Contains(windowId))
                    named.Add(jobs[at].JobId);
            return Assert.Single(named);
        }

        //◆ The JobIds this media port was asked for, in order.
        private static string[] AskedJobs(EndsOneAttemptThenEncodes media)
        {
            var ids = new string[media.Asked.Count];
            for (int at = 0; at < ids.Length; at++) ids[at] = media.Asked[at].Job.JobId;
            return ids;
        }

        //◆ Every Job, JobProgress, QualifiedArtifact and InputAbsence row this execution's real evidence stream
        //◆  now holds, each read back through the record's own source read and evidence reader in appended
        //◆  order, with that reader's own release observed.
        private static List<RecordedEvidence> EvidenceRows(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            SourceRead sources = facts.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
            Assert.True(sources.Status == RecordReadStatus.Read, "the record's source read answered "
                + sources.Status);
            var rows = new List<RecordedEvidence>();
            if (sources.Evidence == null) return rows;
            RecordReadStatus opened = facts.Read.OpenEvidence(root, sources.Evidence, out IEvidenceFactReader reader,
                out _, out _, Cut(), CancellationToken.None);
            Assert.True(opened == RecordReadStatus.Read, "the record's evidence reader answered " + opened);
            try
            {
                while (true)
                {
                    EvidencePage page = reader.ReadNext(1, sources.Evidence.End, Cut(), CancellationToken.None);
                    if (page == null || page.Facts.IsDefault) break;
                    for (int at = 0; at < page.Facts.Length; at++)
                        if (page.Facts[at] != null) rows.Add(page.Facts[at]);
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer released = reader.Close(Cut(), CancellationToken.None);
                Assert.True(released.Status == ReaderCloseStatus.Retired,
                    "this case's evidence reader was not released: " + released.Status);
            }
            return rows;
        }

        private static VideoJob[] JobsOf(ExecutionFactsOffer facts, StorageRoot root, ExecutionBinding binding)
        {
            var found = new List<VideoJob>();
            foreach (RecordedEvidence row in EvidenceRows(facts, root, binding))
                if (row.Kind == EvidenceFactKind.Job && row.Job != null) found.Add(row.Job);
            return found.ToArray();
        }

        private static JobProgress[] ProgressOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<JobProgress>();
            foreach (RecordedEvidence row in EvidenceRows(facts, root, binding))
                if (row.Kind == EvidenceFactKind.JobProgress && row.JobProgress != null)
                    found.Add(row.JobProgress);
            return found.ToArray();
        }

        private static QualifiedArtifact[] ArtifactsOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<QualifiedArtifact>();
            foreach (RecordedEvidence row in EvidenceRows(facts, root, binding))
                if (row.Kind == EvidenceFactKind.QualifiedArtifact && row.Artifact != null)
                    found.Add(row.Artifact);
            return found.ToArray();
        }

        private static InputAbsence[] AbsencesOf(ExecutionFactsOffer facts, StorageRoot root,
            ExecutionBinding binding)
        {
            var found = new List<InputAbsence>();
            foreach (RecordedEvidence row in EvidenceRows(facts, root, binding))
                if (row.Kind == EvidenceFactKind.InputAbsence && row.InputAbsence != null)
                    found.Add(row.InputAbsence);
            return found.ToArray();
        }

        //◆ One real live producer of this execution carrying exactly the accepted windows it was given: it
        //◆  activates, records its own boundary cause and each window, closes its capture over all of them and
        //◆  departs by releasing both streams. It defines no job, so recovery is the first writer to form one.
        private static ExecutionFactsOffer DepartedWithWindows(StorageRoot root, ExecutionBinding binding,
            List<IRecordControl> producers, params WindowFact[] windows)
        {
            ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(producer.Control);
            RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                CancellationToken.None);
            Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
            Committed("activate", producer.Commands.Activate(Activation(binding), Cut(), CancellationToken.None));
            Committed("lifecycle", producer.Commands.RecordLifecycle(BoundaryCause(), null, Cut(),
                CancellationToken.None));
            var named = new string[windows.Length];
            for (int at = 0; at < windows.Length; at++)
            {
                Committed("window", producer.Capture.RecordWindow(windows[at], Cut(), CancellationToken.None));
                named[at] = windows[at].WindowId;
            }
            Committed("close capture", producer.Capture.CloseCapture(new CaptureClosure("cc-sibling", 1L,
                Observed(700L), CaptureClosureReason.Deadline, ImmutableArray.Create(named),
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty), Cut(), CancellationToken.None));
            RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the producer did not release both streams: " + closed.Fault);
            return producer;
        }

        //◆ One accepted boundary window of this execution's own domain and profile over an exact source
        //◆  interval, promising an established EMPTY frame set so nothing of it is ever reclaimable.
        private static WindowFact Window(string windowId, long from, long to)
        {
            return new WindowFact(windowId, null, TriggerClass.ExecutionTimeout, Video(), "profile-digest-held",
                Observed(from), Observed(to), false, Observed(from), ImmutableArray<FrameReference>.Empty,
                ImmutableArray<MissingExtent>.Empty, Cause);
        }

        //◆ One real live producer of this execution: it activates, records its own boundary cause and one window,
        //◆ closes its capture over exactly that window and departs by releasing both streams. It defines no job, so
        //◆ recovery is the first writer to form one. Its course is tracked before any acquisition.
        private static ExecutionFactsOffer Departed(StorageRoot root, ExecutionBinding binding,
            List<IRecordControl> producers, out long commandsEnd)
        {
            ExecutionFactsOffer producer = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            producers.Add(producer.Control);
            RecordOpenAnswer opened = producer.Control.Open(binding, RecordOpenPurpose.Live, Cut(),
                CancellationToken.None);
            Assert.True(opened.Status == RecordOpenStatus.Opened, "the producer's open answered " + opened.Status);
            Committed("activate", producer.Commands.Activate(Activation(binding), Cut(), CancellationToken.None));
            Committed("lifecycle", producer.Commands.RecordLifecycle(BoundaryCause(), null, Cut(),
                CancellationToken.None));
            Committed("window", producer.Capture.RecordWindow(Window(WindowId, 100L, 600L), Cut(),
                CancellationToken.None));
            Committed("close capture", producer.Capture.CloseCapture(new CaptureClosure("cc-held-course", 1L,
                Observed(700L), CaptureClosureReason.Deadline, ImmutableArray.Create(WindowId),
                ImmutableArray<string>.Empty, ImmutableArray<string>.Empty), Cut(), CancellationToken.None));
            SourceRead published = producer.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
            Assert.True(published.Status == RecordReadStatus.Read, "the producer's source read answered "
                + published.Status);
            commandsEnd = published.Commands.End;
            RecordCloseAnswer closed = producer.Control.Close(Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed,
                "the producer did not release both streams: " + closed.Fault);
            return producer;
        }

        //◆ One pass that folded and rebuilt truthfully and then answered Pending for the arm this composition
        //◆ omits, with its retained course disclosed. A failure carries the pass's own reason.
        private static void PendingWithCustody(string execution, ReconcileAnswer answer)
        {
            Assert.NotNull(answer);
            Assert.True(answer.Status == ReconcileStatus.Pending && answer.NativeCustodyOwed,
                execution + "'s pass answered " + answer.Status + ", NativeCustodyOwed=" + answer.NativeCustodyOwed
                    + ": " + answer.Reason);
        }

        //◆ The single file of exactly this length beneath the case's own storage root. The real record created it
        //◆ and the length is its own published prefix end; an absent or ambiguous match fails the case.
        private static string SoleFileOfLength(string rootPath, long length)
        {
            var matched = new List<string>();
            foreach (string path in Directory.GetFiles(rootPath, "*", SearchOption.AllDirectories))
                if (new FileInfo(path).Length == length) matched.Add(path);
            Assert.Single(matched);
            return matched[0];
        }

        private static string[] Executions(ImmutableArray<ExecutionBinding> bindings)
        {
            var ids = new string[bindings.Length];
            for (int at = 0; at < bindings.Length; at++) ids[at] = bindings[at].ExecutionId;
            return ids;
        }

        private static void Committed(string step, FactWriteAnswer answer)
        {
            Assert.True(answer.Status == FactWriteStatus.Committed,
                "the real record did not commit " + step + ": " + answer.Status + "/" + answer.Fault);
        }

        //◆ One fully established activation of this execution, owing the per-run resource series and a failure
        //◆ video for an execution timeout, so its closed window forms a job.
        private static ActivationSnapshot Activation(ExecutionBinding binding)
        {
            PolicyTerms terms = new PolicyTerms(EvidenceSettingsSchema.Current, ImmutableArray.Create(
                    new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                    Video()),
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L,
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368L, 0L,
                    TimeSpan.FromSeconds(5), 64),
                new VideoSpecification(1280, 720, 4, 1200000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            return new ActivationSnapshot(binding, "invocation-held-course",
                new ExternalReferences("run-held-course", "SuiteBox.HeldCourse", "attempt-1"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, false),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-held-course", terms,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(880000000L, ClockDomain, TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(8), "runtime-host"),
                new ParticipantIdentity(915, Moment(8), "runner"),
                Observed(12000000L), 1L, "meaning-held-course");
        }

        //◆ One recorded execution deadline owning no command: the boundary cause the window was observed for.
        private static LifecycleFact BoundaryCause()
        {
            return new LifecycleFact(Cause, LifecycleFactKind.Deadline, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                null, Observed(70000000L), null, null, OwnClosureScope.None, null, null, 1L);
        }

        private static EvidenceObligation Video()
        {
            return new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required,
                TriggerClass.ExecutionTimeout);
        }

        private static ObservationTime Observed(long tick)
        {
            return new ObservationTime(ClockDomain, true, tick, tick + 3, Disposition.Observed, Moment(9),
                Moment(10), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        private static DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 11, 3, hour, 30, 0, 0, TimeSpan.Zero);
        }

        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), Budget); }

        private static string Token() { return Guid.NewGuid().ToString("N"); }
    }
}
