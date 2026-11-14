//◆ Scope: Checks what a recovery pass does with its record course through the real Record.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    //◆ Scope:        Checks what a recovery pass does with its record course through the real Record: it gives the
    //◆               course back at each pass boundary, asks media only with no course held, writes a lost
    //◆               acknowledgement again, and leaves an owed read cursor to retirement.
    public sealed partial class RecordedWorkRecoveryTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the spent-cut pass a few seconds.
        //◇   Because:    Its open and fold must reach the job definition first, also on a loaded host.
        private static readonly TimeSpan SpentBudget = TimeSpan.FromSeconds(5);

        //◆ Scope:
        //◆   Covers:     Each media request of the real dispatcher's passes, probed from inside the media call by
        //◆               the real deny-writer read of both executions' own files, and each job's verified
        //◆               candidate published on a later pass without a second encode.
        //◆   Excludes:   Native encoding and the later page's own progress beyond its probe.
        [Fact]
        public void Recovery_AsksMediaOnlyWhileItHoldsNoCourse_AndPublishesEachVerifiedCandidateWithoutASecondEncode()
        {
            TwoJobRoot prepared = Prepared();
            bool retired = false;
            try
            {
                var probed = new List<string>();
                prepared.Media.Probe = () => probed.Add(
                    Exclusion(prepared, prepared.Target, prepared.TargetRecord).Status + "/"
                    + Exclusion(prepared, prepared.LaterPage, prepared.LaterRecord).Status);
                for (int sweep = 0; sweep < 8 && CompletedOf(prepared) < 2; sweep++) Swept(prepared);

                Assert.NotEmpty(probed);
                foreach (string seen in probed)
                    Assert.True(seen == "WriterExcluded/WriterExcluded", "a media call was made while a course"
                        + " of this worker was held (target/later page): " + string.Join(", ", probed));
                Assert.Equal(2, CompletedOf(prepared));
                Assert.Equal(2, ArtifactsOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                List<string> asked = AskedOf(prepared.Media, prepared.Target);
                Assert.Equal(2, asked.Count);
                Assert.NotEqual(asked[0], asked[1]);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     The media gate across courses: while the kicked target's close is unobserved, the later
        //◆               page's deferred encode is not asked; once that close is confirmed it is.
        //◆   Excludes:   Native encoding and what the target owes beyond its close.
        [Fact]
        public void Recovery_AsksNoMediaWhileAnEarlierCoursesCloseIsUnobserved_AndAsksItOnceThatCloseIsConfirmed()
        {
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(courses: real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                replies.HoldClose(prepared.Target);
                for (int sweep = 0; sweep < 6; sweep++) Swept(prepared);
                Assert.True(AskedOf(prepared.Media, prepared.LaterPage).Count == 0, "the later page's encoder was"
                    + " asked while the target's course was still held");
                Assert.True(replies.WithheldCloses > 0, "the target's close was never asked");
                Assert.NotEmpty(JobsOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));

                replies.ReleaseClose();
                for (int sweep = 0; sweep < 4 && AskedOf(prepared.Media, prepared.LaterPage).Count == 0; sweep++)
                    Swept(prepared);
                Assert.NotEmpty(AskedOf(prepared.Media, prepared.LaterPage));

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
            }
            catch (Exception primary)
            {
                if (replies != null) replies.ReleaseClose();
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     A lost acknowledgement of the first artifact write, landed or not: the retained artifact
        //◆               and completion are written again on a later pass, with no second encode and no
        //◆               verification of the published output.
        //◆   Excludes:   Native encoding and the later page's own progress.
        [Fact]
        public void Recovery_RetriesALostArtifactAcknowledgementThatDidNotLand_WithoutASecondEncode()
        {
            LostArtifactRetried(false);
        }

        [Fact]
        public void Recovery_RetriesALostArtifactAcknowledgementThatLanded_WithoutASecondEncodeOrAVerification()
        {
            LostArtifactRetried(true);
        }

        private static void LostArtifactRetried(bool lands)
        {
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(courses: real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                Swept(prepared);
                replies.LoseNextArtifact(lands);
                for (int sweep = 0; sweep < 8 && CompletedOf(prepared) < 2; sweep++) Swept(prepared);

                Assert.Equal(1, replies.LostArtifacts);
                List<string> asked = AskedOf(prepared.Media, prepared.Target);
                Assert.True(asked.Count == 2 && asked[0] != asked[1], "each job must be encoded once: "
                    + string.Join(", ", asked));
                Assert.Equal(0, prepared.Media.Verifications);
                Assert.Equal(2, CompletedOf(prepared));
                Assert.Equal(2, ArtifactsOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Scope:
        //◆   Covers:     A pass that opened its course and ends at its first job definition on an answer other than
        //◆               Pending: a scripted Unavailable write, the real write after the pass's own cut is spent, and
        //◆               the real write after its request is withdrawn. Right after it returns, no native custody is
        //◆               disclosed and the real deny-writer read of the origin's own file acquires its writer
        //◆               exclusion. The next pass reopens, folds afresh and defines both jobs.
        //◆   Excludes:   Media and the later page, which these direct passes never reach.
        [Fact]
        public void Recovery_GivesItsCourseBack_WhenAJobDefinitionAnswersUnavailable()
        {
            GivenBackAtAJobDefinition(ReconcileStatus.Unavailable);
        }

        [Fact]
        public void Recovery_GivesItsCourseBack_WhenItsCutIsSpentBeforeAJobDefinition()
        {
            GivenBackAtAJobDefinition(ReconcileStatus.Expired);
        }

        [Fact]
        public void Recovery_GivesItsCourseBack_WhenItsRequestIsWithdrawnBeforeAJobDefinition()
        {
            GivenBackAtAJobDefinition(ReconcileStatus.Cancelled);
        }

        private static void GivenBackAtAJobDefinition(ReconcileStatus ending)
        {
            RecordReplies replies = null;
            TwoJobRoot prepared = Prepared(courses: real => replies = new RecordReplies(real));
            bool retired = false;
            try
            {
                using (var withdrawn = new CancellationTokenSource())
                {
                    bool reached = false;
                    replies.Defining = asked =>
                    {
                        reached = true;
                        if (ending == ReconcileStatus.Unavailable)
                            return new FactWriteAnswer(FactWriteStatus.Unavailable, RecordFault.Unestablished, null);
                        if (ending == ReconcileStatus.Cancelled) withdrawn.Cancel();
                        else Spent(asked);
                        return null;
                    };
                    var cut = new MonotonicCut(TimeProvider.System.GetTimestamp(),
                        ending == ReconcileStatus.Expired ? SpentBudget : Budget);
                    ReconcileAnswer ended = prepared.Worker.Recovery.ReconcileExecution(
                        new ReconcileRequest(prepared.Target, null, cut), withdrawn.Token);
                    Assert.True(reached, "the pass reached no job definition: " + ended.Status + ": " + ended.Reason);
                    Assert.True(ended.Status == ending && !ended.NativeCustodyOwed, "the pass answered "
                        + ended.Status + ", NativeCustodyOwed=" + ended.NativeCustodyOwed + ": " + ended.Reason);
                }
                Assert.Empty(prepared.Worker.Recovery.ReadRetainedBindings());
                //◆ BoundInference:
                //◆   From:       WriterExcluded on the origin's own file right after a pass that ended on this answer.
                //◆   Warrants:   The pass gave its course back at its own boundary.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);
                Assert.Empty(JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target));

                ReconcileAnswer reopened = prepared.Worker.Recovery.ReconcileExecution(
                    new ReconcileRequest(prepared.Target, null, Cut()), CancellationToken.None);
                Assert.True(reopened.Status == ReconcileStatus.Pending, "the reopened pass answered "
                    + reopened.Status + ": " + reopened.Reason);
                Assert.Equal(2, JobsOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);

                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.Equal(ReconcileStatus.Settled, closed.Status);
            }
            catch (Exception primary)
            {
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Duty:
        //◆   Actor:      The case, inside the pass.
        //◆   Do:         Wait until the pass's own cut has ended, so the real write that follows meets a spent cut.
        private static void Spent(MonotonicCut cut)
        {
            long waiting = TimeProvider.System.GetTimestamp();
            while (cut.End(TimeProvider.System.GetElapsedTime(cut.EntryTimestamp), false) == CutEnd.None)
            {
                if (TimeProvider.System.GetElapsedTime(waiting) > ProgressBound)
                    throw new TimeoutException("the pass's cut did not end within " + ProgressBound);
                Thread.Sleep(10);
            }
        }

        //◆ Scope:
        //◆   Covers:     One worker whose kicked execution keeps a read cursor with an unobserved close, beside a
        //◆               later execution whose video that hold postpones. Its censuses end blocked with nothing
        //◆               pending, also once the read has ended, and its retirement closes the held writer with
        //◆               nothing completed or reclaimed. A later worker composed the supported way then takes both
        //◆               courses, completes their video and reclaims their frames.
        //◆   Excludes:   The worker's process, its exit code and its pacing, which WorkerCourse, ProcessExit and
        //◆               RuntimeCommandEntry own. A real stalled read: the cursor's close is held by the substitute.
        //◇ CiteReliedOnFact:
        //◇   Source:     WorkerCourse.Drain, ProcessExit.AwaitRetirement and RuntimeCommandEntry.RunWorker.
        //◇   Fact:       The case proves the writer was held, is excluded after retirement, the exact video and
        //◇               frames stay owed, and a later composed worker finishes both courses. The worker's exit code 1
        //◇               is traced from the source (WorkerCourse returns Unavailable for a complete trustworthy
        //◇               blocked census with nothing pending; RunWorker waits for ProcessExit in its finally and
        //◇               returns 1 when the drain was Unavailable and every owner's retirement completed without a
        //◇               confirmed retirement failure, which includes owners beyond the two exercised here). It is
        //◇               not a measured process exit.
        [Fact]
        public void Recovery_LeavesAnOwedReadCursorToRetirement_ThenALaterWorkerFinishesBothCourses()
        {
            OwesOneEvidenceClose stalled = null;
            TwoJobRoot prepared = Prepared(reads: inner => stalled = new OwesOneEvidenceClose(inner), framed: true);
            stalled.Hold(prepared.Target);
            bool retired = false;
            WorkerObligationsOffer successor = null;
            bool successorRetired = false;
            try
            {
                string seen;
                Assert.True(Blocked(prepared, 4, out seen), "the first worker's censuses never ended blocked with"
                    + " nothing pending: " + seen);
                Assert.Equal(1, stalled.Owed);
                Assert.Empty(prepared.Media.Asked);
                //◆ BoundInference:
                //◆   From:       A later census still blocked after the stalled read ended, with the kicked
                //◆               execution's writer still held.
                //◆   Warrants:   No ordinary pass closes that cursor. Only retirement does.
                stalled.Ease();
                Assert.True(Blocked(prepared, 1, out seen), "the census after the read ended was not blocked: "
                    + seen);
                Assert.Equal(ReleaseReadStatus.Busy, Exclusion(prepared).Status);

                Assert.Equal(ReaderCloseStatus.Retired,
                    prepared.Worker.DispatchRetirement.Retire(Cut(), CancellationToken.None).Status);
                ReconcileAnswer closed = prepared.Worker.Recovery.Retire(Cut(), CancellationToken.None);
                retired = true;
                Assert.True(closed.Status == ReconcileStatus.Settled && !closed.NativeCustodyOwed,
                    "the first worker's retirement answered " + closed.Status + ": " + closed.Reason);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, Exclusion(prepared).Status);
                Assert.Empty(prepared.Media.Asked);
                //◆ Invariant:    The first worker leaves the accepted video and its frames owed.
                foreach (ExecutionBinding binding in new[] { prepared.Target, prepared.LaterPage })
                {
                    ExecutionFactsOffer record = binding == prepared.Target ? prepared.TargetRecord
                        : prepared.LaterRecord;
                    Assert.Empty(ProgressOf(record, prepared.Root, binding));
                    Assert.Empty(ArtifactsOf(record, prepared.Root, binding));
                    Assert.Empty(AbsencesOf(record, prepared.Root, binding));
                    Assert.Equal(binding == prepared.Target ? 2 : 1, Frames(prepared, binding).Length);
                }

                var media = new EndsOneAttemptThenEncodes();
                successor = Successor(prepared, media);
                for (int at = 0; at < 24 && Completed(prepared) < 3; at++)
                    successor.Dispatch.RunDispatch(new RunDispatchRequest(prepared.Target, Cut()),
                        CancellationToken.None);
                Assert.Equal(3, Completed(prepared));
                Assert.Equal(3, media.Asked.Count);
                for (int at = 0; at < 8 && (Frames(prepared, prepared.Target).Length > 0
                    || Frames(prepared, prepared.LaterPage).Length > 0); at++)
                    successor.Dispatch.RunDispatch(new RunDispatchRequest(prepared.Target, Cut()),
                        CancellationToken.None);
                Assert.Empty(Frames(prepared, prepared.Target));
                Assert.Empty(Frames(prepared, prepared.LaterPage));
                Assert.Equal(2, AbsencesOf(prepared.TargetRecord, prepared.Root, prepared.Target).Length);
                Assert.Single(AbsencesOf(prepared.LaterRecord, prepared.Root, prepared.LaterPage));

                List<string> ended = Retired(successor);
                successorRetired = true;
                Assert.True(ended.Count == 0, string.Join("; ", ended));
            }
            catch (Exception primary)
            {
                if (successor != null && !successorRetired) Retired(successor);
                stalled.Ease();
                throw Reported(prepared, retired, primary);
            }
            Discarded(prepared, retired);
        }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Sweep whole censuses as WorkerCourse does, and report whether one ended with blocked work,
        //◆               no pending work and no partial or expired page.
        private static bool Blocked(TwoJobRoot prepared, int censuses, out string seen)
        {
            var told = new List<string>();
            for (int census = 0; census < censuses; census++)
            {
                int pending = 0;
                bool blocked = false;
                bool untrusted = false;
                for (int page = 0; page < 8; page++)
                {
                    DispatchSummary pass = Swept(prepared);
                    told.Add(pass.Standing + "/" + pass.Pending + (pass.Partial ? "/partial" : ""));
                    if (pass.Partial || pass.Standing == DispatchStanding.Expired) untrusted = true;
                    pending += pass.Pending;
                    if (pass.Standing == DispatchStanding.Unavailable) blocked = true;
                    if (pass.TraversalComplete) break;
                }
                if (blocked && !untrusted && pending == 0)
                {
                    seen = string.Join(" ", told);
                    return true;
                }
            }
            seen = string.Join(" ", told);
            return false;
        }

        //◆ Scope:
        //◆   Covers:     A pass that opened its course beside a torn Evidence tail and whose acquisition of the
        //◆               existing Evidence answers Busy. Right after it returns, no native custody is disclosed, the
        //◆               real deny-writer read of the origin's own file acquires its writer exclusion and the torn
        //◆               bytes stand untouched. The next pass reopens, acquires and preserves the accepted prefix.
        //◆   Excludes:   A real competing Evidence holder. The Busy acquisition is scripted.
        [Fact]
        public void Recovery_GivesItsCourseBack_WhenItsEvidenceAcquisitionAnswersBusy_ThenTheNextPassAcquiresIt()
        {
            string owned = Path.Combine(Path.GetTempPath(), "mi31-box", "torn-busy-" + Token());
            string rootPath = Path.Combine(owned, "origin");
            Directory.CreateDirectory(rootPath);
            var root = new StorageRoot(rootPath);
            ExecutionBinding binding = ExecutionIdentity.BindInvocation(root, "invocation-torn-busy-" + Token());
            var producers = new List<IRecordControl>();
            IRecovery recovery = null;
            try
            {
                ExecutionFactsOffer record = Departed(root, binding, producers, out _);
                SourceRead accepted = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);
                string evidencePath = SoleFileOfLength(rootPath, accepted.Evidence.End);
                using (var tail = new FileStream(evidencePath, FileMode.Append, FileAccess.Write, FileShare.None))
                    tail.WriteByte(0);

                RecordReplies replies = null;
                recovery = Worker(root, rootPath, Path.Combine(owned, "published"),
                    real => replies = new RecordReplies(real));
                replies.Acquisition = RecordOpenStatus.Busy;
                ReconcileAnswer busy = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(busy.Status == ReconcileStatus.Busy && !busy.NativeCustodyOwed, "the busy pass answered "
                    + busy.Status + ", NativeCustodyOwed=" + busy.NativeCustodyOwed + ": " + busy.Reason);
                Assert.Null(replies.Acquisition);
                Assert.Empty(recovery.ReadRetainedBindings());
                //◆ BoundInference:
                //◆   From:       WriterExcluded on the origin's own file right after a pass that ended Busy.
                //◆   Warrants:   The pass gave its course back at its own boundary.
                Assert.Equal(ReleaseReadStatus.WriterExcluded, record.Read.ReadReleasedHandoff(binding,
                    accepted.Commands, Cut(), CancellationToken.None).Status);
                Assert.Equal(accepted.Evidence.End + 1, new FileInfo(evidencePath).Length);

                ReconcileAnswer repaired = recovery.ReconcileExecution(new ReconcileRequest(binding, null, Cut()),
                    CancellationToken.None);
                Assert.True(repaired.Status == ReconcileStatus.Pending,
                    "the reopened pass answered " + repaired.Status + ": " + repaired.Reason);
                SourceRead readback = record.Read.ReadSources(root, binding, Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, readback.Status);
                Assert.Equal(accepted.Evidence.LastSequence, readback.Evidence.LastSequence);
                Assert.Equal(accepted.Evidence.ChainDigest, readback.Evidence.ChainDigest);
            }
            catch (Exception primary)
            {
                var errors = new List<Exception> { primary };
                List<string> owed = Cleanup(null, new Task[0], recovery, producers);
                if (owed.Count > 0) errors.Add(new InvalidOperationException(string.Join("; ", owed)));
                throw new AggregateException("the case failed; its owned inputs are retained at " + owned, errors);
            }
            Removed(owned, Cleanup(null, new Task[0], recovery, producers));
        }

        //◆ Scope:
        //◆   Covers:     The real record read, except that the first Evidence cursor opened for one named execution
        //◆               answers its close Owed, as a read still acting on its handle would, until the case eases
        //◆               it. After that its close reaches the real cursor.
        //◆   Excludes:   Any other cursor or read, which pass through untouched.
        private sealed class OwesOneEvidenceClose : IRecordRead
        {
            private readonly IRecordRead _real;
            private string _named;
            private volatile bool _stalled = true;

            internal OwesOneEvidenceClose(IRecordRead real) { _real = real; }

            internal int Owed { get; private set; }

            internal void Hold(ExecutionBinding binding) { _named = binding.ExecutionId; }

            internal void Ease() { _stalled = false; }

            public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.DiscoverActivation(root, executionId, cut, cancellation); }

            public string ExecutionFolderKey(string executionId) { return _real.ExecutionFolderKey(executionId); }

            public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.ReadActivation(readRoot, binding, cut, cancellation); }

            public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.ReadSources(readRoot, binding, cut, cancellation); }

            public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.ReadReleasedHandoff(binding, commands, cut, cancellation); }

            public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix,
                out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
            { return _real.OpenCommands(readRoot, prefix, out reader, cut, cancellation); }

            public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
                out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut,
                CancellationToken cancellation)
            {
                RecordReadStatus status = _real.OpenEvidence(readRoot, prefix, out reader, out fault, out close, cut,
                    cancellation);
                if (reader == null || _named == null || prefix?.Binding == null
                    || !string.Equals(prefix.Binding.ExecutionId, _named, StringComparison.Ordinal))
                    return status;
                _named = null;
                reader = new StalledCursor(this, reader);
                return status;
            }

            private sealed class StalledCursor : IEvidenceFactReader
            {
                private readonly OwesOneEvidenceClose _owner;
                private readonly IEvidenceFactReader _real;

                internal StalledCursor(OwesOneEvidenceClose owner, IEvidenceFactReader real)
                {
                    _owner = owner;
                    _real = real;
                }

                public EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut,
                    CancellationToken cancellation)
                { return _real.ReadNext(maximumFacts, maximumBytes, cut, cancellation); }

                public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
                {
                    if (!_owner._stalled) return _real.Close(cut, cancellation);
                    _owner.Owed++;
                    return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Busy);
                }
            }
        }

        //◆ Scope:        A later worker over the same root, composed the same supported way with its own real Record.
        private static WorkerObligationsOffer Successor(TwoJobRoot prepared, EndsOneAttemptThenEncodes media)
        {
            ExecutionFactsOffer facts = ExecutionFactsBox.Create(TimeProvider.System, MaximumRowBytes);
            return Composed(prepared.Root, prepared.Owned, facts, facts.Courses, facts.Read, media,
                new UnassessedCompleteness());
        }

        private static string[] Frames(TwoJobRoot prepared, ExecutionBinding binding)
        {
            string frames = Path.Combine(prepared.RootPath, binding.ExecutionId.ToLowerInvariant(), "frames");
            return Directory.Exists(frames) ? Directory.GetFiles(frames, "frame-*.jpg") : new string[0];
        }
    }
}
