//◆ Scope:        Scripts session establishment, ending and boundary reads while recording exact requests.
//◆ Best-known arts: recording test double; one coherent collaborator protocol per substitute.
//◇ Minimal sufficiency: scripted answers replace a real Chrome, provider page and loss stream.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_OwnedProcesses;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    //◆ Meaning:
    //◆   From:       Scripted establishment and ending.
    //◆   Warrants:   Requests to this session substitute. Unexpected retirement throws.
    //◆   Excludes:   Provider effects, issuance or an actual browser process.
    internal sealed class ScriptedBrowserSessions : IBrowserSessions
    {
        private readonly List<EstablishSessionRequest> _establishments = new List<EstablishSessionRequest>();
        private readonly List<EndSessionRequest> _ends = new List<EndSessionRequest>();
        private readonly List<ReadBoundaryRequest> _readings = new List<ReadBoundaryRequest>();
        private readonly Queue<SessionAnswer> _establishAnswers = new Queue<SessionAnswer>();
        private readonly Queue<SessionEndAnswer> _endAnswers = new Queue<SessionEndAnswer>();
        private ImmutableArray<BrowserLoss> _losses = ImmutableArray<BrowserLoss>.Empty;

        internal ScriptedBrowserSessions()
        {
            BoundaryStatus = BoundaryReadingStatus.Read;
        }

        internal BoundaryReadingStatus BoundaryStatus { get; set; }

        internal void ScriptEstablish(SessionAnswer answer) { _establishAnswers.Enqueue(answer); }
        internal void ScriptEnd(SessionEndAnswer answer) { _endAnswers.Enqueue(answer); }
        internal void ScriptLosses(ImmutableArray<BrowserLoss> losses) { _losses = losses; }

        internal EstablishSessionRequest[] Establishments() { return _establishments.ToArray(); }
        internal EndSessionRequest[] Ends() { return _ends.ToArray(); }
        internal ReadBoundaryRequest[] Readings() { return _readings.ToArray(); }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        {
            _establishments.Add(request);
            return _establishAnswers.Count == 0 ? null : _establishAnswers.Dequeue();
        }

        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation)
        {
            _ends.Add(request);
            return _endAnswers.Count == 0 ? null : _endAnswers.Dequeue();
        }

        //◆ Invariant:    Read from scripted retained order after the caller's sequence without inferring cause.
        public BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation)
        {
            _readings.Add(request);
            if (BoundaryStatus != BoundaryReadingStatus.Read)
                return new BrowserBoundaryReading(BoundaryStatus, ImmutableArray<BrowserLoss>.Empty, 0);
            List<BrowserLoss> after = new List<BrowserLoss>();
            long last = 0;
            for (int at = 0; at < _losses.Length; at++)
            {
                last = _losses[at].Sequence;
                if (_losses[at].Sequence > request.AfterSequence) after.Add(_losses[at]);
            }
            return new BrowserBoundaryReading(BoundaryReadingStatus.Read,
                ImmutableArray.Create(after.ToArray()), last);
        }

        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never retires the browser");
        }

        //◆ Scope:
        //◆   Owns:       Refuses unexpected diagnostics reads by the line owner.
        //◆   Excludes:   The lifecycle's separate asynchronous diagnostics course.
        public SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request, CancellationToken cancellation)
        {
            throw new System.InvalidOperationException("this line owner never reads session diagnostics");
        }

        //◆ Invariant:    Preserve the scripted loss's received and source times separately.
        internal static BrowserLoss Loss(long sequence, BrowserLossKind kind, SessionRef session,
            ProcessRef participant, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime received,
            Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime sourceTime, ClosureScope closureScope,
            SessionRef closureTarget, Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime closureBegan)
        {
            return new BrowserLoss(sequence, kind, session, participant, received, sourceTime, closureScope,
                closureTarget, closureBegan);
        }
    }
}
