// ◆ The scripted neighbours of one reconciliation over a killed host's execution, answering contract-valid healthy
//   replies from a small scenario state (producer retired, handoff bound, job done, scratch recorded, sealed) that a
//   case overrides one reply at a time.
using System;
using System.Collections.Immutable;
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
            Epoch = RecoveryFacts.RecoveryEpoch;
            ProducerGeneration = 2;
            Snapshot = RecoveryFacts.KilledHost();
            RequestCut = new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30));
            SubjectClock = Clock;

            Authority.OnAcquire = r => AcquireAnswer(r);
            Authority.OnRelease = r => ReleaseAnswer(r);
            History.OnRead = r => RecoveryFacts.Found(Snapshot);
            Recovery.OnBoundaryLoss = r => new BoundaryLossAnswer(BoundaryLossStatus.Elected, RecoveryFacts.Terminal(), RefusalExplanation.None);
            Recovery.OnClose = r => new CloseRecordingAnswer(CloseRecordingStatus.Closed, new CommandRecordingClosure(10, null));
            Recovery.OnCleanup = r => new LifecycleAnswer(LifecycleStatus.AppendedAfterTerminal, r.Fact, RecoveryFacts.Terminal(), 11, RefusalExplanation.None);
            Processes.OnRegister = r => r.Pid == RecoveryFacts.ChromeRoot().Pid
                ? new RegisterResult(RegisterStatus.Registered, new ProcessRef(r.Pid, r.ExpectedStartTime, r.Scope), OwnedRefusal.None)
                : new RegisterResult(RegisterStatus.AlreadyExited, null, OwnedRefusal.None);
            Processes.OnRetire = r => new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
            Inventory.OnRead = r => CurrentInventory();
            Intake.OnRetire = r => { ProducerRetired = true; return new ProducerAnswer(ProducerStatus.Retired, 1, EvidenceRefusal.None); };
            Frames.OnRemove = r => new FrameCleanupAnswer(FrameCleanupStatus.Removed, 0, FrameCleanupRefusal.None);
            Finalization.OnBind = r => { HandoffBound = true; return new HandoffAnswer(HandoffStatus.Bound, RecoveryFacts.BoundHandoff(Epoch), HandoffOwedReason.None, EvidenceRefusal.None); };
            Video.OnProcess = r => { JobDone = true; return new VideoProcessingAnswer(VideoProcessingStatus.Completed, RecoveryFacts.Frame("output-1"), PendingReason.None, null, CleanupOutcome.Removed); };
            Finalization.OnCleanup = r => { if (r.DutyId == RecoveryFacts.ScratchDuty(false).DutyId && r.Outcome != CleanupOutcome.Remaining) ScratchRecorded = true; return new CleanupAnswer(CleanupStatus.Done, EvidenceRefusal.None); };
            Jobs.OnRetireInputs = r => new RetireInputsAnswer(RetireInputsStatus.Retired, r.Inputs, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<KeptInput>.Empty, EvidenceRefusal.None);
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

        // [Constraint] the request's cut, stamped on this world's clock; the scripted release answers Expired once a
        //   cut it receives has lapsed on that clock, as the real authority does, and Released otherwise.
        internal MonotonicCut RequestCut { get; set; }
        internal TimeProvider SubjectClock { get; set; }
        internal long Epoch { get; set; }
        internal AuthorityReleaseStatus NextRelease { get; set; }
        internal WriterGrant Held { get; private set; }
        internal bool Closing { get; private set; }
        internal long ProducerGeneration { get; set; }
        internal ExecutionSnapshot Snapshot { get; set; }
        internal bool ProducerRetired { get; set; }
        internal bool HandoffBound { get; set; }
        internal bool JobDone { get; set; }
        internal bool ScratchRecorded { get; set; }
        internal bool Sealed { get; set; }
        internal bool FramesDutyOpen { get; set; }

        // [Constraint] the authority as A1 declares it, for this world's one binding and one holder: a free binding is
        //   Acquired under Epoch; while a grant is live, Acquire is Existing for any request (the real A1 answers
        //   Existing only for the same binding, holder and purpose; these cases have only one of each); while a release
        //   is closing (it answered Owed or Retained) Acquire is Busy, never Existing. Release answers Expired, leaving
        //   the grant live, for a cut already lapsed on this clock; otherwise NextRelease (Released by default), and
        //   Released frees the binding.
        internal AcquireResult AcquireAnswer(AcquireRequest request)
        {
            if (Closing) return new AcquireResult(AcquireStatus.Busy, null, AuthorityRefusal.None);
            if (Held != null) return new AcquireResult(AcquireStatus.Existing, Held, AuthorityRefusal.None);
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
            return new LaterWriterReconciliation(Authority, Recovery, History, Intake, Jobs, Finalization, Inventory, Video, Publication, Frames, Processes, SubjectClock);
        }

        // [Constraint] the inventory as the scenario state makes it: the producer generation Registered until retired
        //   (another, older generation already Retired), the one job Pending until processed, its scratch duty open
        //   until recorded, and the handoff and seal once established.
        internal EvidenceAnswer CurrentInventory()
        {
            var producers = ImmutableArray.Create(
                new ProducerSummary(RecoveryFacts.Capture(ProducerGeneration), ProducerRetired ? ProducerStanding.Retired : ProducerStanding.Registered, ProducerRetired ? (GrantPurpose?)GrantPurpose.Recovery : null),
                new ProducerSummary(RecoveryFacts.Capture(1), ProducerStanding.Retired, GrantPurpose.Live));
            var jobs = ImmutableArray.Create(RecoveryFacts.JobSummary(JobDone ? JobDisposition.Completed : JobDisposition.Pending));
            var duties = ImmutableArray.CreateBuilder<CleanupDuty>();
            if (JobDone && !ScratchRecorded) duties.Add(RecoveryFacts.ScratchDuty(false));
            if (FramesDutyOpen) duties.Add(RecoveryFacts.FramesDuty(false));
            return RecoveryFacts.Inventory(producers, jobs, HandoffBound ? RecoveryFacts.BoundHandoff(Epoch) : null, Sealed ? RecoveryFacts.ManifestDigest : null, duties.ToImmutable());
        }
    }
}
