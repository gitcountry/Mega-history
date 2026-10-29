// ◆ Case-owned interception of bounded admission and reads; unhandled operations reach the same real owner.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class ScriptedPublicationStore : IPublicationStore
    {
        private readonly IPublicationStore _inner;
        internal ScriptedPublicationStore(IPublicationStore inner) { _inner = inner; }
        internal readonly List<string> Calls = new List<string>();
        internal PublicationStageAdmission? Admission;
        internal Action BeforeAdmit;
        public PublicationStageAdmission Admit(WriterGrant grant, long sourceBytes, int rows, long pageBytes,
            MonotonicCut cut, CancellationToken cancellation, out IPublicationStage stage)
        {
            Calls.Add("Admit"); stage = null;
            if (BeforeAdmit != null) { Action action = BeforeAdmit; BeforeAdmit = null; action(); }
            return Admission.HasValue ? Admission.Value : _inner.Admit(grant, sourceBytes, rows, pageBytes, cut, cancellation, out stage);
        }
        public PublicationAnswer ReadPublication(ReadPublicationRequest request, CancellationToken cancellation)
        { Calls.Add("ReadPublication"); return _inner.ReadPublication(request, cancellation); }
        public FoundationAnswer ReadFoundation(ReadPublicationRequest request, CancellationToken cancellation) { return _inner.ReadFoundation(request, cancellation); }
        public PublicationPageAnswer ReadPublicationPage(ReadPublicationPageRequest request, CancellationToken cancellation) { return _inner.ReadPublicationPage(request, cancellation); }
        public void ReleasePublicationRead(PublicationReadCursor cursor) { if (_inner != null) _inner.ReleasePublicationRead(cursor); }
        public SeriesAnswer ReadPublishedSeries(ReadSeriesRequest request, CancellationToken cancellation) { return _inner.ReadPublishedSeries(request, cancellation); }
        public PayloadAnswer ReadPublishedPayload(PayloadRequest request, CancellationToken cancellation) { return _inner.ReadPublishedPayload(request, cancellation); }
    }
}
