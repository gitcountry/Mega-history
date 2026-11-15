//◆ Scope: Live-release, background reconciliation and worker-launch observations without grants or catalogs.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public enum SettlementStatus { Settled, Owed, Unavailable, Expired, Cancelled }

    public enum SettlementBasis { None, Discharged, NeverActivated }

    public enum SettlementBlocker { TerminalNotDurable,
            TerminalMismatch,
            CleanupNotObserved,
            HandoffNotBound,
            OriginalHostMayStillWrite,
            NativeCustodyOwed,
            OriginWriterBusy }

    public enum ReconcileStatus { Settled, Pending, Busy, Refused, Unavailable, Expired, Cancelled }

    public enum ReconcilePending { JobsPending,
            FinalizationOwed,
            PublicationOwed,
            ReleaseOwed,
            UncertainCommit,
            CleanupOwed,
            NativeCustodyOwed }

    public enum KickStatus { Admitted, Busy, Closed, Refused }

    public enum KickRetireStatus { Retired, Owed, Expired, Cancelled }

    //◆ BoundInference:
    //◆   From:       Pending or Unavailable.
    //◆   Warrants:   Pending names runnable work or the queued place. Visited distinguishes unavailable admission from
    //◆               reached blocked work. Traversal and partial facts bound the census.
    public enum DispatchStanding { Idle, Pending, Unavailable, Expired, Cancelled, Coalesced }

    public sealed class SettlementRequest
    {
        public SettlementRequest(
            ExecutionBinding execution,
            string expectedTerminalIdentity,
            bool activationAcknowledged,
            ProcessRef originalHost,
            MonotonicCut cut)
        {
            Execution = execution;
            ExpectedTerminalIdentity = expectedTerminalIdentity;
            ActivationAcknowledged = activationAcknowledged;
            OriginalHost = originalHost;
            Cut = cut;
        }
        public ExecutionBinding Execution { get; }
        public string ExpectedTerminalIdentity { get; }
        public bool ActivationAcknowledged { get; }
        public ProcessRef OriginalHost { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class SettlementAnswer
    {
        public SettlementAnswer(
            SettlementStatus status,
            SettlementBasis basis,
            ImmutableArray<SettlementBlocker> blockers)
        {
            Status = status;
            Basis = basis;
            Blockers = blockers;
        }
        public SettlementStatus Status { get; }
        public SettlementBasis Basis { get; }
        public ImmutableArray<SettlementBlocker> Blockers { get; }
    }

    public sealed class ReconcileRequest
    {
        public ReconcileRequest(
            ExecutionBinding binding,
            ParticipantIdentity activatedHost,
            MonotonicCut cut)
        {
            Binding = binding;
            ActivatedHost = activatedHost;
            Cut = cut;
        }
        public ExecutionBinding Binding { get; }
        //◆ Invariant:    ActivatedHost is the host of the activation Record discovered for this binding on this
        //◆               pass, or null when the caller discovered none. It tells one physical execution from a later
        //◆               one activated under the same invocation label.
        public ParticipantIdentity ActivatedHost { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class ReconcileAnswer
    {
        public ReconcileAnswer(
            ReconcileStatus status,
            ImmutableArray<ReconcilePending> pending,
            bool nativeCustodyOwed,
            string reason)
        {
            Status = status;
            Pending = pending;
            NativeCustodyOwed = nativeCustodyOwed;
            Reason = reason;
        }
        public ReconcileStatus Status { get; }
        public ImmutableArray<ReconcilePending> Pending { get; }
        public bool NativeCustodyOwed { get; }
        public string Reason { get; }
    }

    //◆ Invariant:    Kick carries no caller cut. Admission stamps its own configured launch budget.
    public sealed class KickRequest
    {
        public KickRequest(
            ExecutionBinding binding,
            TimeSpan? workerIdleBound)
        {
            Binding = binding;
            WorkerIdleBound = workerIdleBound;
        }
        public ExecutionBinding Binding { get; }
        //◆ Invariant:    Null IDLE_MS selects the worker default; zero requests one census. A running worker keeps its
        //◆               frozen bound.
        public TimeSpan? WorkerIdleBound { get; }
    }

    public sealed class KickAnswer
    {
        public KickAnswer(
            KickStatus status)
        {
            Status = status;
        }
        public KickStatus Status { get; }
    }

    public sealed class KickRetireAnswer
    {
        public KickRetireAnswer(
            KickRetireStatus status,
            ObservedEffect launch,
            ParticipantIdentity worker)
        {
            Status = status;
            Launch = launch;
            Worker = worker;
        }
        public KickRetireStatus Status { get; }
        public ObservedEffect Launch { get; }
        public ParticipantIdentity Worker { get; }
    }

    public sealed class RunDispatchRequest
    {
        public RunDispatchRequest(
            ExecutionBinding kicked,
            MonotonicCut cut)
        {
            Kicked = kicked;
            Cut = cut;
        }
        public ExecutionBinding Kicked { get; }
        public MonotonicCut Cut { get; }
    }

    public sealed class DispatchSummary
    {
        public DispatchSummary(
            DispatchStanding standing,
            int visited,
            int settled,
            int pending,
            bool traversalComplete,
            bool partial,
            bool nativeCustodyOwed)
        {
            Standing = standing;
            Visited = visited;
            Settled = settled;
            Pending = pending;
            TraversalComplete = traversalComplete;
            Partial = partial;
            NativeCustodyOwed = nativeCustodyOwed;
        }
        public DispatchStanding Standing { get; }
        public int Visited { get; }
        public int Settled { get; }
        public int Pending { get; }
        public bool TraversalComplete { get; }
        public bool Partial { get; }
        public bool NativeCustodyOwed { get; }
    }
}
