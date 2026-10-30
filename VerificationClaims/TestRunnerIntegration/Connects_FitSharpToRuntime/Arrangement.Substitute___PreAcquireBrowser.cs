// ◆ Empty local browser ownership in the pre-acquisition Pair; no provider operation is permitted.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class PreAcquireBrowser : IBrowserSessions, IBrowserEffects
    {
        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no browser in this Pair"); }
        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no browser in this Pair"); }
        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation) { throw new InvalidOperationException("no effect in this Pair"); }
        public BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation)
        {
            CutEnd end = PreAcquireCase.End(request.Cut, cancellation);
            return new BrowserBoundaryReading(end == CutEnd.Expired ? BoundaryReadingStatus.Expired : end == CutEnd.Withdrawn ? BoundaryReadingStatus.Cancelled : BoundaryReadingStatus.Read, ImmutableArray<BrowserLoss>.Empty, 0);
        }
        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        { return new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, null); }
        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        { return new BrowserRetireAnswer(BrowserRetireStatus.Retired, ImmutableArray<ProcessRef>.Empty, 0, 0, null, null); }
    }
}
