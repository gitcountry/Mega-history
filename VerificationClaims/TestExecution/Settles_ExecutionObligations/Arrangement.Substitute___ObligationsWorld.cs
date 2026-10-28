// ◆ Durable state behind this box's consumer-local neighbour substitutes: per execution its history, authority,
//   inventory, publication and frames, in one place so what one neighbour commits is what every other reads next;
//   each substitute answers by its public Contract from it.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    // [Constraint] one execution's durable facts. The history record exists once Recorded; the inventory once
    //   InventoryOpen. Authority: Holder is the live grant (null once released or its process ended), Epoch the latest
    //   issued, Ended every epoch whose tenure ended.
    internal sealed class WorldExecution
    {
        internal WorldExecution(ExecutionBinding binding) { Binding = binding; }

        internal ExecutionBinding Binding { get; }
        internal bool Recorded { get; set; }
        internal ActivationSnapshot Activation { get; set; }
        internal TerminalSnapshot Terminal { get; set; }
        internal CommandRecordingClosure Closure { get; set; }
        internal List<CommandFact> Commands { get; } = new List<CommandFact>();
        internal List<LifecycleFact> Events { get; } = new List<LifecycleFact>();
        internal long Revision { get; set; }

        internal WriterGrant Holder { get; set; }
        internal long Epoch { get; set; }
        internal List<long> Ended { get; } = new List<long>();

        internal bool InventoryOpen { get; set; }
        internal long InventoryRevision { get; set; }
        internal List<ProducerRef> Registered { get; } = new List<ProducerRef>();
        internal List<ProducerSummary> Retired { get; } = new List<ProducerSummary>();
        internal List<EvidenceGap> FinalGaps { get; } = new List<EvidenceGap>();
        internal JobRef Job { get; set; }
        internal bool JobDone { get; set; }
        internal bool InputsRetired { get; set; }
        internal bool ScratchOpen { get; set; }
        internal bool FramesDutyOpen { get; set; }
        internal bool FramesPresent { get; set; }
        internal Handoff Handoff { get; set; }
        internal string SealedDigest { get; set; }

        internal PublicationRef Published { get; set; }
        internal int Publications { get; set; }

        internal string Lower { get { return ObligationsWorld.Lower(Binding.ExecutionId); } }
    }

    internal sealed class ObligationsWorld
    {
        internal const string LiveHolder = "live-host";
        internal const long LiveEpoch = 5;
        internal static readonly DateTimeOffset Start = new DateTimeOffset(2026, 10, 25, 10, 0, 0, TimeSpan.Zero);

        private readonly Dictionary<string, WorldExecution> _executions = new Dictionary<string, WorldExecution>();
        private readonly List<string> _order = new List<string>();
        private readonly List<string> _journal = new List<string>();
        private readonly List<KeyValuePair<string, MonotonicCut>> _acquisitions = new List<KeyValuePair<string, MonotonicCut>>();

        internal ObligationsWorld(TimeProvider clock) { Clock = clock; }

        internal object Gate { get; } = new object();
        internal TimeProvider Clock { get; }

        // [Constraint] the exact host the observation substitute reports, its state, and an optional step run as the
        //   observation is made (a write the host makes before it is observed).
        internal ProcessState HostState { get; set; } = ProcessState.Alive;
        internal Action Observing { get; set; }

        // [Constraint] the next PublishReview commits and then loses its reply (Uncertain), once.
        internal bool LoseNextPublishReply { get; set; }

        internal static StorageRoot Root() { return new StorageRoot("C:\\mega box\\root"); }

        internal static ExecutionBinding Binding(string executionId) { return new ExecutionBinding(Root(), executionId, "activation-" + Lower(executionId)); }

        internal static string Lower(string executionId)
        {
            char[] folded = executionId.ToCharArray();
            for (int i = 0; i < folded.Length; i++) if (folded[i] >= 'A' && folded[i] <= 'Z') folded[i] = (char)(folded[i] + 32);
            return new string(folded);
        }

        internal static ProcessRef Host() { return new ProcessRef(6100, Start.AddMinutes(-20), new OwnedScope("runtime-host", OwnedScopeKind.Execution)); }

        internal static ParticipantIdentity Chrome() { return new ParticipantIdentity(6200, Start.AddMinutes(-19), "Chrome"); }

        internal string[] Journal { get { lock (Gate) return _journal.ToArray(); } }

        internal void Note(string entry) { lock (Gate) _journal.Add(entry); }

        internal void ClearJournal() { lock (Gate) _journal.Clear(); }

        // [Constraint] every Acquire request's execution id and the cut it carried, in arrival order.
        internal KeyValuePair<string, MonotonicCut>[] Acquisitions { get { lock (Gate) return _acquisitions.ToArray(); } }

        internal void NoteAcquire(string executionId, MonotonicCut cut) { lock (Gate) _acquisitions.Add(new KeyValuePair<string, MonotonicCut>(executionId, cut)); }

        internal WorldExecution Find(ExecutionBinding binding)
        {
            if (binding == null || binding.ExecutionId == null) return null;
            WorldExecution found;
            lock (Gate) return _executions.TryGetValue(Lower(binding.ExecutionId), out found) && Same(found.Binding, binding) ? found : null;
        }

        internal WorldExecution[] Catalogued() { lock (Gate) return _order.Select(k => _executions[k]).Where(e => e.Recorded).ToArray(); }

        // [Constraint] a released zero-video execution: activated under the live epoch, terminal durable, recording
        //   closed, its Cleanup fact (Observed unless named) and delivery Delivered; its one producer already retired
        //   by the live host; the live grant still held. Returns that live grant.
        internal WriterGrant ReleasedLive(string executionId) { return ReleasedLive(executionId, ObservedEffect.Observed); }

        internal WriterGrant ReleasedLive(string executionId, ObservedEffect cleanup)
        {
            WorldExecution execution = Add(executionId);
            lock (Gate)
            {
                execution.Recorded = true;
                execution.Activation = Activation(execution.Binding);
                execution.Terminal = new TerminalSnapshot("terminal-" + execution.Lower, TerminalOutcome.Failed, 3, 6, null, null);
                execution.Closure = new CommandRecordingClosure(7, null);
                execution.Events.Add(Cleanup("live-cleanup", cleanup, 8));
                execution.Events.Add(new LifecycleFact("live-delivery", LifecycleFactKind.TerminalDelivery, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.Delivered, null, null, null, null, null, null, OwnClosureScope.None, null, null, null, 9));
                execution.Revision = 9;
                execution.InventoryOpen = true;
                execution.InventoryRevision = 3;
                execution.Retired.Add(new ProducerSummary(Capture(execution, 1), ProducerStanding.Retired, GrantPurpose.Live));
                execution.Epoch = LiveEpoch;
                execution.Holder = new WriterGrant(execution.Binding, LiveHolder, LiveEpoch, "fence-" + LiveEpoch, GrantPurpose.Live);
                return execution.Holder;
            }
        }

        // [Constraint] a host killed mid-run: activated, one command left Uncertain, the Chrome root recorded as a
        //   participant (and since exited), no terminal, recording open, no Cleanup; its frame producer generation 2
        //   still registered and its temporary frames present. The live tenure ended with the process, so the
        //   exclusion is free.
        internal void KilledHost(string executionId)
        {
            WorldExecution execution = Add(executionId);
            lock (Gate)
            {
                execution.Recorded = true;
                execution.Activation = Activation(execution.Binding);
                execution.Commands.Add(new CommandFact(null, CommandStage.Uncertain, null, null, UncertaintyKind.CompletionUnobserved, null, default(ContinuationKind), 0, 2));
                execution.Events.Add(new LifecycleFact("participant-3", LifecycleFactKind.Participant, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.None, TerminalDeliveryStanding.None, "participant-chrome", Chrome(), null, null, null, null, OwnClosureScope.None, null, null, null, 3));
                execution.Revision = 3;
                execution.InventoryOpen = true;
                execution.InventoryRevision = 2;
                execution.Registered.Add(Capture(execution, 2));
                execution.FramesPresent = true;
                execution.Epoch = LiveEpoch;
                execution.Ended.Add(LiveEpoch);
            }
        }

        // [Constraint] an activation recorded and nothing else yet: no terminal, recording open, no Cleanup, no
        //   inventory record.
        internal void Activated(string executionId)
        {
            WorldExecution execution = Add(executionId);
            lock (Gate)
            {
                execution.Recorded = true;
                execution.Activation = Activation(execution.Binding);
                execution.Revision = 1;
                execution.Epoch = LiveEpoch;
            }
        }

        // [Constraint] one accepted video job of the frame producer, still Pending, over two accepted frames.
        internal void WithPendingJob(string executionId)
        {
            WorldExecution execution = Find(Binding(executionId));
            lock (Gate) execution.Job = new JobRef(execution.Binding.ExecutionId, "job-1", "trigger-1", 4);
        }

        // [Constraint] the history as one settled revision, or Absent before anything was recorded.
        internal ReadExecutionResult History(WorldExecution execution)
        {
            if (execution == null || !execution.Recorded) return new ReadExecutionResult(ReadExecutionStatus.Absent, null, ReadUnavailableReason.None, RefusalExplanation.None);
            var snapshot = new ExecutionSnapshot(execution.Activation, execution.Revision, ImmutableArray.CreateRange(execution.Commands), ImmutableArray.CreateRange(execution.Events), execution.Terminal, execution.Closure);
            return new ReadExecutionResult(ReadExecutionStatus.Found, snapshot, ReadUnavailableReason.None, RefusalExplanation.None);
        }

        // [Constraint] the inventory as committed: producers, the job's frames (deletion established once its inputs
        //   retired), the job, the handoff, the seal and every open cleanup duty.
        internal EvidenceAnswer Inventory(WorldExecution execution)
        {
            if (execution == null || !execution.InventoryOpen) return new EvidenceAnswer(EvidenceReadStatus.Absent, null, EvidenceRefusal.None);
            var producers = execution.Registered.Select(p => new ProducerSummary(p, ProducerStanding.Registered, null)).Concat(execution.Retired).ToImmutableArray();
            var items = ImmutableArray<ItemSummary>.Empty;
            var jobs = ImmutableArray<JobSummary>.Empty;
            var duties = ImmutableArray.CreateBuilder<CleanupDuty>();
            if (execution.Job != null)
            {
                items = ImmutableArray.Create(Frame(execution, "frame-1"), Frame(execution, "frame-2")).Select(f => new ItemSummary(f, Capture(execution, 2), null, ImmutableArray<ItemUse>.Empty, execution.InputsRetired, execution.InputsRetired)).ToImmutableArray();
                var window = new JobWindow("window-1", null, null, false, ImmutableArray.Create(new JobFrame(Frame(execution, "frame-1"), null), new JobFrame(Frame(execution, "frame-2"), null)), ImmutableArray<EvidenceGap>.Empty);
                jobs = ImmutableArray.Create(new JobSummary(execution.Job, Capture(execution, 2), TriggerClass.InterruptionOrBoundaryLoss, execution.JobDone ? JobDisposition.Completed : JobDisposition.Pending, PendingReason.None, execution.JobDone ? Frame(execution, "output-1") : null, null, ImmutableArray.Create(window), null, null));
                if (execution.ScratchOpen) duties.Add(new CleanupDuty("duty-scratch", CleanupKind.EncoderScratch, execution.Job, "scratch-1", false));
            }
            if (execution.FramesDutyOpen) duties.Add(new CleanupDuty("duty-frames", CleanupKind.TemporaryFrames, null, "frames-1", false));
            EvidenceStage stage = execution.Handoff == null ? EvidenceStage.Open : execution.SealedDigest == null ? EvidenceStage.HandoffBound : EvidenceStage.Sealed;
            var snapshot = new EvidenceSnapshot(execution.InventoryRevision, stage, producers, items, ImmutableArray.CreateRange(execution.FinalGaps), null, jobs, execution.Handoff, execution.SealedDigest, Completeness.Unknown, ImmutableArray<string>.Empty, duties.ToImmutable());
            return new EvidenceAnswer(EvidenceReadStatus.Found, snapshot, EvidenceRefusal.None);
        }

        // [Constraint] a write is admitted only under the execution's current grant (epoch and fence).
        internal static bool Current(WorldExecution execution, WriterGrant grant)
        {
            return execution != null && grant != null && execution.Holder != null && execution.Holder.Epoch == grant.Epoch && execution.Holder.Fence == grant.Fence;
        }

        internal bool Lapsed(MonotonicCut cut) { return cut.Lapsed(Clock.GetElapsedTime(cut.EntryTimestamp)); }

        internal static ProducerRef Capture(WorldExecution execution, long generation) { return new ProducerRef(execution.Binding.ExecutionId, "capture-1", EvidenceSourceKind.BrowserFrames, generation); }

        internal static EvidenceReference Frame(WorldExecution execution, string itemId) { return new EvidenceReference(execution.Binding.ExecutionId, itemId, 3, "g1", 1000, "sha-" + itemId); }

        internal static LifecycleFact Cleanup(string identity, ObservedEffect effect, long revision)
        {
            return new LifecycleFact(identity, LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.None, effect, TerminalDeliveryStanding.None, null, null, null, null, null, null, OwnClosureScope.Execution, null, null, null, revision);
        }

        private WorldExecution Add(string executionId)
        {
            var execution = new WorldExecution(Binding(executionId));
            lock (Gate)
            {
                _executions.Add(execution.Lower, execution);
                _order.Add(execution.Lower);
            }
            return execution;
        }

        private static ActivationSnapshot Activation(ExecutionBinding binding) { return new ActivationSnapshot(binding, "invocation-1", null, null, null, null, null, 1, "meaning-1", LiveEpoch); }

        // [Constraint] ExecutionIds differing only in ASCII case name one execution; root and activation are exact.
        private static bool Same(ExecutionBinding stored, ExecutionBinding asked)
        {
            return asked.Root != null && stored.Root.Identity == asked.Root.Identity && stored.ActivationId == asked.ActivationId;
        }
    }
}
