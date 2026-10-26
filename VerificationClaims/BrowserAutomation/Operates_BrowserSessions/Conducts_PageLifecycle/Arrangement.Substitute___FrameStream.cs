// ◆ Scripted frame stream (IFrameSubscription and IFrameIngress) for this unit's Protocol cases: the subscription
//   reading is scripted; ingress is only handed to the page, never called by the Protocol.
using System;
using System.Collections.Generic;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ScriptedFrameStream : IFrameSubscription, IFrameIngress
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

        public IngressAnswer Enqueue(FrameEvent frame)
        {
            throw new NotSupportedException("only the provider's callbacks enqueue");
        }

        public bool BeginSubscription()
        {
            throw new NotSupportedException("only the provider reserves a subscription");
        }

        public void EndSubscription()
        {
            throw new NotSupportedException("only the provider ends a subscription");
        }
    }
}
