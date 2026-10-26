// ◆ Recording IPublicationStore for VerifiedSourceCopy: every operation is recorded and refused, so construction
//   cases see any call.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class RecordingPublicationStore : IPublicationStore
    {
        internal readonly List<string> Calls = new List<string>();

        public PublishOutcome StageVerifyRename(WriterGrant grant, string executionId, ImmutableArray<StagedFile> files, MonotonicCut cut, CancellationToken cancellation) { return Refuse<PublishOutcome>("StageVerifyRename"); }
        public PublishedRead Read(string executionId, MonotonicCut cut, CancellationToken cancellation) { return Refuse<PublishedRead>("Read"); }
        public PublishOutcome RecordFailure(WriterGrant grant, string executionId, byte[] failureRecord, MonotonicCut cut, CancellationToken cancellation) { return Refuse<PublishOutcome>("RecordFailure"); }
        public byte[] ReadFile(string executionId, string relativePath, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation) { return Refuse<byte[]>("ReadFile"); }

        private T Refuse<T>(string name)
        {
            Calls.Add(name);
            throw new InvalidOperationException(name + " was not arranged.");
        }
    }
}
