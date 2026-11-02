//◆ Scripts one supported operation's objective facts and records the exact request the line dispatched.
//◆ Best-known arts: recording test double; command/query distinction preserved in the recorded request.
//◇ Minimal sufficiency: scripted facts replace a real provider, its issuance gate and its polling.
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◆ Scripted port, not the real browser: it performs nothing, asks no issuance and establishes no provider
    //◆ activity. Every recorded request is the subject's own, so an absent attempt or a repeated dispatch is read
    //◆ from the actual calls rather than from this substitute's defaults. Intervene refuses loudly because this
    //◆ line owner never intervenes.
    internal sealed class ScriptedBrowserEffects : IBrowserEffects
    {
        private readonly List<PerformRequest> _requests = new List<PerformRequest>();
        private readonly Queue<EffectFacts> _answers = new Queue<EffectFacts>();
        private Mega.Tests.TestFacilities.Controls_TestTime.UndeliveredTimerClock _clock;
        private System.TimeSpan _elapse;

        internal void Script(EffectFacts facts) { _answers.Enqueue(facts); }
        internal PerformRequest[] Requests() { return _requests.ToArray(); }

        //◆ Consume that much of the operation's own budget before answering, as a real polling operation does, so
        //◆ a case can let this line's own cut actually lapse rather than asserting against a frozen clock.
        internal void ElapseOnPerform(Mega.Tests.TestFacilities.Controls_TestTime.UndeliveredTimerClock clock,
            System.TimeSpan elapsed)
        {
            _clock = clock;
            _elapse = elapsed;
        }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        {
            _requests.Add(request);
            if (_clock != null) _clock.Advance(_elapse);
            return _answers.Count == 0 ? null : _answers.Dequeue();
        }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never intervenes in the browser");
        }
    }
}
