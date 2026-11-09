//◆ Validate the exact handoff and observe the original host or origin writer exclusion.
//◆ Best-known arts: read-only evidence; exact PID and birth; source-prefix integrity.
//◇ Minimal sufficiency: it observes release rather than binding handoff or reading background video state.
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecution.Settles_ExecutionObligations.Observes_LiveRelease
{
    internal sealed class LiveReleaseObservation : ILiveHandoff
    {
        private readonly IRecordRead _record;
        private readonly IHostObservation _observation;

        internal LiveReleaseObservation(IRecordRead record, IHostObservation observation)
        { _record = record; _observation = observation; }

        //◆ Both routes only read: no handoff is bound or repaired, no fact is written, and no dispatch,
        //◆  finalization or publication answer is consulted as release authority.
        //◆ Every port call carries the request's own cut and token unchanged, and each port's elapsed-first end
        //◆  stays itself; this observer keeps no clock and infers no death from elapsed or wall-clock time.
        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Execution == null) return Answer(SettlementStatus.Unavailable);
            //◆ An acknowledged activation or an expected terminal identity is an activation expectation, which
            //◆  forbids the never-activated shortcut; without one there is no identity a handoff could match.
            if (request.ActivationAcknowledged || !string.IsNullOrEmpty(request.ExpectedTerminalIdentity))
                return ReadDischarge(request, cancellation);
            return ReadNeverActivated(request, cancellation);
        }

        //◆ Order: bind the exact Commands extent, observe the exact original host, then reread the origin. The
        //◆  reread is last so an observed exit precedes it and no publication of the dying writer passes unseen.
        //◆ Discharged needs the origin's own writer exclusion and an exact host that is neither live nor
        //◆  unreadable: a Busy, refused or unknown answer is never a release.
        private SettlementAnswer ReadDischarge(SettlementRequest request, CancellationToken cancellation)
        {
            SourceRead source = _record.ReadSources(request.Execution.Root, request.Execution, request.Cut,
                cancellation);
            if (source == null) return Answer(SettlementStatus.Unavailable);
            if (source.Status == RecordReadStatus.Expired) return Answer(SettlementStatus.Expired);
            if (source.Status == RecordReadStatus.Cancelled) return Answer(SettlementStatus.Cancelled);
            //◆ A readable prefix, original or copied, releases nothing: it only fixes the extent the origin reread
            //◆  must still name.
            if (source.Commands == null
                || (source.Status != RecordReadStatus.Read && source.Status != RecordReadStatus.End))
                return Answer(SettlementStatus.Unavailable);

            ProcessState host;
            SettlementAnswer unobserved = ObserveOriginalHost(request, cancellation, out host);
            if (unobserved != null) return unobserved;
            //◆ A live exact host can append again whatever the origin answers, so no origin read is taken.
            if (host == ProcessState.Alive)
                return Blocked(SettlementStatus.Owed, SettlementBlocker.OriginalHostMayStillWrite);

            ReleaseRead release = _record.ReadReleasedHandoff(request.Execution, source.Commands, request.Cut,
                cancellation);
            if (release == null) return Answer(SettlementStatus.Unavailable);
            if (release.Status == ReleaseReadStatus.Expired) return Answer(SettlementStatus.Expired);
            if (release.Status == ReleaseReadStatus.Cancelled) return Answer(SettlementStatus.Cancelled);
            //◆ Only the origin-strict writer exclusion witnesses release: Busy or a refused origin leaves the
            //◆  original writer unexcluded, and an unreadable probe stays unavailable rather than released.
            //◆ The reread is given exactly the extent bound above, so the origin validates that named prefix and
            //◆  refuses a changed or truncated one instead of answering from another extent. A pure append past
            //◆  that end is unseen rather than refused, so nothing here promises a source that cannot grow.
            //◆ Busy is named as itself: at THIS point the exact original host is positively Exited or
            //◆  NotPresent, and the origin's own deny-writers open was refused, so SOME writer holds that exact
            //◆  file now. It is not a handoff, not a release and not proof that one will exist: it is the one
            //◆  blocker whose condition is a present holder rather than a wrong extent or an unreadable probe.
            //◆ A refused, unavailable or unknown origin keeps OriginalHostMayStillWrite, because a changed
            //◆  prefix and an unreadable probe establish nothing at all about a holder.
            if (release.Status == ReleaseReadStatus.Busy)
                return Blocked(SettlementStatus.Owed, SettlementBlocker.OriginWriterBusy);
            if (release.Status != ReleaseReadStatus.WriterExcluded)
                return Blocked(release.Status == ReleaseReadStatus.Unavailable
                    ? SettlementStatus.Unavailable : SettlementStatus.Owed,
                    SettlementBlocker.OriginalHostMayStillWrite);

            HandoffFact handoff = release.Handoff;
            if (handoff == null) return Blocked(SettlementStatus.Owed, SettlementBlocker.HandoffNotBound);
            //◆ A basis naming no terminal fact is no durable terminal: the record admits a handoff on a nonnull
            //◆  basis alone, so an unestablished identity here is this observer's to refuse.
            if (handoff.Terminal == null || string.IsNullOrEmpty(handoff.Terminal.FactId))
                return Blocked(SettlementStatus.Owed, SettlementBlocker.TerminalNotDurable);
            //◆ Both identities must be positively established before they are compared, so two absent identities
            //◆  never match: the discharge route settles nothing without an expected terminal identity. The
            //◆  handoff's own identity names its row, not the terminal it hands over.
            if (string.IsNullOrEmpty(request.ExpectedTerminalIdentity)
                || !string.Equals(handoff.Terminal.FactId, request.ExpectedTerminalIdentity))
                return Blocked(SettlementStatus.Owed, SettlementBlocker.TerminalMismatch);
            return new SettlementAnswer(SettlementStatus.Settled, SettlementBasis.Discharged,
                ImmutableArray<SettlementBlocker>.Empty);
        }

        //◆ Never activated needs a true observed exit of the exact host and then an absent activation: the exit
        //◆  must precede that second read, or a host still writing its header would read as never started.
        private SettlementAnswer ReadNeverActivated(SettlementRequest request, CancellationToken cancellation)
        {
            ProcessState host;
            SettlementAnswer unobserved = ObserveOriginalHost(request, cancellation, out host);
            if (unobserved != null) return unobserved;
            //◆ Only Exited establishes that this host can no longer activate; Alive and NotPresent do not, so
            //◆  neither opens the shortcut.
            if (host != ProcessState.Exited)
                return Blocked(SettlementStatus.Owed, SettlementBlocker.OriginalHostMayStillWrite);
            ActivationRead activation = _record.ReadActivation(request.Execution.Root, request.Execution,
                request.Cut, cancellation);
            if (activation == null) return Answer(SettlementStatus.Unavailable);
            if (activation.Status == RecordReadStatus.Expired) return Answer(SettlementStatus.Expired);
            if (activation.Status == RecordReadStatus.Cancelled) return Answer(SettlementStatus.Cancelled);
            //◆ A readable source holding no activation row is the positive absence of an activation. An absent
            //◆  source states only that no record is there now and never that none existed, so it stays
            //◆  unavailable however this host ended.
            if (activation.Status == RecordReadStatus.NoActivation)
                return new SettlementAnswer(SettlementStatus.Settled, SettlementBasis.NeverActivated,
                    ImmutableArray<SettlementBlocker>.Empty);
            //◆ An activation that did land owes a release this request carries no expected identity to observe.
            if (activation.Status == RecordReadStatus.Read)
                return Blocked(SettlementStatus.Owed, SettlementBlocker.HandoffNotBound);
            return Answer(SettlementStatus.Unavailable);
        }

        //◆ Observe the exact original host once: PID and birth together, one row for the one requested process.
        //◆  NotPresent states only that no process holds that identity now and is never read as an exit; an
        //◆  unreadable identity stays Unknown and is never a death. A null answer means the state is unestablished.
        private SettlementAnswer ObserveOriginalHost(SettlementRequest request, CancellationToken cancellation,
            out ProcessState state)
        {
            state = ProcessState.Unknown;
            ProcessRef host = request.OriginalHost;
            //◆ Without an exact identity nothing can be observed about further writing.
            if (host == null) return Blocked(SettlementStatus.Owed, SettlementBlocker.OriginalHostMayStillWrite);
            ObserveProcessesResult reading = _observation.ObserveProcesses(
                new ObserveProcessesRequest(ImmutableArray.Create(host), request.Cut), cancellation);
            if (reading == null) return Answer(SettlementStatus.Unavailable);
            if (reading.Status == ReadingStatus.Expired) return Answer(SettlementStatus.Expired);
            if (reading.Status == ReadingStatus.Cancelled) return Answer(SettlementStatus.Cancelled);
            if (reading.Status != ReadingStatus.Found || reading.Standings.IsDefault
                || reading.Standings.Length != 1 || !Exact(reading.Standings[0], host))
                return Blocked(SettlementStatus.Unavailable, SettlementBlocker.OriginalHostMayStillWrite);
            state = reading.Standings[0].State;
            if (state == ProcessState.Unknown)
                return Blocked(SettlementStatus.Unavailable, SettlementBlocker.OriginalHostMayStillWrite);
            return null;
        }

        //◆ One process identity: the same PID born at the same instant. A reused PID is another process.
        private static bool Exact(ProcessStanding standing, ProcessRef host)
        {
            return standing != null && standing.Process != null && standing.Process.Pid == host.Pid
                && standing.Process.StartTime.UtcTicks == host.StartTime.UtcTicks;
        }

        private static SettlementAnswer Answer(SettlementStatus status)
        {
            return new SettlementAnswer(status, SettlementBasis.None, ImmutableArray<SettlementBlocker>.Empty);
        }

        private static SettlementAnswer Blocked(SettlementStatus status, SettlementBlocker blocker)
        {
            return new SettlementAnswer(status, SettlementBasis.None, ImmutableArray.Create(blocker));
        }
    }
}
