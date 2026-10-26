// ◆ Scripted frame subscription (IFrameSubscription) for this unit's Protocol cases: the configuration reading the
//   Protocol takes before it subscribes a page is scripted and every read is recorded.
using System.Collections.Generic;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ScriptedFrameStream : IFrameSubscription
    {
        private readonly object _gate = new object();
        private readonly List<string> _reads = new List<string>();

        internal ScriptedFrameStream()
        {
            Reading = new FrameSubscriptionReading(FrameSubscriptionStatus.NotConfigured, null);
        }

        internal FrameSubscriptionReading Reading { get; set; }

        internal string[] Reads()
        {
            lock (_gate) return _reads.ToArray();
        }

        public FrameSubscriptionReading Read(string executionId)
        {
            lock (_gate) _reads.Add(executionId);
            return Reading;
        }
    }
}
