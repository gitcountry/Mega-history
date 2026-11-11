//◆ Scope: Owns one open request, the operation it dispatches, its first answer and a bounded send queue.
//◆ Best-known arts: first-writer wins; bounded state machine.
//◇ Minimal sufficiency: no I/O or encoding under the state lock; one named operation per admission, not a registry.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Invariant:    At most one open ID owns the first answer. The queue holds that answer and at most one refusal,
    //◆               each with its own cut. Closure after loss, failed setup or unused retirement refuses admission and
    //◆               answers ChannelGone.
    //◆ Invariant:    An ID occupies admission until the writer takes its winning answer and any begun dispatch returns.
    //◆               A later request receives Busy without waiting. A first answer before dispatch prevents dispatch.
    //◆ Invariant:    Each admission takes the next identity of its own, distinct from the peer's frame-ID string,
    //◆               which the peer may repeat, and meaningful only while that admission is the open one. An
    //◆               admission names at most one dispatched operation, by invocation or by binding.
    //◆ BoundInference:
    //◆   From:       The most recent recorded write.
    //◆   Warrants:   One bounded diagnostic that a later refusal can replace. The runner witnesses a received
    //◆               End terminal by naming it in AwaitRelease.
    //◆   LeavesOpen: Whether that transport write delivered an answer.
    internal sealed class OutstandingRequests
    {
        private readonly object _gate = new object();
        private bool _closed;
        private bool _open;
        private string _openId;
        private long _admission;
        private string _dispatchedInvocationId;
        private ExecutionBinding _dispatchedBinding;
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
                    ++_admission;
                    _dispatchedInvocationId = null;
                    _dispatchedBinding = null;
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
                if (!_dispatchBegun || _dispatchReturned || !string.Equals(_openId, requestId)) return;
                _dispatchReturned = true;
                if (_closed) _openId = null;
                else ReleaseIfSettled();
            }
        }

        //◆ Duty:
        //◆   When:       The owner has validly decoded the open request's typed operation and is about to call its
        //◆               callee.
        //◆   Actor:      Outstanding requests.
        //◆   Do:         Name the one operation identity that frame dispatches, so a stop carrying that operation's
        //◆               answer can find this exact admission. Name nothing for another ID, a closed channel or a
        //◆               frame that opened no admission.
        //◆ Precondition: Exactly one of invocationId and binding is supplied. Activate names its invocation before any
        //◆               binding is published; an authored line names its decoded binding.
        internal void ScopeDispatch(string requestId, string invocationId, ExecutionBinding binding)
        {
            lock (_gate)
            {
                if (_closed || !_open || !string.Equals(_openId, requestId)) return;
                _dispatchedInvocationId = invocationId;
                _dispatchedBinding = binding;
            }
        }

        //◆ Duty:
        //◆   When:       A stop names the invocation or the execution binding whose answer it carries.
        //◆   Actor:      Outstanding requests.
        //◆   Do:         Report the open admission that validly dispatched exactly that operation, with its frame ID
        //◆               and its own admission identity. Report nothing otherwise.
        //◆ BoundInference:
        //◆   From:       No reported admission.
        //◆   Warrants:   No open request dispatches that operation now.
        //◆   LeavesOpen: The closure latch and any delivery standing.
        internal bool TryResolveDispatch(string invocationId, ExecutionBinding binding, out string requestId, out long dispatch)
        {
            lock (_gate)
            {
                requestId = null;
                dispatch = 0;
                if (_closed || !_open) return false;
                if (!Named(_dispatchedInvocationId, invocationId) && !Same(_dispatchedBinding, binding)) return false;
                requestId = _openId;
                dispatch = _admission;
                return true;
            }
        }

        private static bool Named(string dispatched, string named)
        {
            return dispatched != null && named != null && string.Equals(dispatched, named);
        }

        //◆ Invariant:    Two bindings are the same only when root identity, execution and activation all match. The
        //◆               value carries no equality of its own and the named one arrives decoded from the peer's frame.
        private static bool Same(ExecutionBinding dispatched, ExecutionBinding named)
        {
            if (dispatched == null || named == null || dispatched.Root == null || named.Root == null) return false;
            return string.Equals(dispatched.Root.Identity, named.Root.Identity)
                && string.Equals(dispatched.ExecutionId, named.ExecutionId)
                && string.Equals(dispatched.ActivationId, named.ActivationId);
        }

        internal AnswerAdmission TryAnswerFirst(string requestId, ChannelReply reply, MonotonicCut cut)
        {
            lock (_gate)
            {
                if (_closed) return AnswerAdmission.ChannelGone;
                if (_open && string.Equals(_openId, requestId)) return AdmitFirst(reply, cut);
                if (_hasLastAnswered && string.Equals(_lastAnsweredId, requestId)) return AnswerAdmission.AlreadyAnswered;
                return AnswerAdmission.NoOutstanding;
            }
        }

        //◆ Invariant:    Only the named admission, while it is still the open one, can take the first answer. A later
        //◆               admission reusing the same frame-ID string is a different dispatch and takes nothing.
        internal AnswerAdmission TryAnswerDispatchFirst(long dispatch, ChannelReply reply, MonotonicCut cut)
        {
            lock (_gate)
            {
                if (_closed) return AnswerAdmission.ChannelGone;
                if (_open && _admission == dispatch) return AdmitFirst(reply, cut);
                return AnswerAdmission.NoOutstanding;
            }
        }

        //◆ Precondition: Hold _gate with the request this answer is for already open.
        private AnswerAdmission AdmitFirst(ChannelReply reply, MonotonicCut cut)
        {
            if (_answered) return AnswerAdmission.AlreadyAnswered;
            _answered = true;
            _answer = new QueuedReply(reply, cut);
            _answerOrder = ++_order;
            _hasLastAnswered = true;
            _lastAnsweredId = _openId;
            return AnswerAdmission.First;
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
            _dispatchedInvocationId = null;
            _dispatchedBinding = null;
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

        internal bool DispatchActing { get { lock (_gate) return _dispatchBegun && !_dispatchReturned; } }

        internal void Close()
        {
            lock (_gate)
            {
                _closed = true;
                _open = false;
                if (!_dispatchBegun || _dispatchReturned) _openId = null;
                _dispatchedInvocationId = null;
                _dispatchedBinding = null;
                _answer = null;
                _refusal = null;
            }
        }
    }
}
