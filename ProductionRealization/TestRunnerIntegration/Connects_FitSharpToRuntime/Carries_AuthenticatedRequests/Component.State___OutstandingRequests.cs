// ◆ The one open request, its first answer, the fixed send queue and the closed flag (no I/O under it).
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] under this State's own short lock: at most one open request; exactly one answer per open request id
    //   (the first to arrive, whether the dispatch's reply or the timeout answer), queued with its own cut; a send
    //   queue of fixed capacity two (the open request's answer and one refusal); and a closed flag after peer loss or
    //   failed initial serving setup or unused retirement, after which nothing is admitted and answers are ChannelGone.
    //   The most recent write's outcome is kept as a bounded diagnostic only (a refusal's write can replace it); it is no
    //   delivery
    //   ledger, and its absence never means Undeliverable: Delivered is established only by the runner's
    //   reported-terminal acknowledgment (AwaitRelease, RecordDelivery), never by a queued reply or a Done write.
    // [Constraint] A request occupies admission from Open until the writer has taken its winning answer and any
    //   dispatch begun for it has returned (FinishDispatch), so a later request is answered Busy at once instead of
    //   waiting unseen behind a callback still acting. An answer that wins before the request's dispatch began means it
    //   is never dispatched (TryBeginDispatch answers false) and owes no dispatch return.
    internal sealed class OutstandingRequests
    {
        private readonly object _gate = new object();
        private bool _closed;
        private bool _open;
        private string _openId;
        private bool _answered;
        private bool _dispatchBegun;
        private bool _answerTaken;
        private bool _dispatchReturned;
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
                    _answerTaken = false;
                    _dispatchReturned = false;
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

        // [Constraint] the begun dispatch of requestId has returned; it frees admission once its answer was taken too.
        internal void FinishDispatch(string requestId)
        {
            lock (_gate)
            {
                if (!_open || !_dispatchBegun || !string.Equals(_openId, requestId)) return;
                _dispatchReturned = true;
                ReleaseIfSettled();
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

        // [Constraint] the earliest queued entry, for the one writer; taking the open request's answer settles that
        //   request's answer. Nothing after Close.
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
                    _answerTaken = true;
                    ReleaseIfSettled();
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

        // [Constraint] Under _gate: frees admission once the answer was taken and no begun dispatch still acts.
        private void ReleaseIfSettled()
        {
            if (!_answerTaken || (_dispatchBegun && !_dispatchReturned)) return;
            _open = false;
            _openId = null;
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
