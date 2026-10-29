// ◆ Closed review rows for one execution (commands, lifecycle facts, entries, jobs, triggers, gaps) and filters,
//   each field set only where a case constrains it, so an unknown field is exactly the one a case leaves null.
using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    // [Constraint] Per-case original use rows are explicit owner input, separate from the compact public header.
    //   Capture copies only test-owned membership; it does not derive a filter result or production qualification.
    internal sealed class ReviewItemRows
    {
        private readonly List<KeyValuePair<EvidenceReference, ImmutableArray<ItemUse>>> _rows =
            new List<KeyValuePair<EvidenceReference, ImmutableArray<ItemUse>>>();
        internal IndexEntry Entry(string itemId, ItemUse[] uses, string producer = "producer-frames", string session = null,
            long? capturedTick = 200, string domain = ReviewRows.Domain, SealedPayload payload = SealedPayload.Present, long? receiptTick = null)
        {
            EvidenceReference item = ReviewRows.Item(itemId);
            var occurrence = new SourceOccurrence("occ-" + itemId, session == null ? null : new ObservedSession(session, 1),
                capturedTick == null ? null : ReviewRows.At(capturedTick.Value, domain, receiptTick), false, new ContentBinding(item.Length, item.Sha256));
            ImmutableArray<ItemUse> actual = uses == null ? default(ImmutableArray<ItemUse>) : ImmutableArray.Create(uses);
            Set(item, actual);
            return new IndexEntry(item, producer == null ? null : ReviewRows.Producer(producer), occurrence,
                Summary(item, actual), payload, true);
        }
        internal static ItemUseSummary Summary(EvidenceReference item, ImmutableArray<ItemUse> uses)
        {
            bool still = false, video = !uses.IsDefaultOrEmpty;
            if (!uses.IsDefault) foreach (ItemUse use in uses)
            { still |= use != null && use.Role == ItemRole.AdmittedStill; video &= use != null && use.Role == ItemRole.VideoInput; }
            return new ItemUseSummary(item, uses.IsDefault ? ItemUseSetStanding.Missing : ItemUseSetStanding.Present,
                uses.IsDefault ? (long?)null : uses.Length, uses.IsDefault ? (bool?)null : still, uses.IsDefault ? (bool?)null : video);
        }
        internal void Set(EvidenceReference item, ImmutableArray<ItemUse> uses)
        {
            for (int at = 0; at < _rows.Count; at++)
                if (Same(_rows[at].Key, item)) { _rows[at] = new KeyValuePair<EvidenceReference, ImmutableArray<ItemUse>>(item, uses); return; }
            _rows.Add(new KeyValuePair<EvidenceReference, ImmutableArray<ItemUse>>(item, uses));
        }
        internal ImmutableArray<ItemUse> Get(EvidenceReference item)
        {
            foreach (var row in _rows) if (Same(row.Key, item)) return row.Value;
            throw new InvalidOperationException("use rows were not scripted for this exact parent");
        }
        internal ReviewItemRows Capture()
        {
            var copy = new ReviewItemRows();
            foreach (var row in _rows) copy._rows.Add(row);
            return copy;
        }
        private static bool Same(EvidenceReference a, EvidenceReference b)
        {
            if (a == null || b == null || a.ExecutionId.Length != b.ExecutionId.Length) return false;
            for (int at = 0; at < a.ExecutionId.Length; at++)
            {
                char x = a.ExecutionId[at], y = b.ExecutionId[at];
                if (x >= 'A' && x <= 'Z') x = (char)(x + 32);
                if (y >= 'A' && y <= 'Z') y = (char)(y + 32);
                if (x != y) return false;
            }
            return a.ItemId == b.ItemId && a.InventoryRevision == b.InventoryRevision && a.Generation == b.Generation &&
                a.Length == b.Length && a.Sha256 == b.Sha256;
        }
    }
    internal static class ReviewRows
    {
        internal const string ExecutionId = "exec-r7";
        internal const string Domain = "clock-review";

        private static readonly DateTimeOffset Utc = new DateTimeOffset(2026, 10, 26, 10, 0, 0, TimeSpan.Zero);

        internal static ObservationTime At(long tick, string domain = Domain, long? receiptTick = null)
        {
            return new ObservationTime(domain, true, tick, receiptTick ?? tick, Disposition.Observed, Utc, Utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static string Hex(char digit)
        {
            return new string(digit, 64);
        }

        internal static CommandReference CommandRef(long sequence)
        {
            return new CommandReference(ExecutionId, "adm-" + sequence, sequence);
        }

        // [Constraint] a completed command at admission revision `revision`; its session is its result's.
        internal static TimelineEntry Command(long sequence, long revision, string session = null, long? startedTick = 100, string domain = Domain)
        {
            ObservedSession observed = session == null ? null : new ObservedSession(session, 1);
            var observations = new CommandObservations("ok", ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable, ImmutableArray<ResultPoll>.Empty, observed, null, true, true, null, At(500));
            var admission = new CommandAdmission(CommandRef(sequence), null, EffectiveClassification.Neutral, startedTick == null ? null : At(startedTick.Value, domain), revision);
            var fact = new CommandFact(admission, CommandStage.Completed, null, new ObjectiveResult(ObjectiveResultKind.Succeeded, observations), UncertaintyKind.None, null, ContinuationKind.Continue, 0, revision + 1);
            return new TimelineEntry(TimelineEntryKind.Command, fact, null);
        }

        internal static LifecycleFact Fact(string identity, long revision, long? commandSequence = null, string session = null, long? observedTick = 300)
        {
            return new LifecycleFact(identity, LifecycleFactKind.Cleanup, BoundaryKind.None, BoundaryObservationKind.None, ObservedEffect.Observed, TerminalDeliveryStanding.None, null, null,
                commandSequence == null ? null : CommandRef(commandSequence.Value), observedTick == null ? null : At(observedTick.Value), null, null, OwnClosureScope.None, null,
                session == null ? null : new ObservedSession(session, 1), null, revision);
        }

        internal static TimelineEntry Lifecycle(string identity, long revision, long? commandSequence = null, string session = null, long? observedTick = 300)
        {
            return new TimelineEntry(TimelineEntryKind.Lifecycle, null, Fact(identity, revision, commandSequence, session, observedTick));
        }

        internal static EvidenceReference Item(string itemId, long revision = 4)
        {
            return new EvidenceReference(ExecutionId, itemId, revision, "gen-" + itemId, 1000 + revision, Hex('a'));
        }

        internal static ProducerRef Producer(string producerId)
        {
            return new ProducerRef(ExecutionId, producerId, EvidenceSourceKind.BrowserFrames, 1);
        }

        internal static ItemUse Use(ItemRole role, long? commandSequence = null, string windowId = "")
        {
            return new ItemUse(role, EvidenceRequirement.Required, commandSequence == null ? null : CommandRef(commandSequence.Value), windowId, null);
        }

        internal static SealedJob Job(string jobId, string triggerId, EvidenceReference output, params EvidenceReference[] frames)
        {
            var jobFrames = new JobFrame[frames.Length];
            for (int i = 0; i < frames.Length; i++) jobFrames[i] = new JobFrame(frames[i], null);
            var window = new JobWindow("window-" + jobId, At(150), At(250), false, ImmutableArray.Create(jobFrames), ImmutableArray<EvidenceGap>.Empty);
            return new SealedJob(new JobRef(ExecutionId, jobId, triggerId, 9), Producer("producer-frames"), TriggerClass.BlockingFailure, output == null ? JobDisposition.Pending : JobDisposition.Completed, output, null, ImmutableArray.Create(window), null);
        }

        internal static TriggerFact Trigger(string triggerId, long? commandSequence = null, long? observedTick = 400, string footageGapId = null, params string[] jobIds)
        {
            var jobs = new JobRef[jobIds.Length];
            for (int i = 0; i < jobIds.Length; i++) jobs[i] = new JobRef(ExecutionId, jobIds[i], triggerId, 9);
            return new TriggerFact(triggerId, TriggerClass.BlockingFailure, new TriggerSource(TriggerSourceKind.Command, "adm-" + commandSequence), commandSequence == null ? null : CommandRef(commandSequence.Value),
                observedTick == null ? null : At(observedTick.Value), ContinuationKind.Stop, false, EvidenceRequirement.Required, ImmutableArray.Create(jobs), footageGapId, null);
        }

        internal static EvidenceGap Gap(string gapId, long? fromTick = 120, long? toTick = 180, string domain = Domain)
        {
            return new EvidenceGap(gapId, null, EvidenceRequirement.Required, GapKind.CaptureMissing, "stage", fromTick == null ? null : At(fromTick.Value, domain), toTick == null ? null : At(toTick.Value, domain), "");
        }

        internal static ReviewFilter Filter(long from = 0, long to = long.MaxValue, ItemRole[] roles = null, bool gapsOnly = false, ObservationTime capturedFrom = null, ObservationTime capturedTo = null,
            string[] producers = null, SealedPayload[] availability = null, string[] windows = null, string[] triggers = null, string[] sessions = null)
        {
            return new ReviewFilter(from, to, roles == null ? default(ImmutableArray<ItemRole>) : ImmutableArray.Create(roles), gapsOnly, capturedFrom, capturedTo,
                producers == null ? default(ImmutableArray<string>) : ImmutableArray.Create(producers), availability == null ? default(ImmutableArray<SealedPayload>) : ImmutableArray.Create(availability),
                windows == null ? default(ImmutableArray<string>) : ImmutableArray.Create(windows), triggers == null ? default(ImmutableArray<string>) : ImmutableArray.Create(triggers),
                sessions == null ? default(ImmutableArray<string>) : ImmutableArray.Create(sessions));
        }
    }
}
