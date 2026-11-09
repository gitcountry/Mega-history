//◆ Scope:        Owns one open request, its first answer and a bounded send queue.
//◆ Best-known arts: first-writer wins; bounded state machine.
//◇ Minimal sufficiency: no I/O under the state lock; no multi-request dispatcher.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Invariant:    At most one open ID owns the first answer. The queue holds that answer and at most one refusal,
    //◆               each with its own cut. Closure after loss, failed setup or unused retirement refuses admission and
    //◆               answers ChannelGone.

    //◆ Invariant:    An ID occupies admission until the writer takes its winning answer and any begun dispatch returns.
    //◆               A later request receives Busy without waiting. A first answer before dispatch prevents dispatch.

    //◆ Meaning:
    //◆   From:       The most recent recorded write.
    //◆   Warrants:   One bounded diagnostic that a later refusal can replace.
    //◆   Excludes:   Delivery or Undeliverable from write standing or its absence. Runner acknowledgement in
    //◆               AwaitRelease is the terminal-delivery witness.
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

        //◆ Invariant:    A Busy refusal occupies the sole refusal position as OverBound with an empty payload and the
        //◆               supplied cut. An occupied refusal position yields Full.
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

        //◆ Invariant:    Only the open request can begin dispatch once, before any answer wins.
        internal bool TryBeginDispatch(string requestId)
        {
            lock (_gate)
            {
                if (_closed || !_open || _answered || _dispatchBegun || !string.Equals(_openId, requestId)) return false;
                _dispatchBegun = true;
                return true;
            }
        }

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

        //◆ Invariant:    The sole writer takes the earliest queued item. No item is returned after Close.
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

        //◆ Precondition: Hold _gate before considering whether the taken answer and joined dispatch free admission.
        private void ReleaseIfSettled()
        {
            if (!_answerTaken || (_dispatchBegun && !_dispatchReturned)) return;
            _open = false;
            _openId = null;
        }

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

        internal bool TryReadWrite(string requestId, out TransportStatus outcome)
        {
            lock (_gate)
            {
                outcome = _writtenOutcome;
                return _hasWritten && string.Equals(_writtenId, requestId);
            }
        }

        //◆ Invariant:    Closure reads the same latch under the state lock.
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
