//◆ Scope:        Counts unexpected frame offers in binding-only cases with no provider or image.
//◆ Best-known arts: recording test double; forbidden-interaction checks.
//◇ Minimal sufficiency: An offer counter avoids a media pipeline.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    internal sealed class UncalledFrameSink : IFrameSink
    {
        private int _offers;
        internal int Offers { get { return Volatile.Read(ref _offers); } }
        public SinkAnswer Offer(FrameOffer offer)
        {
            Interlocked.Increment(ref _offers);
            throw new InvalidOperationException("unexpected frame offer");
        }
    }
}
