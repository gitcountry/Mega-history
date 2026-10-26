// ◆ Recording IExecutionWriteTail for PublicationStore: every admission request is recorded and answered Closed, so
//   construction cases see any call.
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class RecordingExecutionWriteTail : IExecutionWriteTail
    {
        internal readonly List<WriterGrant> Begun = new List<WriterGrant>();

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            Begun.Add(request.Grant);
            tail = null;
            return BeginTailStatus.Closed;
        }
    }
}
