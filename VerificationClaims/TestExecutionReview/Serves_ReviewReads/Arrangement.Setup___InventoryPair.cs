// ◆ Owns one real EvidenceInventoryBox on a test-owned storage root, drives it through its public offers to a bound
//   handoff (with or without accepted video work), and composes the review reads box over its real read.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    // [Constraint] the Pair's real participants are this box and the inventory box; every other neighbour is a
    //   consumer-local substitute (PairNeighbours). Setup validates its own preconditions (an answer that is not the
    //   expected one throws); the assertions keep the oracle. Dispose removes the owned root or reports it left.
    internal sealed class InventoryPairSetup : IDisposable
    {
        internal const string ExecutionId = "exec-pair";
        internal const string TerminalIdentity = "terminal-pair";
        private static readonly byte[] FrameBytes = { 0xFF, 0xD8, 9, 8, 7, 0xFF, 0xD9 };

        internal InventoryPairSetup()
        {
            RootPath = Path.Combine(Path.GetTempPath(), "mega-rr-pair-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
            Binding = new ExecutionBinding(Root, ExecutionId, "act-pair");
            Grant = new WriterGrant(Binding, "live-holder", 3, "fence-3", GrantPurpose.Live);
            Tail = new AdmittingWriteTail(Grant);
            History = new PairHistory(Binding, new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "settings-pair", Terms(), InvalidSettingsReason.None));
            // [Constraint] read admission is the inventory owner's own fixture admission (its Box and Pair setups).
            Inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, Clock, new SourceReadAdmissionLimits(4,
                8 * 1024 * 1024, 32 * 1024 * 1024, 1024 * 1024, TimeSpan.FromSeconds(120))), History, Tail, Qualification);
        }

        internal string RootPath { get; }
        internal StorageRoot Root { get; }
        internal ExecutionBinding Binding { get; }
        internal WriterGrant Grant { get; }
        internal SteppingClock Clock { get; } = new SteppingClock();
        internal AdmittingWriteTail Tail { get; }
        internal PairHistory History { get; }
        internal SwitchedQualification Qualification { get; } = new SwitchedQualification();
        internal EvidenceInventoryOffer Inventory { get; }

        internal ReviewReadsOffer Reads()
        {
            return ServesReviewReadsSetup.Compose(new PairCatalog(Binding), History, Inventory.Read, new AbsentPublication(), Clock);
        }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        internal JobSummary ReadJob(JobRef job)
        {
            MonotonicCut cut = Cut();
            EvidenceAnswer summary = Read(EvidenceReadSelection.ForSummary(), null, cut);
            if (summary.Page.Summary == null) throw new InvalidOperationException("inventory summary missing");
            var expected = new InventoryReadExpectation(summary.Page.Pin, 0);
            EvidenceAnswer selected = Read(EvidenceReadSelection.ForJob(job), expected, cut);
            if (selected.Page.Jobs.IsDefault || selected.Page.Jobs.Length != 1 ||
                selected.Page.Jobs[0] == null || selected.Page.Jobs[0].Job.JobId != job.JobId)
                throw new InvalidOperationException("accepted job not read");
            return selected.Page.Jobs[0];
        }

        private EvidenceAnswer Read(EvidenceReadSelection selection, InventoryReadExpectation expected, MonotonicCut cut)
        {
            EvidenceReadCursor cursor = null;
            long pass = -1, offset = -1;
            try
            {
                while (!cut.Lapsed(Clock.GetElapsedTime(cut.EntryTimestamp)))
                {
                    EvidenceAnswer answer = Inventory.Read.ReadEvidence(new ReadEvidenceRequest(Binding, expected, selection, 0,
                        new SourceReadPageBudget(1, 1048576), new SourceReadWorkBudget(8388608), cursor, cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null)
                        cursor = answer.Progress.Continuation;
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null)
                        cursor = answer.Page.Continuation;
                    if (answer != null && answer.Status == EvidenceReadStatus.Ready) return answer;
                    if (answer == null || answer.Status != EvidenceReadStatus.Scanning || answer.Progress == null || cursor == null ||
                        answer.Progress.CompletedPasses < pass || answer.Progress.CompletedPasses == pass && answer.Progress.NextInputOffset <= offset)
                        throw new InvalidOperationException("inventory selection failed or did not advance");
                    pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                }
                throw new InvalidOperationException("inventory selection outlasted its cut");
            }
            finally { if (cursor != null) Inventory.Read.ReleaseEvidenceRead(cursor); }
        }

        internal static ObservationTime Time(long tick)
        {
            var utc = new DateTimeOffset(2026, 10, 26, 12, 0, 0, TimeSpan.Zero);
            return new ObservationTime("boot-pair", true, tick, tick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        private static PolicyTerms Terms()
        {
            var obligations = ImmutableArray.Create(new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure));
            var capture = new CaptureTerms(TimeSpan.FromMilliseconds(250), 960, 600, 55, 196608, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152, TimeSpan.FromSeconds(1), 64);
            return new PolicyTerms("1", obligations, capture, Video, new AdmissionTerms(50, 90, "machine", TimeSpan.FromMinutes(1)));
        }

        private static readonly VideoSpecification Video = new VideoSpecification(960, 600, 4, 700000, 100663296, 60, 11796480, 16);

        private ProducerRef Producer() { return new ProducerRef(ExecutionId, "capture", EvidenceSourceKind.BrowserFrames, 1); }

        internal long LogLength
        {
            get { string log = Path.Combine(RootPath, ExecutionId, "inventory", "log"); return File.Exists(log) ? new FileInfo(log).Length : -1; }
        }

        // [Constraint] a producer that registered and retired with nothing accepted, then the handoff bound for the
        //   terminal: no job, the seal and the publication owed.
        internal void BindWithoutJobs()
        {
            Register();
            Retire();
            Bind();
        }

        // [Constraint] one accepted frame, one accepted video job over it (Pending), the producer retired and the
        //   handoff bound: the job, the seal and the publication owed. Qualification is allowed only for the frame.
        internal JobRef BindWithPendingVideo()
        {
            Register();
            JobRef job = PendingVideo(1);
            Retire();
            Bind();
            return job;
        }

        // [Constraint] as BindWithPendingVideo, with two frames each under its own window and Pending job, in order.
        internal ImmutableArray<JobRef> BindWithTwoPendingVideos()
        {
            Register();
            JobRef first = PendingVideo(1);
            JobRef second = PendingVideo(2);
            Retire();
            Bind();
            return ImmutableArray.Create(first, second);
        }

        private JobRef PendingVideo(int ordinal)
        {
            string n = ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Qualification.Allow = true;
            string sha = Sha(FrameBytes);
            var occurrence = new SourceOccurrence("frame-" + n, new ObservedSession("s-1", 1), Time(10 * ordinal), false, new ContentBinding(FrameBytes.Length, sha));
            var use = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Required, new CommandReference(ExecutionId, "adm-3", 3), "w-" + n, TriggerClass.BlockingFailure);
            AcceptAnswer frame = Inventory.Intake.AcceptCandidate(new CandidateRequest(Grant, Producer(), ImmutableArray.Create(FrameBytes), CandidateKind.Jpeg, occurrence, use, Cut()), CancellationToken.None);
            Qualification.Allow = false;
            if (frame.Status != AcceptStatus.Accepted) throw new InvalidOperationException("frame not accepted: " + frame.Status + " " + frame.Refusal);
            var window = new JobWindow("w-" + n, Time(0), Time(1000), false, ImmutableArray.Create(new JobFrame(frame.Item, occurrence)), ImmutableArray<EvidenceGap>.Empty);
            JobAnswer job = Inventory.Jobs.AcceptVideoWork(new JobRequest(Grant, Producer(), "job-" + n, "trigger-" + n, TriggerClass.BlockingFailure, ImmutableArray.Create(window), Video, Cut()), CancellationToken.None);
            if (job.Status != AcceptStatus.Accepted) throw new InvalidOperationException("job not accepted: " + job.Status + " " + job.Refusal);
            return job.Job;
        }

        private void Register()
        {
            ProducerAnswer registered = Inventory.Intake.RegisterProducer(new RegisterProducerRequest(Grant, Producer(), Cut()), CancellationToken.None);
            if (registered.Status != ProducerStatus.Registered) throw new InvalidOperationException("producer not registered: " + registered.Status);
        }

        private void Retire()
        {
            ProducerAnswer retired = Inventory.Intake.RetireProducer(new RetireProducerRequest(Grant, Producer(), ImmutableArray<EvidenceGap>.Empty, Cut()), CancellationToken.None);
            if (retired.Status != ProducerStatus.Retired) throw new InvalidOperationException("producer not retired: " + retired.Status);
        }

        private void Bind()
        {
            History.Terminal = new TerminalSnapshot(TerminalIdentity, TerminalOutcome.Failed, 3, 7, Time(70), new TerminalBasis(BasisKind.Lifecycle, "end-1"));
            History.Closure = new CommandRecordingClosure(8, Time(80));
            History.Revision = 8;
            HandoffAnswer bound = Inventory.Finalization.BindHandoff(new HandoffRequest(Grant, TerminalIdentity, true, Cut()), CancellationToken.None);
            if (bound.Status != HandoffStatus.Bound) throw new InvalidOperationException("handoff not bound: " + bound.Status);
        }

        private static string Sha(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new System.Security.Cryptography.SHA256Managed()) { hash = sha.ComputeHash(bytes); }
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        public void Dispose()
        {
            if (!Directory.Exists(RootPath)) return;
            Exception last = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    foreach (string file in Directory.GetFiles(RootPath, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
                    Directory.Delete(RootPath, true);
                    return;
                }
                catch (IOException e) { last = e; }
                catch (UnauthorizedAccessException e) { last = e; }
                Thread.Sleep(100);
            }
            throw new InvalidOperationException("owned pair root cleanup incomplete: " + RootPath, last);
        }
    }
}
