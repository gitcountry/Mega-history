// ◆ Recording IFrameIngress for the ChromeProvider's real-child cases: keeps each event and the reservation order, and
//   can hold the first enqueue so a case controls when the provider's callback leaves ingress.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] an Enqueue arriving after EndSubscription is recorded as a violation, never silently accepted.
    internal sealed class RecordingIngress : IFrameIngress
    {
        private readonly object _gate = new object();
        private readonly List<FrameEvent> _events = new List<FrameEvent>();
        private readonly List<string> _order = new List<string>();
        private int _begins;
        private int _ends;
        private int _lateEnqueues;

        private Hold _holdNext;

        // [Constraint] when set, the first Enqueue enters this hold and returns only when it is released.
        internal Hold HoldFirst { get; set; }

        // [Constraint] the next Enqueue after this call enters the hold (once), whatever arrived before.
        internal void HoldNext(Hold hold)
        {
            lock (_gate) _holdNext = hold;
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
            lock (_gate)
            {
                _ends++;
                _order.Add("end");
            }
        }

        public IngressAnswer Enqueue(FrameEvent frame)
        {
            Hold hold;
            lock (_gate)
            {
                if (_ends > 0) _lateEnqueues++;
                _events.Add(frame);
                _order.Add("enqueue");
                hold = _events.Count == 1 ? HoldFirst : null;
                if (hold == null && _holdNext != null)
                {
                    hold = _holdNext;
                    _holdNext = null;
                }
            }
            if (hold != null) hold.Enter(CancellationToken.None, false);
            lock (_gate) _order.Add("enqueued");
            return IngressAnswer.Accepted;
        }

        // [Constraint] waits (bounded by the real-time watchdog) until at least one Frame event arrived.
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
    }
}
