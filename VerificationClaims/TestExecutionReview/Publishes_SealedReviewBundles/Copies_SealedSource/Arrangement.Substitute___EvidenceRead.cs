// ◆ Scripted IEvidenceRead for the source copy: each read answers from its case's script and is recorded in order;
//   an unscripted read throws, so a case never passes on a read it did not arrange.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class ScriptedEvidenceRead : IEvidenceRead
    {
        internal readonly List<string> Calls = new List<string>();
        internal readonly List<OpenSourceRequest> Opened = new List<OpenSourceRequest>();
        internal readonly List<PayloadRequest> Payloads = new List<PayloadRequest>();
        internal readonly List<ReadSeriesRequest> SeriesPages = new List<ReadSeriesRequest>();
        internal readonly List<ReadSourcePageRequest> SourcePages = new List<ReadSourcePageRequest>();
        internal readonly List<SourcePageAnswer> SourceAnswers = new List<SourcePageAnswer>();
        internal readonly List<SourceReadCursor> Released = new List<SourceReadCursor>();
        internal Func<ReadSourcePageRequest, SourcePageAnswer> OnReadSourcePage;
        internal Func<OpenSourceRequest, SourceAnswer> OnOpenSource;
        internal Func<PayloadRequest, PayloadAnswer> OnReadPayload;
        internal Func<ReadSeriesRequest, SeriesAnswer> OnReadSeries;
        internal Action<SourceReadCursor> OnReleaseSourceRead;

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation)
        {
            Calls.Add("ReadEvidence");
            throw new InvalidOperationException("ReadEvidence was not arranged.");
        }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        {
            Calls.Add("ReadSeries");
            SeriesPages.Add(request);
            if (OnReadSeries == null) throw new InvalidOperationException("ReadSeries was not arranged.");
            return OnReadSeries(request);
        }

        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation)
        {
            Calls.Add("OpenSource");
            Opened.Add(request);
            if (OnOpenSource == null) throw new InvalidOperationException("OpenSource was not arranged.");
            return OnOpenSource(request);
        }

        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation)
        {
            Calls.Add("ReadSourcePage"); SourcePages.Add(request);
            if (OnReadSourcePage == null) throw new InvalidOperationException("ReadSourcePage was not arranged.");
            SourcePageAnswer answer = OnReadSourcePage(request);
            SourceAnswers.Add(answer); return answer;
        }
        public void ReleaseSourceRead(SourceReadCursor cursor)
        { Released.Add(cursor); if (OnReleaseSourceRead != null) OnReleaseSourceRead(cursor); }
        public void ReleaseEvidenceRead(EvidenceReadCursor cursor)
        { if (cursor != null) throw new InvalidOperationException("No evidence cursor was issued by this case."); }

        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation)
        {
            Calls.Add("ReadPayload");
            Payloads.Add(request);
            if (OnReadPayload == null) throw new InvalidOperationException("ReadPayload was not arranged.");
            return OnReadPayload(request);
        }
    }
}
