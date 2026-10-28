// ◆ Counts unexpected offers; these binding-lifetime cases never open a provider or admit an image.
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
