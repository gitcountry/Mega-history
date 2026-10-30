// ◆ Closed inventory row/delta values for codec and store cases; distinctive original fields and ordered use appends.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] values exercise the lossless promises: null and empty text, an unpaired surrogate, a default and an
    //   empty array, the last member of every enum, a non-zero UTC offset, and present and absent optional values.
    internal static class InventorySpecimen
    {
        internal static ExecutionBinding Binding(string root, string id = "exec-1", string activation = "act-1")
        {
            return new ExecutionBinding(new StorageRoot(root), id, activation);
        }

        internal static ObservationTime Time(long tick, bool known = true)
        {
            var before = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.FromHours(-4));
            return new ObservationTime("boot-\uD800x", known, tick, tick + 3, Disposition.Unavailable, before, before.AddTicks(9), TimeShape.Interval, TimeSpan.FromTicks(7));
        }

        internal static ProducerRef Producer(long generation = 1) { return new ProducerRef("exec-1", "capture", EvidenceSourceKind.FailureVideo, generation); }

        internal static ItemSummary Item(string itemId, long revision, ImmutableArray<ItemUse> uses, bool marked = false, bool deleted = false)
        {
            var occurrence = new SourceOccurrence("frame-" + itemId, new ObservedSession("", 2), Time(10), true, new ContentBinding(100, "ab12"));
            var reference = new EvidenceReference("exec-1", itemId, revision, itemId + "-r" + revision.ToString(System.Globalization.CultureInfo.InvariantCulture), 100, "ab12");
            return new ItemSummary(reference, Producer(), occurrence, UseSummary(reference, uses), marked, deleted);
        }

        internal static ItemSummary BareItem(string itemId)
        {
            var occurrence = new SourceOccurrence(null, null, null, false, null);
            var reference = new EvidenceReference(null, itemId, 0, null, 0, null);
            return new ItemSummary(reference, null, occurrence,
                new ItemUseSummary(reference, ItemUseSetStanding.Missing, null, null, null), false, false);
        }

        private static ItemUseSummary UseSummary(EvidenceReference item, ImmutableArray<ItemUse> uses)
        {
            if (uses.IsDefault) return new ItemUseSummary(item, ItemUseSetStanding.Missing, null, null, null);
            bool? still = false, videoOnly = uses.Length != 0;
            foreach (ItemUse use in uses)
            {
                if (use == null) { if (still != true) still = null; if (videoOnly != false) videoOnly = null; }
                else
                {
                    if (use.Role == ItemRole.AdmittedStill) still = true;
                    if (use.Role != ItemRole.VideoInput) videoOnly = false;
                }
            }
            return new ItemUseSummary(item, ItemUseSetStanding.Present, uses.Length, still, videoOnly);
        }

        internal static ItemUse Window() { return new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Required, new CommandReference("exec-1", "adm-3", 3), "w-1", TriggerClass.EvidenceDegradation); }
        internal static ItemUse Still() { return new ItemUse(ItemRole.VideoOutput, EvidenceRequirement.Optional, null, "", null); }

        internal static EvidenceGap Gap(string id, string diagnostics = "lost")
        {
            var obligation = new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Optional, TriggerClass.InterruptionOrBoundaryLoss);
            return new EvidenceGap(id, obligation, EvidenceRequirement.Required, GapKind.ProducerLost, null, Time(20, false), null, diagnostics);
        }

        internal static CleanupDuty Duty(bool done)
        {
            return new CleanupDuty("duty-1", CleanupKind.EncoderScratch, new JobRef("exec-1", "job-1", "trig-1", 4), "scratch\\job-1", done);
        }

        internal static ImmutableArray<T> None<T>() { return ImmutableArray<T>.Empty; }

        internal static InventoryDelta Delta(ImmutableArray<ProducerSummary> producers = default(ImmutableArray<ProducerSummary>), ImmutableArray<ItemSummary> items = default(ImmutableArray<ItemSummary>),
            ImmutableArray<ItemQualification> qualifications = default(ImmutableArray<ItemQualification>), ImmutableArray<EvidenceGap> gaps = default(ImmutableArray<EvidenceGap>),
            int samples = 0, ImmutableArray<CleanupDuty> cleanup = default(ImmutableArray<CleanupDuty>), SeriesStep series = null)
        {
            return new InventoryDelta(Or(producers), Or(items), Or(qualifications), Or(gaps), samples, ImmutableArray<JobSummary>.Empty, null, null, Or(cleanup), series);
        }

        // [Constraint] a series step ending at `end`, with a digest made of that end (a fold checks only its form).
        internal static SeriesStep Step(long end) { return new SeriesStep(end, end.ToString("x", System.Globalization.CultureInfo.InvariantCulture).PadLeft(64, '0')); }

        private static ImmutableArray<T> Or<T>(ImmutableArray<T> values) { return values.IsDefault ? ImmutableArray<T>.Empty : values; }

        // [Constraint] three revisions: registration with a first item, its qualification, two gaps and an open duty;
        //   the item replaced with a second use, a bare second item and retirement by Recovery with samples; the duty
        //   closed and more samples.
        internal static InventoryDelta[] Sequence()
        {
            ItemSummary first = Item("item-1", 1, ImmutableArray.Create(Window()));
            return new[]
            {
                new InventoryDelta(ImmutableArray.Create(new ProducerSummary(Producer(), ProducerStanding.Registered, null)), ImmutableArray.Create(first),
                    ImmutableArray.Create(new ItemQualification("item-1", CandidateKind.Utf8Text, "rule-\uDC00")),
                    ImmutableArray.Create(Gap("gap-1"), Gap("gap-2", null)), 0, None<JobSummary>(), null, null,
                    ImmutableArray.Create(Duty(false)), null, ImmutableArray.Create(new InventoryUseAppend(first.Item, 0, Window())), null),
                new InventoryDelta(ImmutableArray.Create(new ProducerSummary(Producer(), ProducerStanding.Retired, GrantPurpose.Recovery)),
                    ImmutableArray.Create(Item("item-1", 1, ImmutableArray.Create(Window(), Still()), marked: true, deleted: true), BareItem("item-2")),
                    None<ItemQualification>(), None<EvidenceGap>(), 5, None<JobSummary>(), null, null, None<CleanupDuty>(), Step(100),
                    ImmutableArray.Create(new InventoryUseAppend(first.Item, 1, Still())), null),
                Delta(cleanup: ImmutableArray.Create(Duty(true)), samples: 2, series: Step(160)),
            };
        }

    }
}
