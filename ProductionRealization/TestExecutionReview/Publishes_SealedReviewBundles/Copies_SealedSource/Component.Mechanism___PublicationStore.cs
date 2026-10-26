// ◆ Holds one Enforces_SingleExecutionWriter write tail across stage, verify and rename, disposing it after the native
//   work joined.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class PublicationStore : IPublicationStore
    {
        private readonly string _root;
        private readonly IExecutionWriteTail _writeTail;
        private readonly TimeProvider _time;

        internal PublicationStore(string publicationRoot, IExecutionWriteTail writeTail, TimeProvider time)
        {
            _root = publicationRoot;
            _writeTail = writeTail;
            _time = time;
        }


        public PublishOutcome StageVerifyRename(WriterGrant grant, string executionId, ImmutableArray<StagedFile> files, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public PublishedRead Read(string executionId, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public PublishOutcome RecordFailure(WriterGrant grant, string executionId, byte[] failureRecord, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public byte[] ReadFile(string executionId, string relativePath, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
