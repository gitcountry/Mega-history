//◆ Scope: Retain boundary losses once in merge order with closing context.
//◆ Best-known arts: event identity; monotonic state transitions.
//◇ Minimal sufficiency: one local loss ledger; no external monitoring service.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Invariant:    One gate guards immutable retained observations. Assign positive sequence in merge order.
    //◆               Deduplicate the one control disconnect, each session page closure and each exact member exit.
    //◆               Retirement clears nothing.
    //◆ Invariant:    Prefer execution closing context to session closing. Compare receipt ticks only in a shared
    //◆               established clock domain; otherwise use whether closure had already begun at merge. Context grants
    //◆               no authority or expectation.
    internal sealed class BoundaryLosses
    {
        private readonly object _gate = new object();
        private readonly List<BrowserLoss> _losses = new List<BrowserLoss>();
        private readonly List<BrowserLoss> _closedPages = new List<BrowserLoss>();
        private readonly List<ProcessRef> _exited = new List<ProcessRef>();
        private readonly List<SessionClosure> _closingSessions = new List<SessionClosure>();
        private long _disconnectSequence;
        private bool _retiring;
        private ObservationTime _retirementBegan;
        private bool _retirementTimeChosen;
        private bool _retirementStopsRequested;

        internal long RecordDisconnect(SessionRef session, ObservationTime received)
        {
            lock (_gate)
            {
                if (_disconnectSequence != 0) return _disconnectSequence;
                _disconnectSequence = Add(BrowserLossKind.ControlDisconnected, session, null, received, null).Sequence;
                return _disconnectSequence;
            }
        }

        internal long DisconnectSequence()
        {
            lock (_gate) return _disconnectSequence;
        }

        internal long RecordPageClosed(SessionRef session, ObservationTime received)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            lock (_gate)
            {
                long kept = PageClosedLocked(session);
                if (kept != 0) return kept;
                BrowserLoss closed = Add(BrowserLossKind.PageClosed, session, null, received, null);
                _closedPages.Add(closed);
                return closed.Sequence;
            }
        }

        internal long PageClosedSequence(SessionRef session)
        {
            lock (_gate) return PageClosedLocked(session);
        }

        //◆ BoundInference:
        //◆   From:       Exact observed exit
        //◆   Warrants:   Received is finding time; SourceTime is the established exit occurrence. A missing process
        //◆               observation does not establish exit, and finding time cannot supply occurrence.
        internal void RecordExit(SessionRef session, ProcessStanding standing)
        {
            if (standing == null || standing.Process == null || standing.State != ProcessState.Exited) return;
            lock (_gate)
            {
                foreach (ProcessRef exited in _exited)
                {
                    if (ExactIdentity.SameMember(exited, standing.Process)) return;
                }
                _exited.Add(standing.Process);
                Add(BrowserLossKind.MemberExited, session, standing.Process, standing.Observed, standing.SourceTime);
            }
        }

        internal bool ExitRecorded(ProcessRef process)
        {
            if (process == null) return false;
            lock (_gate)
            {
                foreach (ProcessRef exited in _exited)
                {
                    if (ExactIdentity.SameMember(exited, process)) return true;
                }
                return false;
            }
        }

        //◆ Invariant:    Latch retirement before callback-capable stop fan-out. Its time may be unknown and retained
        //◆               losses are never rewritten.
        internal void BeginRetirement()
        {
            lock (_gate)
            {
                if (_retiring) return;
                _retiring = true;
            }
        }

        //◆ Invariant:    Only the first pre-stop reading may establish retirement time. A concurrent stop prevents
        //◆               backfilling unknown.
        internal void ObserveRetirementBeforeStops(ObservationTime began)
        {
            lock (_gate)
            {
                if (_retirementTimeChosen || _retirementStopsRequested) return;
                _retirementTimeChosen = true;
                _retirementBegan = began;
            }
        }

        internal void BeginRetirementStops()
        {
            lock (_gate)
            {
                _retirementStopsRequested = true;
                _retirementTimeChosen = true;
            }
        }

        internal void BeginSessionClosure(SessionRef session, ObservationTime began)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            lock (_gate)
            {
                foreach (SessionClosure closing in _closingSessions)
                {
                    if (ExactIdentity.SameSession(closing.Session, session)) return;
                }
                _closingSessions.Add(new SessionClosure(session, began));
            }
        }

        //◆ BoundInference:
        //◆   From:       Read cursor
        //◆   Warrants:   Last returned sequence, or the requested sequence when none is newer.
        internal BrowserBoundaryReading Read(long afterSequence)
        {
            lock (_gate)
            {
                var newer = new List<BrowserLoss>();
                foreach (BrowserLoss loss in _losses)
                {
                    if (loss.Sequence > afterSequence) newer.Add(loss);
                }
                long last = newer.Count == 0 ? afterSequence : newer[newer.Count - 1].Sequence;
                return new BrowserBoundaryReading(BoundaryReadingStatus.Read, ImmutableArray.Create(newer.ToArray()), last);
            }
        }

        private BrowserLoss Add(BrowserLossKind kind, SessionRef session, ProcessRef participant, ObservationTime received, ObservationTime sourceTime)
        {
            long sequence = _losses.Count + 1;
            ClosureScope scope = ClosureScope.None;
            SessionRef target = null;
            ObservationTime began = null;
            if (_retiring && BeganBefore(_retirementBegan, received))
            {
                scope = ClosureScope.Execution;
                began = _retirementBegan;
            }
            else
            {
                for (int at = 0; at < _closingSessions.Count; at++)
                {
                    SessionClosure closing = _closingSessions[at];
                    if (!ExactIdentity.SameSession(closing.Session, session) || !BeganBefore(closing.Began, received)) continue;
                    scope = ClosureScope.Session;
                    target = closing.Session;
                    began = closing.Began;
                    break;
                }
            }
            var loss = new BrowserLoss(sequence, kind, session, participant, received, sourceTime, scope, target, began);
            _losses.Add(loss);
            return loss;
        }

        private long PageClosedLocked(SessionRef session)
        {
            for (int at = 0; at < _closedPages.Count; at++)
            {
                if (ExactIdentity.SameSession(_closedPages[at].Session, session)) return _closedPages[at].Sequence;
            }
            return 0;
        }

        private static bool BeganBefore(ObservationTime began, ObservationTime received)
        {
            if (began == null || received == null || string.IsNullOrEmpty(began.ClockDomain) || !string.Equals(began.ClockDomain, received.ClockDomain)) return true;
            return began.ReceiptTick <= received.ReceiptTick;
        }

        private sealed class SessionClosure
        {
            internal SessionClosure(SessionRef session, ObservationTime began) { Session = session; Began = began; }
            internal SessionRef Session { get; }
            internal ObservationTime Began { get; }
        }
    }
}
