//◆ Scope: Record events and reservation order, and hold or fault selected frame offers.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    Record enqueue after EndSubscription as a violation.
    internal sealed class RecordingIngress : IFrameIngress
    {
        private readonly object _gate = new object();
        private readonly List<FrameEvent> _events = new List<FrameEvent>();
        private readonly List<string> _order = new List<string>();
        private int _begins;
        private int _ends;
        private int _lateEnqueues;
        private int _throwOnFrames;
        private int _throwOnArrivalEnd;

        private readonly List<int> _arrivals = new List<int>();
        private readonly HashSet<FrameEvent> _arrivalEvents = new HashSet<FrameEvent>();
        private int _unmatchedArrivalEnds;

        public void BeginArrival()
        {
            lock (_gate)
            {
                _arrivals.Add(Thread.CurrentThread.ManagedThreadId);
                _order.Add("arrival-begin");
            }
        }

        public void EndArrival()
        {
            lock (_gate)
            {
                if (!_arrivals.Remove(Thread.CurrentThread.ManagedThreadId)) _unmatchedArrivalEnds++;
                _order.Add("arrival-end");
            }
            if (ThrowOnArrivalEnd) throw new InvalidOperationException("scripted arrival release failure");
        }

        internal bool ArrivalOnThisThread
        { get { lock (_gate) return _arrivals.Contains(Thread.CurrentThread.ManagedThreadId); } }

        internal bool ArrivalsEnded
        { get { lock (_gate) return _arrivals.Count == 0 && _unmatchedArrivalEnds == 0; } }

        internal bool EnqueuedInsideArrival(FrameEvent frame)
        { lock (_gate) return _arrivalEvents.Contains(frame); }

        private Hold _holdNext;
        private Hold _observedHold;
        private FrameEvent _heldEvent;
        private int _heldEntryIndex = -1;
        private int _heldCompletionIndex = -1;

        internal Hold HoldFirst { get; set; }

        internal Hold HoldSubscriptionEnd { get; set; }

        internal void HoldNext(Hold hold)
        {
            lock (_gate) _holdNext = hold;
        }

        //◆ BoundInference:
        //◆   From:       HeldEvent
        //◆   Warrants:   The actual enqueue that consumed the exact hold. Other holds establish nothing.
        internal FrameEvent HeldEvent(Hold expected)
        {
            lock (_gate) return ReferenceEquals(_observedHold, expected) ? _heldEvent : null;
        }

        internal int HeldEnqueueIndex(Hold expected)
        {
            lock (_gate) return ReferenceEquals(_observedHold, expected) ? _heldEntryIndex : -1;
        }

        internal int HeldCompletionIndex(Hold expected)
        {
            lock (_gate) return ReferenceEquals(_observedHold, expected) ? _heldCompletionIndex : -1;
        }

        internal int Begins { get { lock (_gate) return _begins; } }
        internal int Ends { get { lock (_gate) return _ends; } }
        internal int LateEnqueues { get { lock (_gate) return _lateEnqueues; } }

        internal FrameEvent[] Events()
        {
            lock (_gate) return _events.ToArray();
        }

        internal string[] Order()
        {
            lock (_gate) return _order.ToArray();
        }

        public bool BeginSubscription()
        {
            lock (_gate)
            {
                _begins++;
                _order.Add("begin");
                return true;
            }
        }

        public void EndSubscription()
        {
            HoldSubscriptionEnd?.Enter(CancellationToken.None, false);
            lock (_gate)
            {
                _ends++;
                _order.Add("end");
            }
        }

        //◆ Invariant:    Throw before retaining a Frame while armed; degradation reports still reach the recording.
        internal bool ThrowOnFrames
        {
            get { return Volatile.Read(ref _throwOnFrames) != 0; }
            set { Volatile.Write(ref _throwOnFrames, value ? 1 : 0); }
        }

        internal bool ThrowOnArrivalEnd
        {
            get { return Volatile.Read(ref _throwOnArrivalEnd) != 0; }
            set { Volatile.Write(ref _throwOnArrivalEnd, value ? 1 : 0); }
        }

        internal string Describe()
        {
            lock (_gate)
            {
                int frames = 0;
                int degradations = 0;
                foreach (FrameEvent each in _events)
                {
                    if (each.Kind == FrameEventKind.Frame) frames++;
                    else if (each.Kind == FrameEventKind.Degradation) degradations++;
                }
                int from = _order.Count > 6 ? _order.Count - 6 : 0;
                return "ingress frames=" + frames + " degradations=" + degradations + " begins=" + _begins + " ends=" + _ends
                    + " order-tail=[" + string.Join(",", _order.GetRange(from, _order.Count - from)) + "]";
            }
        }

        public IngressAnswer Enqueue(FrameEvent frame)
        {
            if (frame.Kind == FrameEventKind.Frame && ThrowOnFrames) throw new InvalidOperationException("scripted ingress failure");
            Hold hold;
            int entryIndex;
            lock (_gate)
            {
                if (_ends > 0) _lateEnqueues++;
                _events.Add(frame);
                if (_arrivals.Contains(Thread.CurrentThread.ManagedThreadId)) _arrivalEvents.Add(frame);
                _order.Add("enqueue");
                entryIndex = _order.Count - 1;
                hold = _events.Count == 1 ? HoldFirst : null;
                if (hold == null && _holdNext != null)
                {
                    hold = _holdNext;
                    _holdNext = null;
                }
                if (hold != null)
                {
                    _observedHold = hold;
                    _heldEvent = frame;
                    _heldEntryIndex = entryIndex;
                    _heldCompletionIndex = -1;
                }
            }
            if (hold != null) hold.Enter(CancellationToken.None, false);
            lock (_gate)
            {
                _order.Add("enqueued");
                if (hold != null && ReferenceEquals(_observedHold, hold) && _heldEntryIndex == entryIndex)
                    _heldCompletionIndex = _order.Count - 1;
            }
            return IngressAnswer.Accepted;
        }

        internal FrameEvent AwaitFrame()
        {
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            while (DateTime.UtcNow < deadline)
            {
                lock (_gate)
                {
                    foreach (FrameEvent each in _events)
                    {
                        if (each.Kind == FrameEventKind.Frame) return each;
                    }
                }
                Thread.Sleep(20);
            }
            throw new TimeoutException("no screencast frame reached ingress");
        }

        internal FrameEvent AwaitDegradation()
        {
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            while (DateTime.UtcNow < deadline)
            {
                lock (_gate)
                {
                    foreach (FrameEvent each in _events)
                    {
                        if (each.Kind == FrameEventKind.Degradation) return each;
                    }
                }
                Thread.Sleep(20);
            }
            throw new TimeoutException("no frame-loss report reached ingress; " + Describe());
        }
    }
}
