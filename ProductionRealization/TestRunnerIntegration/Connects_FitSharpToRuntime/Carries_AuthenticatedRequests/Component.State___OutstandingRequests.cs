// ◆ The one open request, its first answer, the fixed send queue and the closed flag (no I/O under it).
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] under this State's own short lock: at most one open request; exactly one answer per open request id
    //   (the first to arrive, whether the dispatch's reply or the timeout answer), queued with its own cut; a send
    //   queue of fixed capacity two (the open request's answer and one refusal); and a closed flag after peer loss or
    //   failed initial serving setup, after which nothing is admitted and answers are ChannelGone. Each written
    //   answer's outcome is recorded, so delivery facts never come from a queue entry alone.
    internal sealed class OutstandingRequests
    {
        internal RequestAdmission Open(string requestId) { throw new NotImplementedException(); }
        internal AnswerAdmission TryAnswerFirst(string requestId, ChannelReply reply, MonotonicCut cut) { throw new NotImplementedException(); }
        internal bool TryDequeueSend(out QueuedReply reply) { throw new NotImplementedException(); }
        internal void RecordWrite(string requestId, TransportStatus outcome) { throw new NotImplementedException(); }
        // [Constraint] the same latched admission closure read under this State's short gate; never a guess from
        //   silence.
        internal bool IsClosed { get { throw new NotImplementedException(); } }
        internal void Close() { throw new NotImplementedException(); }
    }
}
