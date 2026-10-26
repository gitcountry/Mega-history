// ◆ IFrameSink for the B1 Pair: accepts and keeps every frame offer the real stream delivers.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    // [Constraint] every offer is Accepted and kept in arrival order; AwaitFrame waits, bounded by the watchdog, for
    //   the first Frame offer of one session.
    internal sealed class RecordingFrameSink : IFrameSink
    {
        private readonly object _gate = new object();
        private readonly List<FrameOffer> _offers = new List<FrameOffer>();

        public SinkAnswer Offer(FrameOffer offer)
        {
            lock (_gate) _offers.Add(offer);
            return SinkAnswer.Accepted;
        }

        internal FrameOffer AwaitFrame(SessionRef session)
        {
            DateTime deadline = DateTime.UtcNow + BrowserSessionsWithOwnedProcesses.Watchdog;
            while (DateTime.UtcNow < deadline)
            {
                lock (_gate)
                {
                    foreach (FrameOffer each in _offers)
                    {
                        if (each.Kind == FrameOfferKind.Frame && each.Session != null && each.Session.SessionId == session.SessionId) return each;
                    }
                }
                Thread.Sleep(20);
            }
            throw new TimeoutException("no frame of " + session.SessionId + " reached the sink");
        }
    }
}
