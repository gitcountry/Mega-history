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
        // [Constraint] stages every file, verifies each against its ExpectedLength and ExpectedSha256 in memory and
        //   again as read back from disk, then makes the namespace appear whole, never replacing an existing one:
        //   - Published: renamed; Files are the staged files in staged order (the first is the foundation);
        //   - AlreadyPublished: the namespace already holds exactly these files (an equal index, every file re-read
        //     whole with its recorded length and digest), with Files as recorded;
        //   - FailureRecorded: the namespace holds a recorded failure; nothing was staged into it;
        //   - VerifyFailed: a file failed its expectation, the request was unusable (a staged path beyond the
        //     platform path limit at this root included, refused before any native call), or the namespace holds other
        //     files (another index, or a recorded file missing or changed); nothing was published;
        //   - Stale or Closed: the write authority refused the grant; nothing was submitted;
        //   - EndedUnestablished: the rename's effect could not be observed; publication is unknown, not absent;
        //   - Unavailable or Expired: nothing was published (a withdrawn call is Unavailable).
        PublishOutcome StageVerifyRename(WriterGrant grant, string executionId, ImmutableArray<StagedFile> files, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] Found only when the index parses, the foundation (the first file) re-reads whole with its
        //   recorded length and digest, and every other recorded file exists with its recorded length; their content
        //   is verified by the reader of each file (ReadFile), so a same-length change surfaces there, not here.
        //   Failed with the recorded failure; Absent only when the namespace is established not found beneath a
        //   present root; Incomplete when it exists but is not a whole bundle, the foundation changed, or another
        //   file is missing or of another length; Unavailable when a read failed or was withdrawn; Expired once the
        //   cut lapsed.
        PublishedRead Read(string executionId, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] writes the failure record into the execution's namespace once (an equal retry is Existing);
        //   Recorded only when confirmed durable, Uncertain otherwise; never over a published bundle. As statuses:
        //   Recorded and Existing are FailureRecorded, Uncertain is EndedUnestablished, a different recorded failure
        //   is VerifyFailed (kept), as is a record whose staging path exceeds the platform limit at this root (nothing
        //   submitted); a published bundle is AlreadyPublished (any bundle, every file verified whole as
        //   for StageVerifyRename; one with a file missing or changed is VerifyFailed); Stale, Closed, Unavailable and
        //   Expired as for StageVerifyRename.
        PublishOutcome RecordFailure(WriterGrant grant, string executionId, byte[] failureRecord, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] up to maxBytes (at most 16 MiB) from offset of one file of a published bundle, empty at or after
        //   its end; null when it could not be read, the call ended, or the namespace is not a published bundle. The
        //   bytes are unverified: the caller checks them against the file's PublishedFile.
        byte[] ReadFile(string executionId, string relativePath, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation);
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
