// ◆ Owned publication admission/staging and qualified bounded reads; no whole-file or whole-foundation port.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal interface IPublicationStore : IPublicationRead
    {
        // [Constraint] reserve before requesting a source header/page. A returned scope owns one logical admission,
        //   never a reader-held writer gate. The protocol closes it in finally even when qualification fails. Owner
        //   capacity/concurrency are independent of caller quanta; pressure permits a later healthy retry.
        PublicationStageAdmission Admit(WriterGrant grant, long sourceReturnedDecodedBytes, int timelineRunRows, long sourceBytePageBytes,
            MonotonicCut cut, CancellationToken cancellation, out IPublicationStage stage);
    }

    internal enum PublicationStageAdmission { Admitted, StaleAuthority, Unavailable, Expired, Cancelled }

    // [Constraint] fixed publication workflow, not an extensible operation language. First pass sizes the SAME
    //   qualified source with the actual codec; BeginWrite checks complete sizes/counts and derived scratch allowance.
    //   Second pass submits the same bounded values to owned staging. A native tail is retained only during the
    //   staging effect and joined before Close returns. No native file/stream survives any individual operation.
    internal interface IPublicationStage
    {
        // [Constraint] original cut/cancellation only, also after Close for the final result gate; grants no effect.
        PublicationStatus? Checkpoint();
        PublicationStatus? Header(SourceManifest source, ContentKind content, ExecutionSpine spine);
        PublicationStatus? EndList(PublishedReviewList list);
        PublicationStatus? TimelineRun(ImmutableArray<TimelineEntry> rows, ImmutableArray<TimelineOrderKey> keys,
            ImmutableArray<int> order);
        PublicationStatus? Index(IndexEntry header);
        PublicationStatus? BeginUses(long? count);
        PublicationStatus? Use(ItemUse value);
        PublicationStatus? EndIndex();
        PublicationStatus? Job(SealedJob value);
        PublicationStatus? Trigger(TriggerFact value);
        PublicationStatus? Gap(EvidenceGap value);
        PublicationStatus? Coverage(string value);
        PublicationStatus? BeginSeries(SampleSeriesReference series);
        PublicationStatus? Sample(MachineSample value);
        PublicationStatus? EndSeries(bool sourceComplete);
        PublicationStatus? BeginPayload(EvidenceReference item);
        PublicationStatus? Payload(ImmutableArray<byte> bytes);
        PublicationStatus? EndPayload(bool sourceComplete);
        PublicationStatus? LostPayload(EvidenceReference item, PublicationFailureReason reason);
        PublicationStatus? LostSeries(PublicationFailureReason reason);
        PublicationStatus? BeginWrite();
        // [Constraint] a rename attempted within the cut but answered after it is Uncertain, retaining a known
        //   publication, never a Failure outside Failed. This commit fact survives the final post-Close cut gate;
        //   expiry arising only in cleanup still follows that original cut gate.
        PublicationResult Complete(bool sourceTransient);
        // [Constraint] all owned staging cleanup/tail completion/capacity release precede the caller's final result.
        //   false means cleanup/join was not established; it cannot be hidden by an earlier successful result.
        bool Close();
    }

}
