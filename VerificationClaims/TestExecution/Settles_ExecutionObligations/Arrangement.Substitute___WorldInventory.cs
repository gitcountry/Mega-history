// ◆ Consumer-local evidence-inventory neighbour over the world's state: producer retirement, input retirement, the
//   handoff, seal and cleanup records, and the inventory read, each by the inventory's public Contract and journaled.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    internal sealed class WorldInventory : IEvidenceIntake, IVideoJobs, IEvidenceFinalization, IEvidenceRead
    {
        private readonly ObligationsWorld _world;
        private readonly Dictionary<WorldExecution, Dictionary<long, InventoryPrefix>> _prefixes = new Dictionary<WorldExecution, Dictionary<long, InventoryPrefix>>();
        private readonly Dictionary<string, InventoryRead> _reads = new Dictionary<string, InventoryRead>();

        internal WorldInventory(ObligationsWorld world) { _world = world; }

        internal int ReadHolds { get { lock (_world.Gate) return _reads.Count; } }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            lock (_world.Gate)
            {
                _world.Note("ReadEvidence " + request.Binding.ExecutionId);
                if (cancellation.IsCancellationRequested) return Unread(EvidenceReadStatus.Cancelled);
                if (_world.Lapsed(request.Cut)) return Unread(EvidenceReadStatus.Expired);
                if (request.PageBudget.MaxItems <= 0 || request.PageBudget.MaxPayloadBytes < 64 * 1024 || request.WorkBudget.MaxInputBytes < 1024 * 1024)
                    throw new InvalidOperationException("this finite corpus requires the explicit box TEST read profile");
                WorldExecution execution = _world.Find(request.Binding);
                InventoryReadPin expected = request.Expected == null ? null : request.Expected.ExactPin;
                if (execution == null || !execution.InventoryOpen)
                {
                    bool missingExpected = expected != null || request.Expected != null && request.Expected.MinimumRevision != 0;
                    return new EvidenceAnswer(missingExpected ? EvidenceReadStatus.Unavailable : EvidenceReadStatus.Absent, null, null, null,
                        missingExpected ? SourceReadIssue.ExpectedDataMissing : SourceReadIssue.None);
                }
                Dictionary<long, InventoryPrefix> versions;
                if (!_prefixes.TryGetValue(execution, out versions)) _prefixes.Add(execution, versions = new Dictionary<long, InventoryPrefix>());
                InventoryPrefix prefix;
                if (expected != null)
                {
                    if (!versions.TryGetValue(expected.Revision, out prefix) || !SamePin(prefix.Pin, expected))
                        return new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ExpectedDataMissing);
                }
                else if (!versions.TryGetValue(execution.InventoryRevision, out prefix))
                {
                    prefix = new InventoryPrefix(execution);
                    versions.Add(execution.InventoryRevision, prefix);
                }
                if (request.Expected != null && prefix.Pin.Revision < request.Expected.MinimumRevision)
                    return new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ExpectedDataMissing);
                EvidenceReadSelection selection = request.Selection;
                if (selection.Kind == EvidenceReadKind.Summary)
                {
                    if (request.Continuation != null) return Unread(EvidenceReadStatus.StaleContinuation);
                    return Ready(new EvidenceReadPage(prefix.Pin, selection, prefix.Summary));
                }
                if (selection.Kind == EvidenceReadKind.Item)
                {
                    ItemSummary item = prefix.Items.FirstOrDefault(i => SameItem(i.Item, selection.Item));
                    return item == null ? new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ExpectedDataMissing)
                        : Ready(new EvidenceReadPage(prefix.Pin, selection, 0, ImmutableArray.Create(item), SourcePageEnd.Complete, null));
                }
                if (selection.Kind == EvidenceReadKind.Job || selection.Kind == EvidenceReadKind.JobCleanup)
                {
                    if (selection.Kind == EvidenceReadKind.Job)
                    {
                        JobSummary job = prefix.Jobs.FirstOrDefault(j => SameJob(j.Job, selection.Job));
                        return job == null ? new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ExpectedDataMissing)
                            : Ready(new EvidenceReadPage(prefix.Pin, selection, 0, ImmutableArray.Create(job), SourcePageEnd.Complete, null));
                    }
                    CleanupDuty duty = prefix.Cleanup.FirstOrDefault(d => d.Kind == CleanupKind.EncoderScratch && SameJob(d.Job, selection.Job));
                    return duty == null ? new EvidenceAnswer(EvidenceReadStatus.SelectionAbsent, null,
                        new EvidenceReadConclusion(prefix.Pin, selection, EvidenceSelectionIssue.None), null, SourceReadIssue.None)
                        : Ready(new EvidenceReadPage(prefix.Pin, selection, 0, ImmutableArray.Create(duty), SourcePageEnd.Complete, null));
                }
                InventoryRead state = null;
                int from = checked((int)request.FromIndex);
                if (request.Continuation != null)
                {
                    if (!_reads.TryGetValue(request.Continuation.Token, out state)) return Unread(EvidenceReadStatus.StaleContinuation);
                    if (!SamePin(state.Prefix.Pin, prefix.Pin) || state.Kind != selection.Kind || state.From != request.FromIndex
                        || state.Items != request.PageBudget.MaxItems || state.Bytes != request.PageBudget.MaxPayloadBytes)
                        return new EvidenceAnswer(EvidenceReadStatus.Refused, null, null, null, SourceReadIssue.Invalid);
                    from = state.Position;
                }
                int count = selection.Kind == EvidenceReadKind.ProducersPage ? prefix.Producers.Length : selection.Kind == EvidenceReadKind.JobsPage ? prefix.Jobs.Length
                    : selection.Kind == EvidenceReadKind.OpenCleanupPage ? prefix.Cleanup.Length : -1;
                if (from < 0 || from > count) throw new InvalidOperationException("this box does not reach that inventory selection/ordinal");
                int take = Math.Min(count - from, request.PageBudget.MaxItems);
                int position = from + take;
                ImmutableArray<CleanupDuty> open = ImmutableArray<CleanupDuty>.Empty;
                if (selection.Kind == EvidenceReadKind.OpenCleanupPage)
                {
                    var selected = ImmutableArray.CreateBuilder<CleanupDuty>();
                    position = from;
                    while (position < count && selected.Count < request.PageBudget.MaxItems)
                    {
                        CleanupDuty duty = prefix.Cleanup[position++];
                        if (!duty.Done) selected.Add(duty);
                    }
                    open = selected.ToImmutable();
                }
                bool more = position < count;
                EvidenceReadCursor next = null;
                if (more)
                {
                    next = request.Continuation ?? new EvidenceReadCursor(Guid.NewGuid().ToString("N"));
                    _reads[next.Token] = new InventoryRead(prefix, selection.Kind, request.FromIndex, position, request.PageBudget.MaxItems, request.PageBudget.MaxPayloadBytes);
                }
                else if (request.Continuation != null) _reads.Remove(request.Continuation.Token);
                if (selection.Kind == EvidenceReadKind.ProducersPage)
                    return Ready(new EvidenceReadPage(prefix.Pin, selection, from, prefix.Producers.Skip(from).Take(take).ToImmutableArray(), more ? SourcePageEnd.More : SourcePageEnd.Complete, next));
                if (selection.Kind == EvidenceReadKind.JobsPage)
                    return Ready(new EvidenceReadPage(prefix.Pin, selection, from, prefix.Jobs.Skip(from).Take(take).ToImmutableArray(), more ? SourcePageEnd.More : SourcePageEnd.Complete, next));
                return Ready(new EvidenceReadPage(prefix.Pin, selection, from, open, more ? SourcePageEnd.More : SourcePageEnd.Complete, next));
            }
        }

        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { lock (_world.Gate) if (cursor != null) _reads.Remove(cursor.Token); }

        // [Constraint] frozen small scenario facts at their actual committed inventory revision. There is no public
        //   aggregate answer: callers receive one summary, bounded page or qualified exact row. Source byte-format
        //   integrity is outside these consumer-local substitutes, not certified by constructing this pin.
        private sealed class InventoryPrefix
        {
            internal InventoryPrefix(WorldExecution execution)
            {
                Pin = new InventoryReadPin(execution.Binding, execution.InventoryRevision, execution.InventoryRevision * 128, new string('b', 64));
                Producers = execution.Registered.Select(p => new ProducerSummary(p, ProducerStanding.Registered, null)).Concat(execution.Retired).ToImmutableArray();
                Items = ImmutableArray<ItemSummary>.Empty;
                Jobs = ImmutableArray<JobSummary>.Empty;
                var cleanup = ImmutableArray.CreateBuilder<CleanupDuty>();
                if (execution.Job != null)
                {
                    Items = ImmutableArray.Create(ObligationsWorld.Frame(execution, "frame-1"), ObligationsWorld.Frame(execution, "frame-2"))
                        .Select(f => new ItemSummary(f, ObligationsWorld.Capture(execution, 2), null,
                            new ItemUseSummary(f, ItemUseSetStanding.Present, 0, false, false), execution.InputsRetired, execution.InputsRetired)).ToImmutableArray();
                    var window = new JobWindow("window-1", null, null, false,
                        ImmutableArray.Create(new JobFrame(ObligationsWorld.Frame(execution, "frame-1"), null), new JobFrame(ObligationsWorld.Frame(execution, "frame-2"), null)), ImmutableArray<EvidenceGap>.Empty);
                    Jobs = ImmutableArray.Create(new JobSummary(execution.Job, ObligationsWorld.Capture(execution, 2), TriggerClass.InterruptionOrBoundaryLoss,
                        execution.JobDone ? JobDisposition.Completed : JobDisposition.Pending, PendingReason.None,
                        execution.JobDone ? ObligationsWorld.Frame(execution, "output-1") : null, null, ImmutableArray.Create(window), null, null));
                    if (execution.JobDone) cleanup.Add(new CleanupDuty("duty-scratch", CleanupKind.EncoderScratch, execution.Job, "scratch-1", !execution.ScratchOpen));
                }
                if (execution.FramesDutyRecorded) cleanup.Add(new CleanupDuty("duty-frames", CleanupKind.TemporaryFrames, null, "frames-1", !execution.FramesDutyOpen));
                Cleanup = cleanup.ToImmutable();
                Summary = new EvidenceSummary(execution.Handoff == null ? EvidenceStage.Open : execution.SealedDigest == null ? EvidenceStage.HandoffBound : EvidenceStage.Sealed,
                    null, execution.Handoff, execution.SealedDigest, Completeness.Unknown,
                    new EvidenceReadCounts(Producers.Length, Items.Length, execution.FinalGaps.Count, Jobs.Length,
                        Jobs.LongCount(j => j.Disposition == JobDisposition.Pending || j.Disposition == JobDisposition.Processing), Cleanup.LongCount(d => !d.Done)));
            }
            internal InventoryReadPin Pin { get; }
            internal EvidenceSummary Summary { get; }
            internal ImmutableArray<ProducerSummary> Producers { get; }
            internal ImmutableArray<ItemSummary> Items { get; }
            internal ImmutableArray<JobSummary> Jobs { get; }
            internal ImmutableArray<CleanupDuty> Cleanup { get; }
        }

        private sealed class InventoryRead
        {
            internal InventoryRead(InventoryPrefix prefix, EvidenceReadKind kind, long from, int position, int items, long bytes)
            { Prefix = prefix; Kind = kind; From = from; Position = position; Items = items; Bytes = bytes; }
            internal InventoryPrefix Prefix { get; }
            internal EvidenceReadKind Kind { get; }
            internal long From { get; }
            internal int Position { get; }
            internal int Items { get; }
            internal long Bytes { get; }
        }

        private static EvidenceAnswer Ready(EvidenceReadPage page) { return new EvidenceAnswer(EvidenceReadStatus.Ready, page, null, null, SourceReadIssue.None); }
        private static EvidenceAnswer Unread(EvidenceReadStatus status) { return new EvidenceAnswer(status, null, null, null, SourceReadIssue.None); }
        private static bool SamePin(InventoryReadPin a, InventoryReadPin b)
        {
            return a != null && b != null && a.Binding != null && b.Binding != null && a.Binding.Root != null && b.Binding.Root != null
                && a.Binding.Root.Identity == b.Binding.Root.Identity && a.Binding.ActivationId == b.Binding.ActivationId
                && ObligationsWorld.Lower(a.Binding.ExecutionId) == ObligationsWorld.Lower(b.Binding.ExecutionId)
                && a.Revision == b.Revision && a.CommittedEndOffset == b.CommittedEndOffset && a.TailDigest == b.TailDigest;
        }
        private static bool SameItem(EvidenceReference a, EvidenceReference b)
        {
            return a != null && b != null && ObligationsWorld.Lower(a.ExecutionId) == ObligationsWorld.Lower(b.ExecutionId) && a.ItemId == b.ItemId
                && a.InventoryRevision == b.InventoryRevision && a.Generation == b.Generation && a.Length == b.Length && a.Sha256 == b.Sha256;
        }
        private static bool SameJob(JobRef a, JobRef b)
        {
            return a != null && b != null && ObligationsWorld.Lower(a.ExecutionId) == ObligationsWorld.Lower(b.ExecutionId)
                && a.JobId == b.JobId && a.TriggerId == b.TriggerId && a.AcceptedRevision == b.AcceptedRevision;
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
                int frozen = execution.Job != null && !execution.JobDone ? 1 : 0;
                execution.Handoff = new Handoff(request.TerminalIdentity, frozen, ++execution.InventoryRevision, request.Grant.Epoch);
                if (!request.TemporaryFramesRemoved) execution.FramesDutyOpen = execution.FramesDutyRecorded = true;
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
        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation) { throw Unreached("ReadSourcePage"); }
        public void ReleaseSourceRead(SourceReadCursor cursor) { }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw Unreached("ReadPayload"); }

        private static SourceManifest Manifest(WorldExecution execution)
        {
            // [Constraint] this consumer reads only the committed source reference from SealAnswer. The source-page
            //   representation is not this fixture's subject: its counts/header stay unestablished, never fake Empty.
            return new SourceManifest(new SealedSourceReference(execution.Binding, execution.SealedDigest, execution.InventoryRevision, SealedSourceEncoding.PinnedManifest),
                new SealedSourceCounts(null, null, null, null, null, null),
                null, null, Completeness.Complete, null);
        }

        private static Exception Unreached(string operation) { return new InvalidOperationException(operation + " is not part of this box's use of the inventory"); }
    }
}
