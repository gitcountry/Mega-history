// ◆ Handoff, reconciliation and dispatch requests and answers.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.TestExecution.Settles_ExecutionObligations
{
    // [Constraint] the shared worker's startup vector and the bound of one launch attempt, stamped once when the
    //   attempt is admitted. The image is the process owner's configured independent image, never chosen here.
    // [Constraint] Vector: the shared-worker process receives exactly four arguments after its executable name, in
    //   order: SharedWorkerMode, then the kicked binding's Root.Identity, ExecutionId and ActivationId, each unchanged
    //   as its own argument (native quoting is the process owner's); nothing follows them. The kick produces exactly
    //   this vector and the shared-worker Entry accepts only it: a missing, extra or empty field, an unknown mode,
    //   untransportable data (NUL) or a root that differs from the Entry's configured root is refused visibly
    //   (diagnostic, exit code 2) before any dispatch, census or reconciliation; there is no census-only fallback, and
    //   the accepted work stays pending for a later activation or explicit recovery.
    public sealed class WorkerLaunchTerms
    {
        public const string SharedWorkerMode = "--mega-shared-worker";

        public WorkerLaunchTerms(TimeSpan launchBudget) { LaunchBudget = launchBudget; }
        public TimeSpan LaunchBudget { get; }
    }

    public sealed class LiveHandoffRequest
    {
        public LiveHandoffRequest(WriterGrant grant, bool temporaryFramesRemoved, MonotonicCut cut) { Grant = grant; TemporaryFramesRemoved = temporaryFramesRemoved; Cut = cut; }
        public WriterGrant Grant { get; }
        // [Constraint] true only when RetireCapture's RetireCaptureAnswer has Status Retired, TemporaryFilesDeferred 0
        //   and TemporaryOperationsActing 0 (its temporary buffer finished with nothing deferred or still acting);
        //   passed to BindHandoff, which otherwise records a TemporaryFrames duty.
        public bool TemporaryFramesRemoved { get; }
        public MonotonicCut Cut { get; }
    }

    public enum LiveHandoffStatus { HandoffBound, Owed, Refused, StaleAuthority, Uncertain, Unavailable, Expired, Cancelled }
    public enum HandoffBlocker { TerminalNotDurable, WritersNotRetired, CleanupNotObserved, DeliveryNotSettled, ProducersNotRetired }

    public sealed class LiveHandoffAnswer
    {
        public LiveHandoffAnswer(LiveHandoffStatus status, Handoff handoff, ImmutableArray<HandoffBlocker> blockers) { Status = status; Handoff = handoff; Blockers = blockers; }
        public LiveHandoffStatus Status { get; }
        public Handoff Handoff { get; }
        public ImmutableArray<HandoffBlocker> Blockers { get; }
    }

    public sealed class SettlementRequest
    {
        public SettlementRequest(ExecutionBinding execution, string expectedTerminalIdentity, bool activationAcknowledged, ProcessRef originalHost, MonotonicCut cut) { Execution = execution; ExpectedTerminalIdentity = expectedTerminalIdentity; ActivationAcknowledged = activationAcknowledged; OriginalHost = originalHost; Cut = cut; }
        // [Constraint] the predecessor's binding. Its activation is expected when ActivationAcknowledged is true or a
        //   terminal was reported; an expected activation whose record cannot be found is Unavailable, never
        //   NeverActivated. With neither expectation, the activation counts as never frozen only when a history read
        //   made after the exact OriginalHost was established unable to write further — observed exited, or observed
        //   NotPresent — finds it definitively Absent (the NeverActivated basis). An inventory an unpinned read
        //   positively finds absent is Owed(HandoffNotBound).
        public ExecutionBinding Execution { get; }
        // [Constraint] a past acknowledgement of this exact predecessor's activation: true only when the fixture
        //   received that predecessor's successful ScriptActivateStatus.Activated, including a correctly translated
        //   successful retry (the runtime answered Activated or Existing). False means unknown, never that it did not
        //   activate. It does not replace any settlement fact: an acknowledged execution whose record is present
        //   settles through its own facts.
        public bool ActivationAcknowledged { get; }
        // [Constraint] the exact runtime host the fixture launched for the predecessor (StartRuntimeAnswer.Host); null
        //   when unknown.
        public ProcessRef OriginalHost { get; }
        // [Constraint] The terminal the runner was told about, when End reported one; empty when the runtime vanished
        //   first.
        public string ExpectedTerminalIdentity { get; }
        public MonotonicCut Cut { get; }
    }

    public enum SettlementStatus { Settled, Owed, Unavailable, Expired, Cancelled }
    // [Constraint] Discharged: the activated execution's live obligation is durably discharged. NeverActivated: no
    //   activation was frozen and none can be: no activation was expected (none acknowledged, no terminal reported),
    //   the exact original host was established unable to write further (observed Exited or NotPresent) and a later
    //   read finds the activation definitively Absent.
    public enum SettlementBasis { None, Discharged, NeverActivated }
    // [Constraint] OriginalHostMayStillWrite states only what is not known: it was not established that the exact
    //   original host can no longer write. It is not a claim that the host is running.
    public enum SettlementBlocker { TerminalNotDurable, TerminalMismatch, WritersNotRetired, CleanupNotObserved, HandoffNotBound, BindingTenureActive, OriginalHostMayStillWrite }

    public sealed class SettlementAnswer
    {
        public SettlementAnswer(SettlementStatus status, SettlementBasis basis, ImmutableArray<SettlementBlocker> blockers) { Status = status; Basis = basis; Blockers = blockers; }
        public SettlementStatus Status { get; }
        public SettlementBasis Basis { get; }
        public ImmutableArray<SettlementBlocker> Blockers { get; }
    }

    public sealed class ReconcileRequest
    {
        public ReconcileRequest(ExecutionBinding binding, MonotonicCut cut) { Binding = binding; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ReconcileStatus { Settled, Pending, Busy, Refused, Unavailable, Expired, Cancelled }
    // [Constraint] CleanupOwed is auxiliary and alone never keeps the shared worker alive. ReleaseOwed observes an
    //   unresolved release or handoff duty, not proof of held memory; it counts as observed duty but alone is not a
    //   keep reason. Other members positively keep retrying product work; actual holdings come from their owner.
    public enum ReconcilePending { JobsPending, SealNotReady, PublishIncomplete, ReleaseOwed, UncertainCommit, CleanupOwed }

    public sealed class ReconcileAnswer
    {
        public ReconcileAnswer(ReconcileStatus status, ImmutableArray<ReconcilePending> pending, PublicationRef publication) { Status = status; Pending = pending; Publication = publication; }
        public ReconcileStatus Status { get; }
        public ImmutableArray<ReconcilePending> Pending { get; }
        public PublicationRef Publication { get; }
    }

    public sealed class KickRequest
    {
        public KickRequest(ExecutionBinding binding) { Binding = binding; }
        public ExecutionBinding Binding { get; }
    }

    public enum KickAnswer { Enqueued, Busy, Closed }

    public enum KickRetireStatus { Retired, Owed }

    // [Constraint] for the entry's log: how many admitted attempts finished, and the last finished attempt's own result
    //   (its disposition and its observed creation, kept apart), or null when none finished. No result is a dispatch or
    //   a settlement: durable readiness and final wait tell what the worker achieved. Owed while the one admitted
    //   attempt is still acting. Nothing here is durable.
    public sealed class KickRetireAnswer
    {
        public KickRetireAnswer(KickRetireStatus status, int finished, IndependentLaunchResult last) { Status = status; Finished = finished; Last = last; }
        public KickRetireStatus Status { get; }
        public int Finished { get; }
        public IndependentLaunchResult Last { get; }
    }

    public sealed class RunDispatchRequest
    {
        // [Constraint] Kicked is the execution named by the kick that launched this worker (decoded from the
        //   WorkerLaunchTerms vector), initially attempted before the census; IWorkDispatch governs this one target's
        //   call-owned retry and clearance. Null only for a directly composed census-only run, never a malformed-vector
        //   fallback.
        public RunDispatchRequest(StorageRoot root, TimeSpan idleBound, TimeSpan waiterBound, TimeSpan reconciliationBudget, ExecutionBinding kicked) { Root = root; IdleBound = idleBound; WaiterBound = waiterBound; ReconciliationBudget = reconciliationBudget; Kicked = kicked; }
        public StorageRoot Root { get; }
        public ExecutionBinding Kicked { get; }
        // [Constraint] how long a clean worker waits before its final census; zero or more (a negative bound is
        //   refused).
        public TimeSpan IdleBound { get; }
        // [Constraint] one slice of polling for Run while holding Waiter; positive and finite (zero, negative or
        //   unbounded is refused, so the Waiter course can never retake without a wait).
        public TimeSpan WaiterBound { get; }
        // [Constraint] the required positive finite budget of one reconciliation attempt, from the shared-worker
        //   Entry's typed deployment configuration (no default). One cut is stamped from it at each attempt's start and
        //   passed unchanged through that whole attempt; a later attempt gets its own. An attempt that ends Expired,
        //   Cancelled or Unfinished fails, completes, gaps or drops nothing: its work stays owed.
        public TimeSpan ReconciliationBudget { get; }
    }

    public enum DispatchExit { Idle, WaiterAlreadyPresent, WaiterBoundElapsed, Cancelled, Unavailable }

    public sealed class DispatchSummary
    {
        public DispatchSummary(DispatchExit exit, long? reconciled, long? lastSweepPending) { Exit = exit; Reconciled = reconciled; LastSweepPending = lastSweepPending; }
        public DispatchExit Exit { get; }
        // [Constraint] cumulative actual reconciliation attempts in this call, including null or thrown replies;
        //   null once the checked long count overflows. Never a backlog or settlement count.
        public long? Reconciled { get; }
        // [Constraint] observed remaining-duty bindings from the latest complete monotone catalog sweep and service
        //   of all held routes, each once; refused/failed product work and genuinely retained routes count, auxiliary
        //   cleanup alone does not. Unknown before a sweep completes, while discovery is incomplete or after overflow.
        //   This observation over time is neither an atomic backlog nor a proof that durable work is settled.
        public long? LastSweepPending { get; }
    }
}
