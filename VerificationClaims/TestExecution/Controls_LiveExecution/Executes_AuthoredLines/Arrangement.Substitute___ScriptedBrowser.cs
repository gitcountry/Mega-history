// ◆ A scripted browser box: one answer per session or operation call, every request and token kept in order.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] Contract-valid by default: an operation Concludes Succeeded (FreshIssued for a state-changing one,
    //   no issuance for a read-only one) with a closing reading at tick 6000; a session is Established as session-1
    //   with no members, an end Ended. A case replaces any answer. OperationHold, when set, is entered inside each
    //   operation or session call before it answers. Boundary reading, retirement and intervention belong to the
    //   lifecycle, never to a line, so they fail the case.
    internal sealed class ScriptedBrowser : IBrowserSessions, IBrowserEffects
    {
        private readonly object _gate = new object();
        private readonly CallLog _log;
        internal readonly List<PerformRequest> Performs = new List<PerformRequest>();
        internal readonly List<EstablishSessionRequest> Establishes = new List<EstablishSessionRequest>();
        internal readonly List<EndSessionRequest> Ends = new List<EndSessionRequest>();
        internal readonly List<CancellationToken> Tokens = new List<CancellationToken>();
        internal Func<PerformRequest, EffectFacts> OnPerform;
        internal Func<EstablishSessionRequest, SessionAnswer> OnEstablish;
        internal Func<EndSessionRequest, SessionEndAnswer> OnEnd;
        internal Rendezvous OperationHold;

        internal ScriptedBrowser(CallLog log)
        {
            _log = log;
        }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Performs.Add(request);
                Tokens.Add(cancellation);
            }
            _log.Add("browser:perform");
            if (OperationHold != null) OperationHold.Enter();
            lock (_gate)
            {
                if (OnPerform != null) return OnPerform(request);
                return LineInputs.Effect(EffectStatus.Concluded, ObjectiveResultKind.Succeeded, request.Attempt == null ? (IssueStatus?)null : IssueStatus.FreshIssued, 0, request.Attempt != null, LineInputs.At(6000));
            }
        }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Establishes.Add(request);
                Tokens.Add(cancellation);
            }
            _log.Add("browser:establish");
            if (OperationHold != null) OperationHold.Enter();
            lock (_gate)
            {
                if (OnEstablish != null) return OnEstablish(request);
                return LineInputs.Established(LineInputs.Session(1), System.Collections.Immutable.ImmutableArray<Mega.TestExecution.Controls_OwnedProcesses.ProcessRef>.Empty, SessionStatus.Established, IssueStatus.FreshIssued, 0, true);
            }
        }

        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation)
        {
            lock (_gate)
            {
                Ends.Add(request);
                Tokens.Add(cancellation);
            }
            _log.Add("browser:end");
            if (OperationHold != null) OperationHold.Enter();
            lock (_gate) return OnEnd != null ? OnEnd(request) : LineInputs.Ended(SessionEndStatus.Ended, IssueStatus.FreshIssued);
        }

        public BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("a line never reads the boundary");
        }

        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("a line never retires the browser");
        }

        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        {
            throw new InvalidOperationException("a line never intervenes");
        }
    }
}
