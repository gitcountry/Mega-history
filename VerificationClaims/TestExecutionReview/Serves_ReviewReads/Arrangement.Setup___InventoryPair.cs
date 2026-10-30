// ◆ Owns one real EvidenceInventoryBox on a test-owned storage root, drives it through its public offers to a bound
//   handoff (with or without accepted video work), and composes the review reads box over its real read.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Computes_ValueDigests;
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
        internal const int FrameWidth = 960;
        internal const int FrameHeight = 600;
        private const int FrameQuality = 55;
        // [Constraint] same finite experimental input as the publication Pair, not a shipping default. Its per-read
        //   decoded-state allowance also supplies RR's receiving ceiling; actual EI graph charging still needs proof.
        private readonly SourceReadAdmissionLimits _sourceReadLimits = new SourceReadAdmissionLimits(
            4, 8L * 1024 * 1024, 32L * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2));

        internal InventoryPairSetup()
        {
            RootPath = Path.Combine(Path.GetTempPath(), "mega-rr-pair-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
            try
            {
                Root = new StorageRoot(RootPath);
                Binding = new ExecutionBinding(Root, ExecutionId, "act-pair");
                Grant = new WriterGrant(Binding, "live-holder", 3, "fence-3", GrantPurpose.Live);
                Tail = new AdmittingWriteTail(Grant);
                History = new PairHistory(Binding, new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "settings-pair", Terms(), InvalidSettingsReason.None));
                Inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, Clock, _sourceReadLimits), History, Tail, Qualification);
            }
            catch (Exception primary)
            {
                try { Dispose(); }
                catch (Exception cleanup)
                { throw new AggregateException("inventory Pair construction and owned root cleanup failed", primary, cleanup); }
                throw;
            }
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
            // [Constraint] H/P/K cover only these declared small history/Absent/catalog neighbours, not real ER or
            //   catalog providers. Preserve the old output allowances after reserving actual source overlap. One
            //   binding is selected; FinalWait holds current readiness plus that binding's returned readiness.
            const long history = 65536, publication = 65536, catalog = 65536;
            long inventory = _sourceReadLimits.MaxStateBytesPerRead;
            long graph = Math.Max(history, Math.Max(inventory, publication));
            long readiness = checked(8192 + history + checked(2 * inventory) + publication + 4194304);
            long locate = checked(8192 + catalog + readiness + 16777216);
            long slices = checked(8192 + history + inventory + publication + readiness + checked(6 * graph) + 33554432);
            long wait = checked(8192 + catalog + checked(2 * readiness) + 16777216);
            var limits = new ReviewReadsBoxOptions(history, inventory, publication, catalog,
                128, 1048576, 8388608, 16, 2, readiness, locate, slices, wait);
            return ServesReviewReadsSetup.Compose(new PairCatalog(Binding), History, Inventory.Read, new AbsentPublication(), Clock, limits);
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
            var capture = new CaptureTerms(TimeSpan.FromMilliseconds(250), FrameWidth, FrameHeight, FrameQuality, 196608, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90), 404, 8, 4096, 805306368, 2097152, TimeSpan.FromSeconds(1), 64);
            return new PolicyTerms(EvidenceSettingsSchema.Current, obligations, capture, Video, new AdmissionTerms(50, 90, "machine", TimeSpan.FromMinutes(1)));
        }

        private static readonly VideoSpecification Video = new VideoSpecification(FrameWidth, FrameHeight, 4, 700000, 100663296, 60, 11796480, 16);

        private ProducerRef Producer() { return new ProducerRef(ExecutionId, "capture", EvidenceSourceKind.BrowserFrames, 1); }

        internal Dictionary<string, byte[]> Files()
        {
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(RootPath, "*", SearchOption.AllDirectories))
                files.Add(file.Substring(RootPath.Length + 1), File.ReadAllBytes(file));
            return files;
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
            byte[] bytes = PairFrame.Jpeg(FrameWidth, FrameHeight, FrameQuality);
            string sha = Sha(bytes);
            var occurrence = new SourceOccurrence("frame-1", new ObservedSession("s-1", 1), Time(10), false, new ContentBinding(bytes.Length, sha));
            var use = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Required, new CommandReference(ExecutionId, PairHistory.CommandIdentity, 3), "w-1", TriggerClass.BlockingFailure);
            AcceptAnswer frame;
            Qualification.Allow = true;
            try { frame = Inventory.Intake.AcceptCandidate(new CandidateRequest(Grant, Producer(), ImmutableArray.Create(bytes), CandidateKind.Jpeg, occurrence, use, Cut()), CancellationToken.None); }
            finally { Qualification.Allow = false; }
            if (frame.Status != AcceptStatus.Accepted) throw new InvalidOperationException("frame not accepted: " + frame.Status + " " + frame.Refusal);
            CompleteCommand();
            var window = new JobWindow("w-1", Time(0), Time(70), false, ImmutableArray.Create(new JobFrame(frame.Item, occurrence)), ImmutableArray<EvidenceGap>.Empty);
            string trigger = ValueDigest.Of(ImmutableArray.Create(ExecutionId, "trigger", "Command", PairHistory.CommandIdentity));
            JobAnswer job = Inventory.Jobs.AcceptVideoWork(new JobRequest(Grant, Producer(), "job-1", trigger, TriggerClass.BlockingFailure, ImmutableArray.Create(window), Video, Cut()), CancellationToken.None);
            if (job.Status != AcceptStatus.Accepted) throw new InvalidOperationException("job not accepted: " + job.Status + " " + job.Refusal);
            Retire();
            Bind();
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
            if (History.Terminal == null) CompleteCommand();
            History.Closure = new CommandRecordingClosure(8, Time(80));
            History.Revision = 8;
            HandoffAnswer bound = Inventory.Finalization.BindHandoff(new HandoffRequest(Grant, TerminalIdentity, false, Cut()), CancellationToken.None);
            if (bound.Status != HandoffStatus.Bound) throw new InvalidOperationException("handoff not bound: " + bound.Status);
        }

        private void CompleteCommand()
        {
            History.Terminal = new TerminalSnapshot(TerminalIdentity, TerminalOutcome.Failed, 3, 7, Time(70), new TerminalBasis(BasisKind.Command, PairHistory.CommandIdentity));
            History.Revision = 7;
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
