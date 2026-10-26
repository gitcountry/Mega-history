// ◆ Recording IEvidenceRead for the source copy: every read is recorded and refused, so construction cases see any
//   call.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class RecordingEvidenceRead : IEvidenceRead
    {
        internal readonly List<string> Calls = new List<string>();

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation) { return Refuse<EvidenceAnswer>("ReadEvidence"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { return Refuse<SeriesAnswer>("ReadSeries"); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { return Refuse<SourceAnswer>("OpenSource"); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { return Refuse<PayloadAnswer>("ReadPayload"); }

        private T Refuse<T>(string name)
        {
            Calls.Add(name);
            throw new InvalidOperationException(name + " was not arranged.");
        }
    }
}
