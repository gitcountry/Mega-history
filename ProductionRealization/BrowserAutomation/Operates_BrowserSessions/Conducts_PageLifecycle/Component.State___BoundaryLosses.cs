//◆ Retains each boundary loss once in first-observed order with closing context.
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
    //◆ State: one private gate guards every field and nothing is called under it. Sequences start at 1 and
    //◆  follow the order this box first merged each loss. One provider means one control connection, so at most one
    //◆  ControlDisconnected is kept; at most one PageClosed per session page and one MemberExited per exact member.
    //◆  Nothing is ever removed: retirement clears nothing and reads answer from this order.
    //◆ closure context: Execution once retirement began before the loss was received, else Session when
    //◆  that loss's own session's EndSession began before it, else None with a null ClosureBegan. "Before" compares
    //◆  the two receipt ticks when both readings share an established clock domain; otherwise this box had already
    //◆  begun closing when it merged the loss. Context only: it confers no expectation or authority.
    internal sealed class BoundaryLosses
    {
        private readonly object _gate = new object();
        private readonly List<BrowserLoss> _losses = new List<BrowserLoss>();
        //◆ each row is the exact BrowserLoss already created for that session's PageClosed; no separate copy.
        private readonly List<BrowserLoss> _closedPages = new List<BrowserLoss>();
        private readonly List<ProcessRef> _exited = new List<ProcessRef>();
        //◆ each row is the exact session and observation BeginSessionClosure first latched for it.
        private readonly List<SessionClosure> _closingSessions = new List<SessionClosure>();
        private long _disconnectSequence;
        private bool _retiring;
        private ObservationTime _retirementBegan;
        private bool _retirementTimeChosen;
        private bool _retirementStopsRequested;

        //◆ keeps the first control-connection loss once; a later report of it returns the kept sequence.
        internal long RecordDisconnect(SessionRef session, ObservationTime received)
        {
            lock (_gate)
            {
                if (_disconnectSequence != 0) return _disconnectSequence;
                _disconnectSequence = Add(BrowserLossKind.ControlDisconnected, session, null, received, null).Sequence;
                return _disconnectSequence;
            }
        }

        //◆ the kept control-connection loss's sequence, 0 when none was merged.
        internal long DisconnectSequence()
        {
            lock (_gate) return _disconnectSequence;
        }

        //◆ keeps one closure per session page; a later report of it returns the kept sequence.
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

        //◆ the kept page closure's sequence for this session, 0 when none was merged.
        internal long PageClosedSequence(SessionRef session)
        {
            lock (_gate) return PageClosedLocked(session);
        }

        //◆ an observed exit of an exact member, once: Received is the standing's finding (Observed) and
        //◆  SourceTime its exit occurrence exactly as established, never the finding substituted for it. A standing
        //◆  that is not Exited records nothing.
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

        //◆ Retirement intent is known in memory before any callback-capable stop fanout. Until a
        //◆  pre-stop reading is established its time is unknown; kept losses are never rewritten afterward.
        internal void BeginRetirement()
        {
            lock (_gate)
            {
                if (_retiring) return;
                _retiring = true;
            }
        }

        //◆ Select the first optional reading only before stops began. A concurrent request may already
        //◆  have started them; its unknown time remains unknown, never replaced by a later observation.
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

        //◆ the first EndSession closure of each session latches when it began.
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

        //◆ every kept loss after `afterSequence` in sequence order; LastSequence is the last returned, or
        //◆  afterSequence when none is newer.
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

        //◆ one session's own closure latch: the session and the observation BeginSessionClosure first recorded for it.
        private sealed class SessionClosure
        {
            internal SessionClosure(SessionRef session, ObservationTime began) { Session = session; Began = began; }
            internal SessionRef Session { get; }
            internal ObservationTime Began { get; }
        }
    }
}
