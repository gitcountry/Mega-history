//◆ Scope: Match the exact handoff to the accepted terminal and host, and observe host and origin writer exclusion.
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

        //◆ Invariant:    Both settlement routes are read-only. Carry the request's cut and token unchanged. Infer no
        //◆               death from elapsed or wall-clock time.
        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Execution == null) return Answer(SettlementStatus.Unavailable);
            if (request.ActivationAcknowledged || !string.IsNullOrEmpty(request.ExpectedTerminalIdentity))
                return ReadDischarge(request, cancellation);
            return ReadNeverActivated(request, cancellation);
        }

        //◆ Duty:
        //◆   Actor:      The release observer.
        //◆   Do:         Bind the exact Commands extent, observe the exact original host, then always ask the origin
        //◆               to validate and exclude its writer. An unreadable host prevents discharge. A host that still
        //◆               lives is discharged only by its acknowledged activation's live handoff.
        private SettlementAnswer ReadDischarge(SettlementRequest request, CancellationToken cancellation)
        {
            ActivationRead activation = _record.ReadActivation(request.Execution.Root, request.Execution,
                request.Cut, cancellation);
            if (activation == null) return Answer(SettlementStatus.Unavailable);
            if (activation.Status == RecordReadStatus.Expired) return Answer(SettlementStatus.Expired);
            if (activation.Status == RecordReadStatus.Cancelled) return Answer(SettlementStatus.Cancelled);
            if (activation.Status != RecordReadStatus.Read || activation.Commands == null)
                return Answer(SettlementStatus.Unavailable);

            ProcessState host;
            SettlementAnswer unobserved = ObserveOriginalHost(request, cancellation, out host);
            if (unobserved != null) return unobserved;
            bool alive = host == ProcessState.Alive;

            ReleaseRead release = _record.ReadReleasedHandoff(request.Execution, activation.Commands, request.Cut,
                cancellation);
            if (release == null) return Answer(SettlementStatus.Unavailable);
            if (release.Status == ReleaseReadStatus.Expired) return Answer(SettlementStatus.Expired);
            if (release.Status == ReleaseReadStatus.Cancelled) return Answer(SettlementStatus.Cancelled);
            //◆ BoundInference:
            //◆   From:       WriterExcluded on the exact reread.
            //◆   Warrants:   Origin writer exclusion at the named extent.
            //◆   LeavesOpen: Later appends outside that extent.
            //◆ Invariant:    Busy names a present holder as the blocker once a terminal is durable in the bound
            //◆               extent or the exact host is positively Exited or NotPresent. A live host with no
            //◆               terminal keeps the older blocker at once. A refused, unavailable or unknown origin
            //◆               establishes no holder and keeps the older blocker.
            if (release.Status == ReleaseReadStatus.Busy)
                return Blocked(SettlementStatus.Owed, alive && activation.AcceptedTerminal == null
                    ? SettlementBlocker.OriginalHostMayStillWrite : SettlementBlocker.OriginWriterBusy);
            if (release.Status != ReleaseReadStatus.WriterExcluded)
                return Blocked(release.Status == ReleaseReadStatus.Unavailable
                    ? SettlementStatus.Unavailable : SettlementStatus.Owed,
                    SettlementBlocker.OriginalHostMayStillWrite);

            HandoffFact handoff = release.Handoff;
            //◆ Invariant:    A host that still lives is discharged only by its acknowledged activation's live
            //◆               handoff, the one bound after its foreground cleanup was observed. An unacknowledged
            //◆               activation can reopen, and a recovered handoff or none keeps the host's own blocker,
            //◆               which never wakes recovery.
            if (alive && (!request.ActivationAcknowledged || handoff == null
                || handoff.ForegroundCleanup != ObservedEffect.Observed))
                return Blocked(SettlementStatus.Owed, SettlementBlocker.OriginalHostMayStillWrite);
            if (handoff == null) return Blocked(SettlementStatus.Owed, SettlementBlocker.HandoffNotBound);
            TerminalSnapshot accepted = release.AcceptedTerminal;
            if (handoff.Terminal == null || string.IsNullOrEmpty(handoff.Terminal.FactId) || accepted == null
                || accepted.Basis == null || string.IsNullOrEmpty(accepted.Basis.FactId))
                return Blocked(SettlementStatus.Owed, SettlementBlocker.TerminalNotDurable);
            //◆ Invariant:    The expected terminal is the one reported to the fixture, or the extent's accepted
            //◆               terminal when none was reported. A reported one must be the accepted one, and the
            //◆               handoff must name the accepted basis exactly. The handoff row identity cannot substitute.
            if ((!string.IsNullOrEmpty(request.ExpectedTerminalIdentity)
                    && !string.Equals(request.ExpectedTerminalIdentity, accepted.Basis.FactId))
                || handoff.Terminal.Kind != accepted.Basis.Kind
                || !string.Equals(handoff.Terminal.FactId, accepted.Basis.FactId))
                return Blocked(SettlementStatus.Owed, SettlementBlocker.TerminalMismatch);
            //◆ Invariant:    The handoff names the activation's own host, and that host is the exact original host
            //◆               asked about, by PID and birth. Any other or unnamed host keeps the host's blocker.
            ParticipantIdentity activated = activation.Activation == null ? null : activation.Activation.Host;
            if (!SameHost(handoff.Host, activated) || !SameHost(activated, request.OriginalHost))
                return Blocked(SettlementStatus.Owed, SettlementBlocker.OriginalHostMayStillWrite);
            return new SettlementAnswer(SettlementStatus.Settled, SettlementBasis.Discharged,
                ImmutableArray<SettlementBlocker>.Empty);
        }

        //◆ Invariant:    Observe exact-host Exited before reading for positive activation absence. NotPresent is
        //◆               insufficient.
        private SettlementAnswer ReadNeverActivated(SettlementRequest request, CancellationToken cancellation)
        {
            ProcessState host;
            SettlementAnswer unobserved = ObserveOriginalHost(request, cancellation, out host);
            if (unobserved != null) return unobserved;
            if (host != ProcessState.Exited)
                return Blocked(SettlementStatus.Owed, SettlementBlocker.OriginalHostMayStillWrite);
            ActivationRead activation = _record.ReadActivation(request.Execution.Root, request.Execution,
                request.Cut, cancellation);
            if (activation == null) return Answer(SettlementStatus.Unavailable);
            if (activation.Status == RecordReadStatus.Expired) return Answer(SettlementStatus.Expired);
            if (activation.Status == RecordReadStatus.Cancelled) return Answer(SettlementStatus.Cancelled);
            //◆ BoundInference:
            //◆   From:       NoActivation in a readable source after exact host exit.
            //◆   Warrants:   There was no activation. A missing source stays unavailable and cannot establish no
            //◆               activation.
            if (activation.Status == RecordReadStatus.NoActivation)
                return new SettlementAnswer(SettlementStatus.Settled, SettlementBasis.NeverActivated,
                    ImmutableArray<SettlementBlocker>.Empty);
            if (activation.Status == RecordReadStatus.Read)
                return Blocked(SettlementStatus.Owed, SettlementBlocker.HandoffNotBound);
            return Answer(SettlementStatus.Unavailable);
        }

        //◆ Invariant:    Observe the exact PID and birth once. Unknown, NotPresent and an absent answer establish no
        //◆               exit.
        private SettlementAnswer ObserveOriginalHost(SettlementRequest request, CancellationToken cancellation,
            out ProcessState state)
        {
            state = ProcessState.Unknown;
            ProcessRef host = request.OriginalHost;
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

        private static bool Exact(ProcessStanding standing, ProcessRef host)
        {
            return standing != null && standing.Process != null && standing.Process.Pid == host.Pid
                && standing.Process.StartTime.UtcTicks == host.StartTime.UtcTicks;
        }

        private static bool SameHost(ParticipantIdentity named, ParticipantIdentity asked)
        {
            return named != null && asked != null && named.Pid == asked.Pid
                && named.StartTime.UtcTicks == asked.StartTime.UtcTicks;
        }

        private static bool SameHost(ParticipantIdentity named, ProcessRef asked)
        {
            return named != null && asked != null && named.Pid == asked.Pid
                && named.StartTime.UtcTicks == asked.StartTime.UtcTicks;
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
