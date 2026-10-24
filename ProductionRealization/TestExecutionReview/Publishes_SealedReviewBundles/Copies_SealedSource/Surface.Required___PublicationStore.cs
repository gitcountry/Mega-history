// ◆ Execution-unique namespace: one stage-verify-rename operation, and reads.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal interface IPublicationStore
    {
        PublishOutcome StageVerifyRename(WriterGrant grant, string executionId, ImmutableArray<StagedFile> files, MonotonicCut cut, CancellationToken cancellation);
        PublishedRead Read(string executionId, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] writes the failure record into the execution's namespace once (an equal retry is Existing);
        //   Recorded only when confirmed durable, Uncertain otherwise; never over a published bundle.
        PublishOutcome RecordFailure(WriterGrant grant, string executionId, byte[] failureRecord, MonotonicCut cut, CancellationToken cancellation);
        byte[] ReadFile(string executionId, string relativePath, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation);
    }

    internal sealed class StagedFile
    {
        internal StagedFile(string relativePath, byte[] bytes, long expectedLength, string expectedSha256) { RelativePath = relativePath; Bytes = bytes; ExpectedLength = expectedLength; ExpectedSha256 = expectedSha256; }
        internal string RelativePath { get; }
        internal byte[] Bytes { get; }
        internal long ExpectedLength { get; }
        internal string ExpectedSha256 { get; }
    }

    internal enum PublishOutcomeStatus { Published, AlreadyPublished, FailureRecorded, VerifyFailed, Stale, Closed, EndedUnestablished, Unavailable, Expired }

    internal sealed class PublishOutcome
    {
        internal PublishOutcome(PublishOutcomeStatus status, ImmutableArray<PublishedFile> files) { Status = status; Files = files; }
        internal PublishOutcomeStatus Status { get; }
        internal ImmutableArray<PublishedFile> Files { get; }
    }

    internal enum PublishedReadStatus { Found, Failed, Absent, Incomplete, Unavailable, Expired }

    internal sealed class PublishedRead
    {
        internal PublishedRead(PublishedReadStatus status, ImmutableArray<PublishedFile> files, byte[] foundation, byte[] failureRecord) { Status = status; Files = files; Foundation = foundation; FailureRecord = failureRecord; }
        internal byte[] FailureRecord { get; }
        internal PublishedReadStatus Status { get; }
        internal ImmutableArray<PublishedFile> Files { get; }
        internal byte[] Foundation { get; }
    }
}
