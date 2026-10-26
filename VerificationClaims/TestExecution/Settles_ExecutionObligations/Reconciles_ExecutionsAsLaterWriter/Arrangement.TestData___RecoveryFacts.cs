// ◆ Closed values for the reconciliation unit: one killed host's execution (binding, grants, history facts), its
//   inventory producers, numbered jobs, frames and duties, and the independently computed ProducerLost gap identities.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal static class RecoveryFacts
    {
        internal const string ExecutionId = "execution-1";
        internal const string TerminalId = "terminal-1";
        internal const string ManifestDigest = "manifest-1";
        internal const long LiveEpoch = 5;
        internal const long RecoveryEpoch = 7;

        // [Constraint] ValueDigest.Of(["execution-1", "capture-1", "BrowserFrames", "2" or "3", "producer-lost"]),
        //   computed outside the product from the digest's published byte layout and calibrated against its own unit
        //   vectors; never derived from the helper under test.
        internal const string ProducerLostGeneration2 = "44d7fd3e7876ea5b30b8682ad9d1f0a1f6bb0aced23be1ea76a6ef605d3bd550";
        internal const string ProducerLostGeneration3 = "0982b3ebe685c1d9bc95f63af31177dd837e5c93134cc754444f18968bf8a6bf";

        internal static readonly DateTimeOffset Start = new DateTimeOffset(2026, 10, 25, 7, 0, 0, TimeSpan.Zero);

        internal static MonotonicCut Cut() { return new MonotonicCut(777777, TimeSpan.FromSeconds(30)); }

        internal static ExecutionBinding Binding() { return new ExecutionBinding(new StorageRoot("root-1"), ExecutionId, "activation-1"); }

        internal static WriterGrant Grant(string holder, long epoch) { return new WriterGrant(Binding(), holder, epoch, "fence-" + epoch, GrantPurpose.Recovery); }

        internal static ActivationSnapshot Activation() { return new ActivationSnapshot(Binding(), "invocation-1", null, null, null, null, null, 1, "meaning-1", LiveEpoch); }

        internal static TerminalSnapshot Terminal() { return new TerminalSnapshot(TerminalId, TerminalOutcome.Interrupted, 2, 9, null, null); }

        internal static ParticipantIdentity ChromeRoot() { return new ParticipantIdentity(5100, Start.AddMinutes(-5), "Chrome"); }

        internal static ParticipantIdentity RuntimeHost() { return new ParticipantIdentity(5200, Start.AddMinutes(-6), "RuntimeHost"); }

        internal static LifecycleFact Participant(ParticipantIdentity participant, long revision)
        {
            return new LifecycleFact("participant-" + revision, LifecycleFactKind.Participant, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, "participant-" + participant.Pid, participant, null, null, null, null, OwnClosureScope.None, null, null, null, revision);
        }

        internal static LifecycleFact Cleanup(ObservedEffect effect, long revision)
        {
            return new LifecycleFact("cleanup-" + revision, LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.None, effect, TerminalDeliveryStanding.None, null, null, null, null, null, null, OwnClosureScope.Execution, null, null, null, revision);
        }

        internal static ExecutionSnapshot History(TerminalSnapshot terminal, CommandRecordingClosure closure, params LifecycleFact[] events)
        {
            return new ExecutionSnapshot(Activation(), 12, ImmutableArray<CommandFact>.Empty, ImmutableArray.Create(events), terminal, closure);
        }

        // [Constraint] a host killed mid-run: no terminal, recording open, the Chrome root recorded twice (one process)
        //   and the runtime host once, no Cleanup.
        internal static ExecutionSnapshot KilledHost()
        {
            return History(null, null, Participant(ChromeRoot(), 2), Participant(ChromeRoot(), 3), Participant(RuntimeHost(), 4));
        }

        internal static ReadExecutionResult Found(ExecutionSnapshot snapshot) { return new ReadExecutionResult(ReadExecutionStatus.Found, snapshot, ReadUnavailableReason.None, RefusalExplanation.None); }

        internal static ProducerRef Capture(long generation) { return new ProducerRef(ExecutionId, "capture-1", EvidenceSourceKind.BrowserFrames, generation); }

        internal static EvidenceReference Frame(string itemId) { return new EvidenceReference(ExecutionId, itemId, 3, "g1", 1000, "sha-" + itemId); }

        internal static JobRef Job() { return Job(1); }

        internal static JobRef Job(int number) { return new JobRef(ExecutionId, "job-" + number, "trigger-1", 4); }

        internal static JobSummary JobSummary(JobDisposition disposition) { return JobSummary(1, disposition, "frame-1", "frame-2"); }

        // [Constraint] job number's one window over the named frames (its inputs); a Completed job carries its own
        //   verified output, output-number.
        internal static JobSummary JobSummary(int number, JobDisposition disposition, params string[] frames)
        {
            return JobSummary(Job(number), number, disposition, frames);
        }

        // [Constraint] the same summary over the JobRef the census lists, in whatever spelling it lists it.
        internal static JobSummary JobSummary(JobRef job, int number, JobDisposition disposition, params string[] frames)
        {
            var window = new JobWindow("window-" + number, null, null, false, frames.Select(f => new JobFrame(Frame(f), null)).ToImmutableArray(), ImmutableArray<EvidenceGap>.Empty);
            EvidenceReference output = disposition == JobDisposition.Completed ? Frame("output-" + number) : null;
            return new JobSummary(job, Capture(2), TriggerClass.InterruptionOrBoundaryLoss, disposition, PendingReason.None, output, null, ImmutableArray.Create(window), null, null);
        }

        // [Constraint] frame-2's deletion is already established, so only frame-1 is an unretired input.
        internal static ImmutableArray<ItemSummary> Items()
        {
            return ImmutableArray.Create(new ItemSummary(Frame("frame-1"), Capture(2), null, ImmutableArray<ItemUse>.Empty, false, false), new ItemSummary(Frame("frame-2"), Capture(2), null, ImmutableArray<ItemUse>.Empty, true, true));
        }

        internal static CleanupDuty ScratchDuty(bool done) { return ScratchDuty(1, done); }

        internal static CleanupDuty ScratchDuty(int number, bool done) { return new CleanupDuty("duty-scratch-" + number, CleanupKind.EncoderScratch, Job(number), "scratch-" + number, done); }

        internal static CleanupDuty FramesDuty(bool done) { return new CleanupDuty("duty-frames-1", CleanupKind.TemporaryFrames, null, "frames-1", done); }

        internal static Handoff BoundHandoff(long epoch)
        {
            return new Handoff(TerminalId, 1, ImmutableArray.Create(new OwedWork(OwedWorkKind.Job, Job(), ImmutableArray.Create(Frame("frame-1"))), new OwedWork(OwedWorkKind.Seal, null, ImmutableArray<EvidenceReference>.Empty), new OwedWork(OwedWorkKind.Publish, null, ImmutableArray<EvidenceReference>.Empty)), 5, epoch);
        }

        internal static ItemSummary Item(string itemId, bool deleted) { return new ItemSummary(Frame(itemId), Capture(2), null, ImmutableArray<ItemUse>.Empty, deleted, deleted); }

        internal static EvidenceAnswer Inventory(ImmutableArray<ProducerSummary> producers, ImmutableArray<JobSummary> jobs, Handoff handoff, string sealedDigest, ImmutableArray<CleanupDuty> duties)
        {
            return Inventory(producers, jobs, Items(), handoff, sealedDigest, duties);
        }

        internal static EvidenceAnswer Inventory(ImmutableArray<ProducerSummary> producers, ImmutableArray<JobSummary> jobs, ImmutableArray<ItemSummary> items, Handoff handoff, string sealedDigest, ImmutableArray<CleanupDuty> duties)
        {
            var snapshot = new EvidenceSnapshot(6, handoff == null ? EvidenceStage.Open : (sealedDigest == null ? EvidenceStage.HandoffBound : EvidenceStage.Sealed), producers, items, ImmutableArray<EvidenceGap>.Empty, null, jobs, handoff, sealedDigest, Completeness.Unknown, ImmutableArray<string>.Empty, duties);
            return new EvidenceAnswer(EvidenceReadStatus.Found, snapshot, EvidenceRefusal.None);
        }

        internal static SourceManifest Manifest() { return new SourceManifest(ExecutionId, ManifestDigest, 7, ImmutableArray<ManifestEntry>.Empty, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, null, null, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty, null); }

        internal static PublicationRef Publication() { return new PublicationRef(ExecutionId, "namespace-1", ManifestDigest, "foundation-1", ImmutableArray<PublishedFile>.Empty); }
    }
}
