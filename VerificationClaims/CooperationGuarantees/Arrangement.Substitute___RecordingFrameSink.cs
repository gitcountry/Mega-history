//◆ Scope: Retains actual browser frame offers for the contained-browser cooperation.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Invariant:    Accepts and retains offers in arrival order. AwaitFrame requires a positive offer within the
    //◆               watchdog.
    internal sealed class RecordingFrameSink : IFrameSink
    {
        private readonly object _gate = new object();
        private readonly List<FrameOffer> _offers = new List<FrameOffer>();

        public SinkAnswer Offer(FrameOffer offer)
        {
            lock (_gate) _offers.Add(offer);
            return SinkAnswer.Accepted;
        }

        internal FrameOffer[] Offers()
        {
            lock (_gate) return _offers.ToArray();
        }

        internal FrameOffer AwaitFrame(SessionRef session)
        {
            DateTime deadline = DateTime.UtcNow + ContainedBrowserParticipants.Watchdog;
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
