//◆ Scope: Validate the exact handoff and observe the original host or origin writer exclusion.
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
        //◆   Do:         Bind the exact Commands extent, observe the exact original host, then ask the origin to
        //◆               validate and exclude its writer. An alive or unreadable host prevents discharge.
        private SettlementAnswer ReadDischarge(SettlementRequest request, CancellationToken cancellation)
        {
            ActivationRead activation = _record.ReadActivation(request.Execution.Root, request.Execution,
                request.Cut, cancellation);
            if (activation == null) return Answer(SettlementStatus.Unavailable);
            if (activation.Status == RecordReadStatus.Expired) return Answer(SettlementStatus.Expired);
            if (activation.Status == RecordReadStatus.Cancelled) return Answer(SettlementStatus.Cancelled);
            if (activation.Status == RecordReadStatus.NoActivation)
                return Blocked(SettlementStatus.Owed, SettlementBlocker.HandoffNotBound);
            if (activation.Status != RecordReadStatus.Read || activation.Commands == null)
                return Answer(SettlementStatus.Unavailable);

            ProcessState host;
            SettlementAnswer unobserved = ObserveOriginalHost(request, cancellation, out host);
            if (unobserved != null) return unobserved;
            if (host == ProcessState.Alive)
                return Blocked(SettlementStatus.Owed, SettlementBlocker.OriginalHostMayStillWrite);

            ReleaseRead release = _record.ReadReleasedHandoff(request.Execution, activation.Commands, request.Cut,
                cancellation);
            if (release == null) return Answer(SettlementStatus.Unavailable);
            if (release.Status == ReleaseReadStatus.Expired) return Answer(SettlementStatus.Expired);
            if (release.Status == ReleaseReadStatus.Cancelled) return Answer(SettlementStatus.Cancelled);
            //◆ Meaning:
            //◆   From:       WriterExcluded on the exact reread.
            //◆   Warrants:   Origin writer exclusion at the named extent.
            //◆   Excludes:   Source immutability. Appends beyond the named end are outside this read.
            //◆ Invariant:    Busy names a present holder only here, where the exact host is already positively
            //◆               Exited or NotPresent. A refused, unavailable or unknown origin establishes no
            //◆               holder and keeps the older blocker.
            if (release.Status == ReleaseReadStatus.Busy)
                return Blocked(SettlementStatus.Owed, SettlementBlocker.OriginWriterBusy);
            if (release.Status != ReleaseReadStatus.WriterExcluded)
                return Blocked(release.Status == ReleaseReadStatus.Unavailable
                    ? SettlementStatus.Unavailable : SettlementStatus.Owed,
                    SettlementBlocker.OriginalHostMayStillWrite);

            HandoffFact handoff = release.Handoff;
            if (handoff == null) return Blocked(SettlementStatus.Owed, SettlementBlocker.HandoffNotBound);
            if (handoff.Terminal == null || string.IsNullOrEmpty(handoff.Terminal.FactId))
                return Blocked(SettlementStatus.Owed, SettlementBlocker.TerminalNotDurable);
            //◆ Invariant:    An expected terminal and the handoff terminal both need established identities. The
            //◆               handoff row identity cannot substitute.
            if (string.IsNullOrEmpty(request.ExpectedTerminalIdentity)
                || !string.Equals(handoff.Terminal.FactId, request.ExpectedTerminalIdentity))
                return Blocked(SettlementStatus.Owed, SettlementBlocker.TerminalMismatch);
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
            //◆ Meaning:
            //◆   From:       NoActivation in a readable source after exact host exit.
            //◆   Warrants:   Positive absence of an activation.
            //◆   Excludes:   A missing source, which remains unavailable.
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
