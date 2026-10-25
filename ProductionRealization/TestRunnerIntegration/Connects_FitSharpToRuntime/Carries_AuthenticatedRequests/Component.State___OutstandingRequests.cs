// ◆ The one open request, its first answer, the fixed send queue and the closed flag (no I/O under it).
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] under this State's own short lock: at most one open request; exactly one answer per open request id
    //   (the first to arrive, whether the dispatch's reply or the timeout answer), queued with its own cut; a send
    //   queue of fixed capacity two (the open request's answer and one refusal); and a closed flag after peer loss or
    //   failed initial serving setup, after which nothing is admitted and answers are ChannelGone. Each written
    //   answer's outcome is recorded, so delivery facts never come from a queue entry alone.
    // [Constraint] A request stays open from its admission until the writer takes its winning answer, so the peer can
    //   never receive that answer while its next request would still be refused Busy. An answer that wins before the
    //   request's dispatch began means it is never dispatched (TryBeginDispatch answers false).
    internal sealed class OutstandingRequests
    {
        private readonly object _gate = new object();
        private bool _closed;
        private bool _open;
        private string _openId;
        private bool _answered;
        private bool _dispatchBegun;
        private bool _hasLastAnswered;
        private string _lastAnsweredId;
        private QueuedReply _answer;
        private long _answerOrder;
        private QueuedReply _refusal;
        private long _refusalOrder;
        private long _order;
        private bool _hasTaken;
        private string _takenId;
        private bool _hasWritten;
        private string _writtenId;
        private TransportStatus _writtenOutcome;

        // [Constraint] Admitted opens requestId. While another request is open, a refusal (OverBound, empty payload,
        //   the given cut) takes the one refusal place: Busy, or Full when that place is still taken. Closed after
        //   Close.
        internal RequestAdmission Open(string requestId, MonotonicCut refusalCut)
        {
            lock (_gate)
            {
                if (_closed) return RequestAdmission.Closed;
                if (!_open)
                {
                    _open = true;
                    _openId = requestId;
                    _answered = false;
                    _dispatchBegun = false;
                    return RequestAdmission.Admitted;
                }
                if (_refusal != null) return RequestAdmission.Full;
                _refusal = new QueuedReply(new ChannelReply(ChannelReplyStatus.OverBound, requestId, ImmutableArray<byte>.Empty), refusalCut);
                _refusalOrder = ++_order;
                return RequestAdmission.Busy;
            }
        }

        // [Constraint] true once, for the open request before any answer won; the caller then dispatches it.
        internal bool TryBeginDispatch(string requestId)
        {
            lock (_gate)
            {
                if (_closed || !_open || _answered || _dispatchBegun || !string.Equals(_openId, requestId)) return false;
                _dispatchBegun = true;
                return true;
            }
        }

        internal AnswerAdmission TryAnswerFirst(string requestId, ChannelReply reply, MonotonicCut cut)
        {
            lock (_gate)
            {
                if (_closed) return AnswerAdmission.ChannelGone;
                if (_open && string.Equals(_openId, requestId))
                {
                    if (_answered) return AnswerAdmission.AlreadyAnswered;
                    _answered = true;
                    _answer = new QueuedReply(reply, cut);
                    _answerOrder = ++_order;
                    _hasLastAnswered = true;
                    _lastAnsweredId = requestId;
                    return AnswerAdmission.First;
                }
                if (_hasLastAnswered && string.Equals(_lastAnsweredId, requestId)) return AnswerAdmission.AlreadyAnswered;
                return AnswerAdmission.NoOutstanding;
            }
        }

        // [Constraint] the earliest queued entry, for the one writer; taking the open request's answer ends that
        //   request. Nothing after Close.
        internal bool TryDequeueSend(out QueuedReply reply)
        {
            lock (_gate)
            {
                reply = null;
                if (_closed) return false;
                bool answerFirst = _answer != null && (_refusal == null || _answerOrder < _refusalOrder);
                if (answerFirst)
                {
                    reply = _answer;
                    _answer = null;
                    _open = false;
                    _openId = null;
                }
                else if (_refusal != null)
                {
                    reply = _refusal;
                    _refusal = null;
                }
                else return false;
                _hasTaken = true;
                _takenId = reply.Reply.RequestId;
                return true;
            }
        }

        // [Constraint] the outcome of writing the entry the writer last took (requestId names it).
        internal void RecordWrite(string requestId, TransportStatus outcome)
        {
            lock (_gate)
            {
                if (!_hasTaken || !string.Equals(_takenId, requestId)) return;
                _hasTaken = false;
                _hasWritten = true;
                _writtenId = requestId;
                _writtenOutcome = outcome;
            }
        }

        // [Constraint] the recorded outcome of the most recent written entry, when it was for requestId.
        internal bool TryReadWrite(string requestId, out TransportStatus outcome)
        {
            lock (_gate)
            {
                outcome = _writtenOutcome;
                return _hasWritten && string.Equals(_writtenId, requestId);
            }
        }

        // [Constraint] the same latched admission closure read under this State's short gate; never a guess from
        //   silence.
        internal bool IsClosed { get { lock (_gate) return _closed; } }

        internal void Close()
        {
            lock (_gate)
            {
                _closed = true;
                _open = false;
                _openId = null;
                _answer = null;
                _refusal = null;
            }
        }
    }
}
