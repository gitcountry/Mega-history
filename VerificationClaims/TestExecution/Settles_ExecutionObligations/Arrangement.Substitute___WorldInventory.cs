// ◆ Consumer-local evidence-inventory neighbour over the world's state: producer retirement, input retirement, the
//   handoff, seal and cleanup records, and the inventory read, each by the inventory's public Contract and journaled.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldInventory : IEvidenceIntake, IVideoJobs, IEvidenceFinalization, IEvidenceRead
    {
        private readonly ObligationsWorld _world;

        internal WorldInventory(ObligationsWorld world) { _world = world; }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                _world.Note("ReadEvidence " + request.Binding.ExecutionId);
                if (_world.Lapsed(request.Cut)) return new EvidenceAnswer(EvidenceReadStatus.Expired, null, EvidenceRefusal.None);
                return _world.Inventory(_world.Find(request.Binding));
            }
        }

        // [Constraint] a registered generation is retired with its final gaps; an already retired one is Existing.
        public ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("RetireProducer " + execution.Binding.ExecutionId + " generation " + request.Producer.Generation);
                if (_world.Lapsed(request.Cut)) return new ProducerAnswer(ProducerStatus.Expired, 0, EvidenceRefusal.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new ProducerAnswer(ProducerStatus.StaleAuthority, 0, EvidenceRefusal.None);
                ProducerRef registered = execution.Registered.FirstOrDefault(p => p.ProducerId == request.Producer.ProducerId && p.Generation == request.Producer.Generation);
                if (registered == null) return new ProducerAnswer(ProducerStatus.Existing, 0, EvidenceRefusal.None);
                execution.Registered.Remove(registered);
                execution.Retired.Add(new ProducerSummary(registered, ProducerStanding.Retired, request.Grant.Purpose));
                execution.FinalGaps.AddRange(request.FinalGaps);
                execution.InventoryRevision++;
                return new ProducerAnswer(ProducerStatus.Retired, request.FinalGaps.Length, EvidenceRefusal.None);
            }
        }

        // [Constraint] requires every producer retired and the record's durable terminal; freezes the open job (if
        //   any), Seal and Publish under the grant's epoch; an unremoved temporary directory becomes a duty. An equal
        //   retry is Existing; another terminal is a Conflict.
        public HandoffAnswer BindHandoff(HandoffRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("BindHandoff " + execution.Binding.ExecutionId + " epoch " + request.Grant.Epoch);
                if (_world.Lapsed(request.Cut)) return new HandoffAnswer(HandoffStatus.Expired, null, HandoffOwedReason.None, EvidenceRefusal.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new HandoffAnswer(HandoffStatus.StaleAuthority, null, HandoffOwedReason.None, EvidenceRefusal.None);
                if (execution.Handoff != null)
                {
                    return execution.Handoff.TerminalIdentity == request.TerminalIdentity
                        ? new HandoffAnswer(HandoffStatus.Existing, execution.Handoff, HandoffOwedReason.None, EvidenceRefusal.None)
                        : new HandoffAnswer(HandoffStatus.Refused, null, HandoffOwedReason.None, EvidenceRefusal.Conflict);
                }
                if (execution.Registered.Count > 0) return new HandoffAnswer(HandoffStatus.Owed, null, HandoffOwedReason.ProducersNotRetired, EvidenceRefusal.None);
                if (execution.Terminal == null || execution.Terminal.Identity != request.TerminalIdentity) return new HandoffAnswer(HandoffStatus.Owed, null, HandoffOwedReason.TerminalNotDurable, EvidenceRefusal.None);
                var work = ImmutableArray.CreateBuilder<OwedWork>();
                int frozen = 0;
                if (execution.Job != null && !execution.JobDone)
                {
                    work.Add(new OwedWork(OwedWorkKind.Job, execution.Job, ImmutableArray.Create(ObligationsWorld.Frame(execution, "frame-1"), ObligationsWorld.Frame(execution, "frame-2"))));
                    frozen = 1;
                }
                work.Add(new OwedWork(OwedWorkKind.Seal, null, ImmutableArray<EvidenceReference>.Empty));
                work.Add(new OwedWork(OwedWorkKind.Publish, null, ImmutableArray<EvidenceReference>.Empty));
                execution.Handoff = new Handoff(request.TerminalIdentity, frozen, work.ToImmutable(), ++execution.InventoryRevision, request.Grant.Epoch);
                if (!request.TemporaryFramesRemoved) execution.FramesDutyOpen = true;
                return new HandoffAnswer(HandoffStatus.Bound, execution.Handoff, HandoffOwedReason.None, EvidenceRefusal.None);
            }
        }

        // [Constraint] ready once the handoff is bound and every job terminal; an equal retry is Existing.
        public SealAnswer SealEvidenceSource(SealRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("SealEvidenceSource " + execution.Binding.ExecutionId);
                if (_world.Lapsed(request.Cut)) return new SealAnswer(SealStatus.Expired, null, ImmutableArray<SealNotReadyReason>.Empty, EvidenceRefusal.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new SealAnswer(SealStatus.StaleAuthority, null, ImmutableArray<SealNotReadyReason>.Empty, EvidenceRefusal.None);
                if (execution.SealedDigest != null) return new SealAnswer(SealStatus.Existing, Manifest(execution), ImmutableArray<SealNotReadyReason>.Empty, EvidenceRefusal.None);
                if (execution.Handoff == null) return new SealAnswer(SealStatus.NotReady, null, ImmutableArray.Create(SealNotReadyReason.HandoffNotBound), EvidenceRefusal.None);
                if (execution.Job != null && !execution.JobDone) return new SealAnswer(SealStatus.NotReady, null, ImmutableArray.Create(SealNotReadyReason.JobsNotTerminal), EvidenceRefusal.None);
                execution.SealedDigest = "manifest-" + execution.Lower;
                execution.InventoryRevision++;
                return new SealAnswer(SealStatus.Sealed, Manifest(execution), ImmutableArray<SealNotReadyReason>.Empty, EvidenceRefusal.None);
            }
        }

        // [Constraint] closes the named duty unless the outcome is Remaining.
        public CleanupAnswer RecordCleanup(CleanupRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("RecordCleanup " + execution.Binding.ExecutionId + " " + request.DutyId + " " + request.Outcome);
                if (_world.Lapsed(request.Cut)) return new CleanupAnswer(CleanupStatus.Expired, EvidenceRefusal.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new CleanupAnswer(CleanupStatus.StaleAuthority, EvidenceRefusal.None);
                bool closes = request.Outcome != CleanupOutcome.Remaining;
                if (request.DutyId == "duty-scratch") execution.ScratchOpen = execution.ScratchOpen && !closes;
                else if (request.DutyId == "duty-frames") execution.FramesDutyOpen = execution.FramesDutyOpen && !closes;
                else return new CleanupAnswer(CleanupStatus.Refused, EvidenceRefusal.Invalid);
                execution.InventoryRevision++;
                return new CleanupAnswer(CleanupStatus.Done, EvidenceRefusal.None);
            }
        }

        public RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                WorldExecution execution = _world.Find(request.Grant.Binding);
                _world.Note("RetireInputs " + execution.Binding.ExecutionId + " " + string.Join(",", request.Inputs.Select(i => i.ItemId)));
                if (_world.Lapsed(request.Cut)) return new RetireInputsAnswer(RetireInputsStatus.Expired, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<KeptInput>.Empty, EvidenceRefusal.None);
                if (!ObligationsWorld.Current(execution, request.Grant)) return new RetireInputsAnswer(RetireInputsStatus.StaleAuthority, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<KeptInput>.Empty, EvidenceRefusal.None);
                execution.InputsRetired = true;
                execution.InventoryRevision++;
                return new RetireInputsAnswer(RetireInputsStatus.Retired, request.Inputs, ImmutableArray<EvidenceReference>.Empty, ImmutableArray<KeptInput>.Empty, EvidenceRefusal.None);
            }
        }

        public ProducerAnswer RegisterProducer(RegisterProducerRequest request, CancellationToken cancellation) { throw Unreached("RegisterProducer"); }
        public AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation) { throw Unreached("AcceptCandidate"); }
        public GapAnswer RecordGap(GapRequest request, CancellationToken cancellation) { throw Unreached("RecordGap"); }
        public SamplesAnswer RecordSamples(SamplesRequest request, CancellationToken cancellation) { throw Unreached("RecordSamples"); }
        public JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation) { throw Unreached("AcceptVideoWork"); }
        public ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation) { throw Unreached("RecordWorkProgress"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw Unreached("ReadSeries"); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw Unreached("OpenSource"); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw Unreached("ReadPayload"); }

        private static SourceManifest Manifest(WorldExecution execution)
        {
            return new SourceManifest(execution.Binding.ExecutionId, execution.SealedDigest, execution.InventoryRevision, ImmutableArray<ManifestEntry>.Empty, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, null, null, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty, null);
        }

        private static Exception Unreached(string operation) { return new InvalidOperationException(operation + " is not part of this box's use of the inventory"); }
    }
}
