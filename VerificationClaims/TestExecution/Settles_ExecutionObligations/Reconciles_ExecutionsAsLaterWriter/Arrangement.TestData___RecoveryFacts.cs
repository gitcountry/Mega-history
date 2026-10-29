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
    // [Constraint] small case inputs only; this is never returned by the received read port. The projection below
    //   answers one closed selection and an explicit case pin/page cursor, not a synthetic public full snapshot.
    internal sealed class RecoveryHistoryCase
    {
        internal RecoveryHistoryCase(ActivationSnapshot activation, long revision, ImmutableArray<CommandFact> commands,
            ImmutableArray<LifecycleFact> events, TerminalSnapshot terminal, CommandRecordingClosure closure)
        { Activation = activation; Revision = revision; Commands = commands; Events = events; Terminal = terminal; RecordingClosure = closure; }
        internal ActivationSnapshot Activation { get; }
        internal long Revision { get; }
        internal ImmutableArray<CommandFact> Commands { get; }
        internal ImmutableArray<LifecycleFact> Events { get; }
        internal TerminalSnapshot Terminal { get; }
        internal CommandRecordingClosure RecordingClosure { get; }
    }

    internal sealed class RecoveryInventoryCase
    {
        internal RecoveryInventoryCase(long revision, ImmutableArray<ProducerSummary> producers, ImmutableArray<JobSummary> jobs,
            ImmutableArray<ItemSummary> items, Handoff handoff, string sealedDigest, ImmutableArray<CleanupDuty> cleanup)
        { Revision = revision; Producers = producers; Jobs = jobs; Items = items; Handoff = handoff; SealedManifestDigest = sealedDigest; Cleanup = cleanup; }
        internal long Revision { get; }
        internal ImmutableArray<ProducerSummary> Producers { get; }
        internal ImmutableArray<JobSummary> Jobs { get; }
        internal ImmutableArray<ItemSummary> Items { get; }
        internal Handoff Handoff { get; }
        internal string SealedManifestDigest { get; }
        internal ImmutableArray<CleanupDuty> Cleanup { get; }
    }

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

        internal static RecoveryHistoryCase History(TerminalSnapshot terminal, CommandRecordingClosure closure, params LifecycleFact[] events)
        {
            return new RecoveryHistoryCase(Activation(), 12, ImmutableArray<CommandFact>.Empty, ImmutableArray.Create(events), terminal, closure);
        }

        // [Constraint] a host killed mid-run: no terminal, recording open, the Chrome root recorded twice (one process)
        //   and the runtime host once, no Cleanup.
        internal static RecoveryHistoryCase KilledHost()
        {
            return History(null, null, Participant(ChromeRoot(), 2), Participant(ChromeRoot(), 3), Participant(RuntimeHost(), 4));
        }

        internal static ExecutionHistoryPin HistoryPin(long revision = 12) { return new ExecutionHistoryPin(Binding(), revision, 512, new string('a', 64)); }

        internal static ExecutionHistoryPin HistoryPin(RecoveryHistoryCase history)
        { return HistoryPin(Math.Max(history.Revision, history.Events.Length == 0 ? 0 : history.Events.Max(f => f == null ? 0 : f.Revision))); }

        internal static ReadExecutionResult ReadHistory(ReadExecutionRequest request, RecoveryHistoryCase history)
        {
            ExecutionHistoryPin pin = HistoryPin(history);
            if (request.Expectation != null && request.Expectation.ExactPin != null
                && (request.Expectation.ExactPin.Revision != pin.Revision || request.Expectation.ExactPin.TailDigest != pin.TailDigest))
                return new ReadExecutionResult(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing, RefusalExplanation.None);
            ExecutionReadSelection selection = request.Selection;
            if (selection.Kind == ExecutionReadKind.Summary)
            {
                LifecycleFact cleanup = history.Events.Where(f => f != null && f.Kind == LifecycleFactKind.Cleanup).OrderByDescending(f => f.Revision).FirstOrDefault();
                long? count = history.Commands.Any(c => c == null || c.Admission == null || c.Admission.Reference == null) ? (long?)null
                    : history.Commands.Select(c => c.Admission.Reference.Sequence).Distinct().LongCount();
                var summary = new ExecutionSummary(history.Activation, history.Terminal, history.RecordingClosure, count, 0,
                    history.Events.Length, cleanup == null ? (ObservedEffect?)null : cleanup.Effect,
                    history.Events.Any(f => f != null && f.Kind == LifecycleFactKind.TerminalDelivery
                        && (f.Delivery == TerminalDeliveryStanding.Delivered || f.Delivery == TerminalDeliveryStanding.Undeliverable)));
                return new ReadExecutionResult(new ExecutionReadPage(pin, selection, summary));
            }
            ImmutableArray<LifecycleFact> events;
            if (selection.Kind == ExecutionReadKind.LifecycleIdentity)
            {
                LifecycleFact exact = history.Events.LastOrDefault(f => f != null && f.Identity == selection.Identity);
                if (exact == null) return new ReadExecutionResult(new ExecutionSelectionConclusion(pin, selection, ReadSelectionIssue.None));
                return new ReadExecutionResult(new ExecutionReadPage(pin, selection,
                    new LifecycleReadPage(ImmutableArray.Create(exact), ExecutionPageEnd.Complete, null)));
            }
            if (selection.Kind == ExecutionReadKind.ParticipantsPage)
                events = history.Events.Where(f => f != null && f.Kind == LifecycleFactKind.Participant
                    && (!selection.ParticipantRole.HasValue || f.Participant != null && f.Participant.Role == selection.ParticipantRole.Value.ToString())).ToImmutableArray();
            else if (selection.Kind == ExecutionReadKind.LifecyclePage)
            {
                LifecycleReadFilter filter = selection.LifecycleFilter;
                events = history.Events.Where(f => f != null && (filter == null || (!filter.Kind.HasValue || f.Kind == filter.Kind.Value)
                    && (!filter.Boundary.HasValue || f.Boundary == filter.Boundary.Value)
                    && (!filter.Observation.HasValue || f.Observation == filter.Observation.Value))).ToImmutableArray();
            }
            else throw new InvalidOperationException("recovery never selects command rows");
            string key = "history:" + pin.Revision + ":" + selection.Kind + ":" + selection.ParticipantRole + ":"
                + (selection.LifecycleFilter == null ? "all" : selection.LifecycleFilter.Kind + "/" + selection.LifecycleFilter.Boundary + "/" + selection.LifecycleFilter.Observation)
                + ":" + request.PageBudget.MaxItems + ":" + request.PageBudget.MaxPayloadBytes + ":";
            int from = 0;
            if (request.Continuation != null && (!request.Continuation.Token.StartsWith(key, StringComparison.Ordinal)
                || !int.TryParse(request.Continuation.Token.Substring(key.Length), out from) || from < 0 || from > events.Length))
                return new ReadExecutionResult(ReadExecutionStatus.StaleContinuation, ReadUnavailableReason.None, RefusalExplanation.None);
            ImmutableArray<LifecycleFact> rows = events.Skip(from).Take(request.PageBudget.MaxItems).ToImmutableArray();
            bool more = from + rows.Length < events.Length;
            return new ReadExecutionResult(new ExecutionReadPage(pin, selection,
                new LifecycleReadPage(rows, more ? ExecutionPageEnd.More : ExecutionPageEnd.Complete,
                    more ? new ExecutionReadCursor(key + (from + rows.Length)) : null)));
        }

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
            return ImmutableArray.Create(new ItemSummary(Frame("frame-1"), Capture(2), null, null, false, false), new ItemSummary(Frame("frame-2"), Capture(2), null, null, true, true));
        }

        internal static CleanupDuty ScratchDuty(bool done) { return ScratchDuty(1, done); }

        internal static CleanupDuty ScratchDuty(int number, bool done) { return new CleanupDuty("duty-scratch-" + number, CleanupKind.EncoderScratch, Job(number), "scratch-" + number, done); }

        internal static CleanupDuty FramesDuty(bool done) { return new CleanupDuty("duty-frames-1", CleanupKind.TemporaryFrames, null, "frames-1", done); }

        internal static Handoff BoundHandoff(long epoch)
        {
            return new Handoff(TerminalId, 1, 5, epoch);
        }

        internal static ItemSummary Item(string itemId, bool deleted) { return new ItemSummary(Frame(itemId), Capture(2), null, null, deleted, deleted); }

        internal static EvidenceAnswer Inventory(ReadEvidenceRequest request, RecoveryInventoryCase data)
        {
            var pin = new InventoryReadPin(Binding(), data.Revision, 256 + data.Revision, new string('b', 64));
            EvidenceReadSelection selection = request.Selection;
            if (request.Expected != null && request.Expected.ExactPin != null && (request.Expected.ExactPin.Revision != pin.Revision
                || request.Expected.ExactPin.CommittedEndOffset != pin.CommittedEndOffset || request.Expected.ExactPin.TailDigest != pin.TailDigest))
                return new EvidenceAnswer(EvidenceReadStatus.Changing, null, null, null, SourceReadIssue.None);
            if (selection.Kind == EvidenceReadKind.Summary)
            {
                var summary = new EvidenceSummary(data.Handoff == null ? EvidenceStage.Open : data.SealedManifestDigest == null ? EvidenceStage.HandoffBound : EvidenceStage.Sealed,
                    null, data.Handoff, data.SealedManifestDigest, Completeness.Unknown,
                    new EvidenceReadCounts(data.Producers.Length, data.Items.Length, 0, data.Jobs.Length,
                        data.Jobs.LongCount(j => j.Disposition == JobDisposition.Pending || j.Disposition == JobDisposition.Processing), data.Cleanup.LongCount(d => !d.Done)));
                return new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(pin, selection, summary), null, null, SourceReadIssue.None);
            }
            if (selection.Kind == EvidenceReadKind.Item)
            {
                EvidenceReference expected = selection.Item;
                ItemSummary item = data.Items.FirstOrDefault(i => i.Item.ItemId == expected.ItemId && i.Item.ExecutionId == expected.ExecutionId
                    && i.Item.InventoryRevision == expected.InventoryRevision && i.Item.Generation == expected.Generation && i.Item.Length == expected.Length && i.Item.Sha256 == expected.Sha256);
                return item == null ? new EvidenceAnswer(EvidenceReadStatus.Unavailable, null, null, null, SourceReadIssue.ExpectedDataMissing)
                    : new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(pin, selection, 0, ImmutableArray.Create(item), SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
            }
            if (selection.Kind == EvidenceReadKind.JobCleanup)
            {
                JobRef expected = selection.Job;
                CleanupDuty duty = data.Cleanup.FirstOrDefault(d => d.Kind == CleanupKind.EncoderScratch && d.Job != null
                    && string.Equals(d.Job.ExecutionId, expected.ExecutionId, StringComparison.OrdinalIgnoreCase) && d.Job.JobId == expected.JobId
                    && d.Job.TriggerId == expected.TriggerId && d.Job.AcceptedRevision == expected.AcceptedRevision);
                return duty == null ? new EvidenceAnswer(EvidenceReadStatus.SelectionAbsent, null,
                    new EvidenceReadConclusion(pin, selection, EvidenceSelectionIssue.None), null, SourceReadIssue.None)
                    : new EvidenceAnswer(EvidenceReadStatus.Ready, new EvidenceReadPage(pin, selection, 0, ImmutableArray.Create(duty), SourcePageEnd.Complete, null), null, null, SourceReadIssue.None);
            }
            string key = "inventory:" + pin.Revision + ":" + selection.Kind + ":" + request.FromIndex + ":" + request.PageBudget.MaxItems + ":" + request.PageBudget.MaxPayloadBytes + ":";
            int from = (int)request.FromIndex;
            if (request.Continuation != null && (!request.Continuation.Token.StartsWith(key, StringComparison.Ordinal)
                || !int.TryParse(request.Continuation.Token.Substring(key.Length), out from)))
                return new EvidenceAnswer(EvidenceReadStatus.StaleContinuation, null, null, null, SourceReadIssue.None);
            int count = selection.Kind == EvidenceReadKind.ProducersPage ? data.Producers.Length : selection.Kind == EvidenceReadKind.JobsPage ? data.Jobs.Length
                : selection.Kind == EvidenceReadKind.OpenCleanupPage ? data.Cleanup.Length : -1;
            if (from < 0 || from > count) throw new InvalidOperationException("invalid fixture inventory selection/position");
            int next = Math.Min(count, from + request.PageBudget.MaxItems);
            EvidenceReadPage page;
            if (selection.Kind == EvidenceReadKind.ProducersPage)
                page = new EvidenceReadPage(pin, selection, from, data.Producers.Skip(from).Take(next - from).ToImmutableArray(),
                    next < count ? SourcePageEnd.More : SourcePageEnd.Complete, next < count ? new EvidenceReadCursor(key + next) : null);
            else if (selection.Kind == EvidenceReadKind.JobsPage)
                page = new EvidenceReadPage(pin, selection, from, data.Jobs.Skip(from).Take(next - from).ToImmutableArray(),
                    next < count ? SourcePageEnd.More : SourcePageEnd.Complete, next < count ? new EvidenceReadCursor(key + next) : null);
            else
            {
                var open = ImmutableArray.CreateBuilder<CleanupDuty>();
                next = from;
                while (next < count && open.Count < request.PageBudget.MaxItems)
                {
                    CleanupDuty duty = data.Cleanup[next++];
                    if (!duty.Done) open.Add(duty);
                }
                page = new EvidenceReadPage(pin, selection, from, open.ToImmutable(), next < count ? SourcePageEnd.More : SourcePageEnd.Complete,
                    next < count ? new EvidenceReadCursor(key + next) : null);
            }
            return new EvidenceAnswer(EvidenceReadStatus.Ready, page, null, null, SourceReadIssue.None);
        }

        internal static SourceManifest Manifest() { return new SourceManifest(new SealedSourceReference(Binding(), ManifestDigest, 7, SealedSourceEncoding.PinnedManifest),
            new SealedSourceCounts(0, 0, 0, 0, 0, 0), null, null, Completeness.Complete, null); }

        internal static PublicationRef Publication() { return new PublicationRef(ExecutionId, "namespace-1", ManifestDigest, new PublishedFile("foundation-1", 0, "foundation-digest"), 0, 4); }
    }
}
