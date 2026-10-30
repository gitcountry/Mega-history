// ◆ The scripted neighbours of one reconciliation over a killed host's execution, answering contract-valid healthy
//   replies from a small scenario state (producer retired, handoff bound, each job settled, scratch recorded,
//   sealed) that a case overrides one reply at a time.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Microsoft.Extensions.Time.Testing;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed class RecoveryWorld
    {
        private readonly Dictionary<long, RecoveryHistoryCase> _historyPrefixes = new Dictionary<long, RecoveryHistoryCase>();
        private readonly Dictionary<long, RecoveryInventoryCase> _inventoryPrefixes = new Dictionary<long, RecoveryInventoryCase>();
        private long _inventoryRevision = 6;
        private long _lastGrantedEpoch;
        internal RecoveryWorld()
        {
            Calls = new NeighbourCalls();
            Clock = new FakeTimeProvider(RecoveryFacts.Start);
            Authority = new ScriptedAuthority(Calls);
            History = new ScriptedHistory(Calls);
            Recovery = new ScriptedRecoveryRecord(Calls);
            Intake = new ScriptedIntake(Calls);
            Jobs = new ScriptedVideoJobs(Calls);
            Finalization = new ScriptedFinalization(Calls);
            Inventory = new ScriptedInventoryRead(Calls);
            Video = new ScriptedVideoProcessing(Calls);
            Publication = new ScriptedPublication(Calls);
            Frames = new ScriptedFrameCleanup(Calls);
            Processes = new ScriptedOwnedProcesses(Calls);
            Observation = new ScriptedHostObservation(Calls);
            Epoch = RecoveryFacts.RecoveryEpoch;
            ProducerGeneration = 2;
            Snapshot = RecoveryFacts.KilledHost();
            RequestCut = new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            SubjectClock = Clock;

            Authority.OnAcquire = r => AcquireAnswer(r);
            Authority.OnRelease = r => ReleaseAnswer(r);
            History.OnRead = CurrentHistory;
            Recovery.OnBoundaryLoss = r => new BoundaryLossAnswer(BoundaryLossStatus.Elected, RecoveryFacts.Terminal(), RefusalExplanation.None);
            Recovery.OnClose = r => new CloseRecordingAnswer(CloseRecordingStatus.Closed, new CommandRecordingClosure(10, null));
            Recovery.OnCleanup = r => new LifecycleAnswer(LifecycleStatus.AppendedAfterTerminal, r.Fact, RecoveryFacts.Terminal(), 11, RefusalExplanation.None);
            Recovery.OnProcessObservation = r => new LifecycleAnswer(LifecycleStatus.AppendedAfterTerminal, r.Fact, RecoveryFacts.Terminal(), 13, RefusalExplanation.None);
            Processes.OnRegister = r => r.Pid == RecoveryFacts.ChromeRoot().Pid
                ? new RegisterResult(RegisterStatus.Registered, new ProcessRef(r.Pid, r.ExpectedStartTime, r.Scope), OwnedRefusal.None)
                : new RegisterResult(RegisterStatus.AlreadyExited, null, OwnedRefusal.None);
            Processes.OnRetire = r => new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
            Inventory.OnRead = CurrentInventory;
            Intake.OnRetire = r => { ProducerRetired = true; return new ProducerAnswer(ProducerStatus.Retired, 1, EvidenceRefusal.None); };
            Frames.OnRemove = r => new FrameCleanupAnswer(FrameCleanupStatus.Removed, 0, FrameCleanupRefusal.None);
            Finalization.OnBind = r => { HandoffBound = true; return new HandoffAnswer(HandoffStatus.Bound, RecoveryFacts.BoundHandoff(Epoch), HandoffOwedReason.None, EvidenceRefusal.None); };
            Video.OnProcess = r => Complete(r.Job);
            Finalization.OnCleanup = r => { RecordScratch(r); return new CleanupAnswer(CleanupStatus.Done, EvidenceRefusal.None); };
            Jobs.OnRetireInputs = r => { foreach (EvidenceReference input in r.Inputs) _deleted.Add(input.ItemId); return new RetireInputsAnswer(RetireInputsStatus.Retired, r.Inputs, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<KeptInput>.Empty, EvidenceRefusal.None); };
            Finalization.OnSeal = r => { Sealed = true; return new SealAnswer(SealStatus.Sealed, RecoveryFacts.Manifest(), ImmutableArray<SealNotReadyReason>.Empty, EvidenceRefusal.None); };
            Publication.OnPublish = r => new PublicationResult(PublicationStatus.Completed, RecoveryFacts.Publication(), null);
        }

        internal NeighbourCalls Calls { get; }
        internal FakeTimeProvider Clock { get; }
        internal ScriptedAuthority Authority { get; }
        internal ScriptedHistory History { get; }
        internal ScriptedRecoveryRecord Recovery { get; }
        internal ScriptedIntake Intake { get; }
        internal ScriptedVideoJobs Jobs { get; }
        internal ScriptedFinalization Finalization { get; }
        internal ScriptedInventoryRead Inventory { get; }
        internal ScriptedVideoProcessing Video { get; }
        internal ScriptedPublication Publication { get; }
        internal ScriptedFrameCleanup Frames { get; }
        internal ScriptedOwnedProcesses Processes { get; }
        internal ScriptedHostObservation Observation { get; }

        // [Constraint] the request's cut, stamped on this world's clock; the scripted release answers Expired once a
        //   cut it receives has lapsed on that clock, as the real authority does, and Released otherwise.
        internal MonotonicCut RequestCut { get; set; }
        internal TimeProvider SubjectClock { get; set; }
        internal long Epoch { get; set; }
        internal AuthorityReleaseStatus NextRelease { get; set; }
        internal WriterGrant Held { get; private set; }
        internal bool Closing { get; private set; }
        internal long ProducerGeneration { get; set; }
        internal RecoveryHistoryCase Snapshot { get; set; }
        internal bool ProducerRetired { get; set; }
        internal bool HandoffBound { get; set; }
        // [Constraint] JobDone and ScratchRecorded are job 1's; JobCount numbered jobs are listed (1 by default), each
        //   over FramesOf(number), job 1 over frame-1 and frame-2 and every other job over its own input-number.
        internal bool JobDone { get { return DispositionOf(1) == JobDisposition.Completed; } set { Settle(1, value ? JobDisposition.Completed : JobDisposition.Pending); } }
        internal bool ScratchRecorded { get { return _scratchRecorded.Contains(1); } set { if (value) _scratchRecorded.Add(1); else _scratchRecorded.Remove(1); } }
        internal int JobCount { get; set; } = 1;
        // [Constraint] the JobRef the census lists for a job number, in the spelling the inventory holds it; a case
        //   changes it between attempts to show a later census re-spelling a job.
        internal Func<int, JobRef> Listed { get; set; } = RecoveryFacts.Job;
        internal Func<int, string[]> FramesOf { get; set; } = n => n == 1 ? new[] { "frame-1", "frame-2" } : new[] { "input-" + n };
        internal Func<JobSummary, JobSummary> DescribeJob { get; set; } = job => job;
        private readonly Dictionary<int, JobDisposition> _dispositions = new Dictionary<int, JobDisposition>();
        private readonly HashSet<int> _scratchRecorded = new HashSet<int>();
        // [Constraint] inputs whose deletion the default RetireInputs established; frame-2's is established from the
        //   start, so job 1's only unretired input is frame-1.
        private readonly HashSet<string> _deleted = new HashSet<string>();

        internal static int Number(JobRef job) { return int.Parse(job.JobId.Substring("job-".Length), CultureInfo.InvariantCulture); }

        internal JobDisposition DispositionOf(int number)
        {
            JobDisposition disposition;
            return _dispositions.TryGetValue(number, out disposition) ? disposition : JobDisposition.Pending;
        }

        internal void Settle(int number, JobDisposition disposition) { _dispositions[number] = disposition; }

        internal bool ScratchRecordedFor(int number) { return _scratchRecorded.Contains(number); }

        // [Constraint] the healthy encoder by its Contract: the job becomes Completed with its own verified output and
        //   its scratch, removed after acceptance, is answered Removed.
        internal VideoProcessingAnswer Complete(JobRef job)
        {
            int number = Number(job);
            Settle(number, JobDisposition.Completed);
            return new VideoProcessingAnswer(VideoProcessingStatus.Completed, RecoveryFacts.Frame("output-" + number), PendingReason.None, null, CleanupOutcome.Removed);
        }

        // [Constraint] a recorded outcome other than Remaining closes that job's scratch duty.
        internal void RecordScratch(CleanupRequest request)
        {
            for (int number = 1; number <= JobCount; number++)
            {
                if (request.DutyId == RecoveryFacts.ScratchDuty(number, false).DutyId && request.Outcome != CleanupOutcome.Remaining) _scratchRecorded.Add(number);
            }
        }
        internal bool Sealed { get; set; }
        internal bool FramesDutyOpen { get; set; }

        // [Constraint] the authority as IExecutionAuthority declares it, for this world's one binding and one holder: a
        //   free binding is Acquired under at least Epoch, strictly later than its previous grant; while a grant is
        //   live, Acquire is Existing for any request (the real IExecutionAuthority answers Existing only for the same
        //   binding, holder and purpose; these cases have only one of each); while a release is closing (it answered
        //   Owed or Retained) Acquire is Busy, never Existing. Release answers Expired, leaving the grant live, for a
        //   cut already lapsed on this clock; otherwise NextRelease (Released by default), and Released frees the
        //   binding.
        internal AcquireResult AcquireAnswer(AcquireRequest request)
        {
            if (Closing) return new AcquireResult(AcquireStatus.Busy, null, AuthorityRefusal.None);
            if (Held != null) return new AcquireResult(AcquireStatus.Existing, Held, AuthorityRefusal.None);
            if (Epoch <= _lastGrantedEpoch) Epoch = _lastGrantedEpoch + 1;
            _lastGrantedEpoch = Epoch;
            Held = RecoveryFacts.Grant(request.Holder, Epoch);
            return new AcquireResult(AcquireStatus.Acquired, Held, AuthorityRefusal.None);
        }

        internal ReleaseResult ReleaseAnswer(ReleaseRequest request)
        {
            if (request.Cut.Lapsed(Clock.GetElapsedTime(request.Cut.EntryTimestamp))) return new ReleaseResult(AuthorityReleaseStatus.Expired, 0);
            AuthorityReleaseStatus status = NextRelease;
            NextRelease = AuthorityReleaseStatus.Released;
            if (status == AuthorityReleaseStatus.Released) { Held = null; Closing = false; }
            else if (status == AuthorityReleaseStatus.Owed || status == AuthorityReleaseStatus.Retained) Closing = true;
            return new ReleaseResult(status, status == AuthorityReleaseStatus.Released ? 0 : 1);
        }

        internal LaterWriterReconciliation Subject()
        {
            return new LaterWriterReconciliation(Authority, Recovery, History, Intake, Jobs, Finalization, Inventory, Video, Publication, Frames, Processes, Observation, SubjectClock, PageBudget, WorkBudget, InventoryPageBudget, InventoryWorkBudget, ActiveBindingCapacity);
        }

        internal int ActiveBindingCapacity { get; set; } = 4;

        internal ExecutionReadPageBudget PageBudget { get; } = new ExecutionReadPageBudget(1, 64 * 1024);
        internal ExecutionReadWorkBudget WorkBudget { get; } = new ExecutionReadWorkBudget(1024 * 1024, 64);
        internal SourceReadPageBudget InventoryPageBudget { get; } = new SourceReadPageBudget(1, 64 * 1024);
        internal SourceReadWorkBudget InventoryWorkBudget { get; } = new SourceReadWorkBudget(1024 * 1024);

        // [Constraint] per-case immutable prefixes, not product caches: pinned reads keep the case inputs captured by
        //   that fresh header even when an effect changes the scenario before later pages are read.
        internal ReadExecutionResult CurrentHistory(ReadExecutionRequest request)
        {
            RecoveryHistoryCase data = Snapshot;
            ExecutionHistoryPin expected = request.Expectation == null ? null : request.Expectation.ExactPin;
            if (expected == null) _historyPrefixes[RecoveryFacts.HistoryPin(data).Revision] = data;
            else if (!_historyPrefixes.TryGetValue(expected.Revision, out data))
                return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage, RefusalExplanation.None);
            return RecoveryFacts.ReadHistory(request, data);
        }

        // [Constraint] the inventory as the scenario state makes it: the producer generation Registered until retired
        //   (another, older generation already Retired), each job Pending until settled, a settled job's scratch duty
        //   open until recorded, and the handoff and seal once established.
        internal EvidenceAnswer CurrentInventory(ReadEvidenceRequest request)
        {
            InventoryReadPin expected = request.Expected == null ? null : request.Expected.ExactPin;
            if (expected != null)
            {
                RecoveryInventoryCase retained;
                return _inventoryPrefixes.TryGetValue(expected.Revision, out retained) ? RecoveryFacts.Inventory(request, retained)
                    : new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ExpectedDataMissing);
            }
            var producers = ImmutableArray.Create(
                new ProducerSummary(RecoveryFacts.Capture(ProducerGeneration), ProducerRetired ? ProducerStanding.Retired : ProducerStanding.Registered, ProducerRetired ? (GrantPurpose?)GrantPurpose.Recovery : null),
                new ProducerSummary(RecoveryFacts.Capture(1), ProducerStanding.Retired, GrantPurpose.Live));
            var jobs = ImmutableArray.CreateBuilder<JobSummary>();
            var duties = ImmutableArray.CreateBuilder<CleanupDuty>();
            var items = ImmutableArray.CreateBuilder<ItemSummary>();
            for (int number = 1; number <= JobCount; number++)
            {
                JobDisposition disposition = DispositionOf(number);
                jobs.Add(DescribeJob(RecoveryFacts.JobSummary(Listed(number), number, disposition, FramesOf(number))));
                if (disposition != JobDisposition.Pending && !_scratchRecorded.Contains(number)) duties.Add(RecoveryFacts.ScratchDuty(number, false));
                foreach (string frame in FramesOf(number))
                {
                    if (!items.Any(i => i.Item.ItemId == frame)) items.Add(RecoveryFacts.Item(frame, frame == "frame-2" || _deleted.Contains(frame)));
                }
            }
            if (FramesDutyOpen) duties.Add(RecoveryFacts.FramesDuty(false));
            var data = new RecoveryInventoryCase(++_inventoryRevision, producers, jobs.ToImmutable(), items.ToImmutable(), HandoffBound ? RecoveryFacts.BoundHandoff(Epoch) : null, Sealed ? RecoveryFacts.ManifestDigest : null, duties.ToImmutable());
            _inventoryPrefixes.Add(data.Revision, data);
            return RecoveryFacts.Inventory(request, data);
        }
    }
}
