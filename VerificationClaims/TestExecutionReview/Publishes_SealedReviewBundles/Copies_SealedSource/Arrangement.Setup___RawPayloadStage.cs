// ◆ The owned raw staging boundary, independently of the qualified evidence reader's returned-byte promise.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal static class RawPayloadStage
    {
        internal static PublicationResult Complete(SourceCopy source, bool changeReceivedBytes)
        {
            IPublicationStage stage;
            if (source.RealStore.Admit(source.Request().Grant, 1024 * 1024, 2, 81920, source.Cut(), CancellationToken.None, out stage)
                != PublicationStageAdmission.Admitted || stage == null) throw new InvalidOperationException("The raw stage was not admitted.");
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    if (stage.Header(source.Manifest, source.Expected.Content, source.Expected.Spine).HasValue) return stage.Complete(false);
                    if (stage.TimelineRun(ImmutableArray.Create(new TimelineEntry(TimelineEntryKind.Command, source.Commands[0], null)),
                        ImmutableArray.Create(new TimelineOrderKey(source.Commands[0].Admission.Revision, TimelineEntryKind.Command, 0)), ImmutableArray.Create(0)).HasValue) return stage.Complete(false);
                    if (stage.TimelineRun(ImmutableArray.Create(new TimelineEntry(TimelineEntryKind.Lifecycle, null, source.Lifecycle[0]), new TimelineEntry(TimelineEntryKind.Lifecycle, null, source.Lifecycle[1])),
                        ImmutableArray.Create(new TimelineOrderKey(source.Lifecycle[0].Revision, TimelineEntryKind.Lifecycle, 0), new TimelineOrderKey(source.Lifecycle[1].Revision, TimelineEntryKind.Lifecycle, 1)), ImmutableArray.Create(0, 1)).HasValue) return stage.Complete(false);
                    if (stage.EndList(PublishedReviewList.Timeline).HasValue) return stage.Complete(false);
                    foreach (IndexEntry row in source.Index)
                    {
                        if (stage.Index(row).HasValue || stage.BeginUses(3).HasValue) return stage.Complete(false);
                        foreach (ItemUse use in SourceCopy.Uses()) if (stage.Use(use).HasValue) return stage.Complete(false);
                        if (stage.EndIndex().HasValue) return stage.Complete(false);
                        if (!row.ReviewCopy || row.Payload != SealedPayload.Present) continue;
                        byte[] received = source.Bytes[row.Item.ItemId];
                        if (pass == 1 && changeReceivedBytes && row.Item.ItemId == source.A.ItemId)
                        { received = (byte[])received.Clone(); received[0] ^= 1; }
                        if (stage.BeginPayload(row.Item).HasValue) return stage.Complete(false);
                        if (pass == 1 && stage.Payload(ImmutableArray.Create(received)).HasValue) return stage.Complete(false);
                        if (stage.EndPayload(true).HasValue) return stage.Complete(false);
                    }
                    if (stage.EndList(PublishedReviewList.Index).HasValue) return stage.Complete(false);
                    foreach (SealedJob row in source.Jobs) if (stage.Job(row).HasValue) return stage.Complete(false);
                    if (stage.EndList(PublishedReviewList.Jobs).HasValue) return stage.Complete(false);
                    foreach (TriggerFact row in source.Triggers) if (stage.Trigger(row).HasValue) return stage.Complete(false);
                    if (stage.EndList(PublishedReviewList.Triggers).HasValue) return stage.Complete(false);
                    if (stage.Coverage(source.Projection.PolicyLimit(source.Manifest.Policy)).HasValue) return stage.Complete(false);
                    foreach (EvidenceGap row in source.Gaps)
                        if (stage.Gap(row).HasValue || stage.Coverage(source.Projection.GapLimit(row)).HasValue) return stage.Complete(false);
                    if (stage.EndList(PublishedReviewList.Gaps).HasValue || stage.EndList(PublishedReviewList.CoverageLimits).HasValue) return stage.Complete(false);
                    if (pass == 0 && stage.BeginWrite().HasValue) return stage.Complete(false);
                }
                return stage.Complete(false);
            }
            finally { if (!stage.Close()) throw new InvalidOperationException("The raw stage did not close."); }
        }
    }
}
