// ◆ Scripted IPublicationStore for VerifiedSourceCopy: each operation answers from its case's script, or from the
//   real store it wraps, and is recorded; an operation with neither throws. BeforeWrite runs first in each write,
//   so a competitor's effect lands between the protocol's standing read and its own write.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class ScriptedPublicationStore : IPublicationStore
    {
        private readonly IPublicationStore _inner;

        internal ScriptedPublicationStore(IPublicationStore inner) { _inner = inner; }

        internal readonly List<string> Calls = new List<string>();
        internal Func<ImmutableArray<StagedFile>, PublishOutcome> OnStage;
        internal Func<byte[], PublishOutcome> OnRecordFailure;
        // [Constraint] runs before every ReadFile reaches the real store, so a case can observe what preceded the read.
        internal Action OnReadFile;
        // [Constraint] runs once, before the next StageVerifyRename (with its files) or RecordFailure (with default).
        internal Action<ImmutableArray<StagedFile>> BeforeWrite;

        public PublishOutcome StageVerifyRename(WriterGrant grant, string executionId, ImmutableArray<StagedFile> files, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add("StageVerifyRename");
            Compete(files);
            if (OnStage != null) return OnStage(files);
            return Inner("StageVerifyRename").StageVerifyRename(grant, executionId, files, cut, cancellation);
        }

        public PublishedRead Read(string executionId, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add("Read");
            return Inner("Read").Read(executionId, cut, cancellation);
        }

        public PublishOutcome RecordFailure(WriterGrant grant, string executionId, byte[] failureRecord, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add("RecordFailure");
            Compete(default(ImmutableArray<StagedFile>));
            if (OnRecordFailure != null) return OnRecordFailure(failureRecord);
            return Inner("RecordFailure").RecordFailure(grant, executionId, failureRecord, cut, cancellation);
        }

        public byte[] ReadFile(string executionId, string relativePath, long offset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Calls.Add("ReadFile");
            if (OnReadFile != null) OnReadFile();
            return Inner("ReadFile").ReadFile(executionId, relativePath, offset, maxBytes, cut, cancellation);
        }

        private void Compete(ImmutableArray<StagedFile> files)
        {
            Action<ImmutableArray<StagedFile>> compete = BeforeWrite;
            BeforeWrite = null;
            if (compete != null) compete(files);
        }

        private IPublicationStore Inner(string name)
        {
            if (_inner == null) throw new InvalidOperationException(name + " was not arranged.");
            return _inner;
        }
    }
}
