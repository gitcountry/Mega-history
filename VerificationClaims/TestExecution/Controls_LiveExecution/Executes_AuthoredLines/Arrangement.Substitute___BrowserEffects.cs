//◆ Scope: Scripts objective provider facts and records the authored line's exact dispatch request.
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◆ BoundInference:
    //◆   From:       Recorded scripted requests.
    //◆   Warrants:   What the subject dispatched. Intervention throws when called.
    //◆   LeavesOpen: Actual browser activity, issuance or effect.
    internal sealed class ScriptedBrowserEffects : IBrowserEffects
    {
        private readonly List<PerformRequest> _requests = new List<PerformRequest>();
        private readonly Queue<EffectFacts> _answers = new Queue<EffectFacts>();
        private Mega.Tests.TestFacilities.Controls_TestTime.UndeliveredTimerClock _clock;
        private System.TimeSpan _elapse;
        private CancellationTokenSource _withdraw;

        internal void Script(EffectFacts facts) { _answers.Enqueue(facts); }
        internal PerformRequest[] Requests() { return _requests.ToArray(); }
        internal System.Func<VerificationImageAnswer> AnswerVerificationImage { get; set; }
        internal int ImageCalls { get; private set; }

        //◆ Invariant:    Advance the supplied clock inside Perform before answering so the original operation budget
        //◆               can actually lapse.
        internal void ElapseOnPerform(Mega.Tests.TestFacilities.Controls_TestTime.UndeliveredTimerClock clock,
            System.TimeSpan elapsed)
        {
            _clock = clock;
            _elapse = elapsed;
        }

        //◆ Invariant:    Withdraw the caller's own token during Perform so later steps face a real in-call withdrawal.
        internal void CancelOnPerform(CancellationTokenSource source) { _withdraw = source; }

        public VerificationImageAnswer CaptureVerificationImage(SessionRef session, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ImageCalls++;
            return AnswerVerificationImage == null ? new VerificationImageAnswer(VerificationImageStanding.Unavailable)
                : AnswerVerificationImage();
        }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        {
            _requests.Add(request);
            if (_clock != null) _clock.Advance(_elapse);
            if (_withdraw != null) _withdraw.Cancel();
            return _answers.Count == 0 ? null : _answers.Dequeue();
        }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never intervenes in the browser");
        }
    }
}
