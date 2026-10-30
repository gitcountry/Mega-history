// ◆ Launch terms, session identity and session answers.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public sealed class BrowserLaunchTerms
    {
        public BrowserLaunchTerms(string browserImage, string profileRoot, int viewportWidth, int viewportHeight) { BrowserImage = browserImage; ProfileRoot = profileRoot; ViewportWidth = viewportWidth; ViewportHeight = viewportHeight; }
        public string BrowserImage { get; }
        public string ProfileRoot { get; }
        public int ViewportWidth { get; }
        public int ViewportHeight { get; }
    }

    // [Constraint] SessionId is assigned at establishment, unique within the execution and never reused; Occurrence is
    //   its ordinal (1 for the first session established, then 2, ...). Frames offered while the session is being
    //   established already carry it, so a pre-authentication frame is linked to the session it came from before any
    //   answer exists.
    public sealed class SessionRef
    {
        public SessionRef(string executionId, string sessionId, int occurrence) { ExecutionId = executionId; SessionId = sessionId; Occurrence = occurrence; }
        public string ExecutionId { get; }
        public string SessionId { get; }
        public int Occurrence { get; }
    }

    public sealed class EstablishSessionRequest
    {
        // [Constraint] Launch terms come from BrowserSessionsOptions; the start location is the authored line's target.
        public EstablishSessionRequest(ExecutionBinding binding, OwnedScope scope, string startLocation, EffectAttempt attempt, MonotonicCut cut) { Binding = binding; Scope = scope; StartLocation = startLocation; Attempt = attempt; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public OwnedScope Scope { get; }
        public string StartLocation { get; }
        public EffectAttempt Attempt { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] decided elapsed first from the answer's closing reading (Observed), with before/after-provider
    //   meaning. Expired and Cancelled: its own cut lapsed, or the caller withdrew, before any provider work was
    //   admitted. Established: concluded success within the cut. Failed: a concluded failure after provider work was
    //   admitted, the cut lapsing included (a late Done is Failed with CompletionObserved true, a lapse with the
    //   final call unsettled Failed with false). Unknown: the objective conclusion is unestablished, whether or not a
    //   start was observed: withdrawn before the lapse, lost, left unknown, or a start or closing reading failed; no
    //   success, loss or expiry is invented from an unreadable time. NotStarted: the record's issuance answer was not
    //   FreshIssued (Issuance keeps the exact reason); nothing was performed, no provider call was made and no
    //   existing attempt is called again. Refused: Refusal says why; nothing was performed.
    public enum SessionStatus { Established, Failed, Refused, Expired, Cancelled, Unknown, NotStarted }
    // [Constraint] Attached or Degraded by the screencast Subscribe outcome; NotConfigured: no frame configuration was
    //   active for this execution, so no Subscribe ran (not a failure, not a success).
    public enum CaptureAttachment { Attached, Degraded, NotConfigured }
    public enum BrowserRefusal { None, Invalid, Foreign, ActiveSessionExists, SessionClosed, NoPermission, UnsupportedProperty, OperationOwed }

    public sealed class SessionAnswer
    {
        public SessionAnswer(SessionStatus status, SessionRef session, ImmutableArray<ProcessRef> members, CaptureAttachment capture, string providerCode, ObservationTime started, bool deliveryObserved, bool completionObserved, ObservationTime observed, BrowserRefusal refusal, IssueStatus? issuance, EffectIssuance issued, long endedByLoss)
            : this(status, session, members, capture, providerCode, started, deliveryObserved, completionObserved, observed, refusal, issuance, issued, endedByLoss, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected) { }
        public SessionAnswer(SessionStatus status, SessionRef session, ImmutableArray<ProcessRef> members, CaptureAttachment capture, string providerCode, ObservationTime started, bool deliveryObserved, bool completionObserved, ObservationTime observed, BrowserRefusal refusal, IssueStatus? issuance, EffectIssuance issued, long endedByLoss, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection diagnosticsCollection)
        { Status = status; Session = session; Members = members; Capture = capture; ProviderCode = providerCode; Started = started; DeliveryObserved = deliveryObserved; CompletionObserved = completionObserved; Observed = observed; Refusal = refusal; Issuance = issuance; Issued = issued; EndedByLoss = endedByLoss; Diagnostics = diagnostics; DiagnosticsCollection = diagnosticsCollection; }
        // [Constraint] actual returned diagnostics, including marked idle carry; collection describes this operation,
        //   not success, and retains the whole/partial/never-attached definitions.
        public ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        public DiagnosticsCollection DiagnosticsCollection { get; }
        public SessionStatus Status { get; }
        public SessionRef Session { get; }
        // [Constraint] exact members established by this attempt, on any status; not proof that no other process
        //   exists.
        public ImmutableArray<ProcessRef> Members { get; }
        public CaptureAttachment Capture { get; }
        public string ProviderCode { get; }
        // [Constraint] the observed admission of this establishment's provider work: read once right after FreshIssued
        //   and before the provider mutation, so it is neither the line's arrival nor its admission nor the answer;
        //   kept for a slow or failed attempt; null when this invocation observed no start (Expired, Cancelled,
        //   NotStarted, a refusal, a failed start reading), never a certificate that nothing happened. As
        //   EffectFacts.Started otherwise.
        public ObservationTime Started { get; }
        // [Constraint] the provider positively established this establishment's delivery (its page opened, or its
        //   navigation delivered, by the provider's own confirmation), independent of fresh issuance, Started and
        //   CompletionObserved; false without such a confirmation. A SessionRef (assigned before creation) or a Members
        //   list (identities, not navigation) is never a proxy for it, and invoking a provider or its Failed or
        //   Unknown status establishes nothing.
        public bool DeliveryObserved { get; }
        // [Constraint] the establishment's final provider call (Open, then Navigate) returned its own settled answer;
        //   independent of Status, as EffectFacts.CompletionObserved.
        public bool CompletionObserved { get; }
        // [Constraint] the ClockReading.Observed of the one closing reading that decided Status, as EffectFacts.Ended
        //   (null when none was obtained).
        public ObservationTime Observed { get; }
        public BrowserRefusal Refusal { get; }
        public IssueStatus? Issuance { get; }
        public EffectIssuance Issued { get; }
        // [Constraint] as EffectFacts.EndedByLoss, for this establishment's own provider calls: Open included, through
        //   the provider's own Closed answer (the browser it launched closed or its control connection was lost before
        //   Open settled), and Navigate.
        public long EndedByLoss { get; }
    }

    public sealed class EndSessionRequest
    {
        // [Constraint] AuthoredTarget is the ending line's exact authored target, as authored and never normalized
        //   (null is not a target: Refused Invalid); EndSession binds that received snapshot as its OperationBinding
        //   target. It is not a selector and not a provider action: Session alone selects the session that is closed.
        public EndSessionRequest(SessionRef session, string authoredTarget, EffectAttempt attempt, MonotonicCut cut) { Session = session; AuthoredTarget = authoredTarget; Attempt = attempt; Cut = cut; }
        public SessionRef Session { get; }
        public string AuthoredTarget { get; }
        public EffectAttempt Attempt { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] as SessionStatus: Expired and Cancelled only before any provider work was admitted; Ended a
    //   concluded end within the cut; Failed a concluded failure after provider work was admitted, the cut lapsing
    //   included (a late close is Failed with CompletionObserved true); Unknown an unestablished conclusion, whether
    //   or not a start was observed; NotStarted a non-fresh issuance (Issuance keeps the reason), nothing performed.
    public enum SessionEndStatus { Ended, Failed, Unknown, Refused, Expired, Cancelled, NotStarted }

    public sealed class SessionEndAnswer
    {
        public SessionEndAnswer(SessionEndStatus status, string providerCode, ObservationTime started, bool deliveryObserved, bool completionObserved, ObservationTime observed, BrowserRefusal refusal, IssueStatus? issuance, EffectIssuance issued, long endedByLoss)
            : this(status, providerCode, started, deliveryObserved, completionObserved, observed, refusal, issuance, issued, endedByLoss, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected) { }
        public SessionEndAnswer(SessionEndStatus status, string providerCode, ObservationTime started, bool deliveryObserved, bool completionObserved, ObservationTime observed, BrowserRefusal refusal, IssueStatus? issuance, EffectIssuance issued, long endedByLoss, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection diagnosticsCollection)
        { Status = status; ProviderCode = providerCode; Started = started; DeliveryObserved = deliveryObserved; CompletionObserved = completionObserved; Observed = observed; Refusal = refusal; Issuance = issuance; Issued = issued; EndedByLoss = endedByLoss; Diagnostics = diagnostics; DiagnosticsCollection = diagnosticsCollection; }
        // [Constraint] actual returned diagnostics, including marked idle carry; collection describes this operation,
        //   not success, and retains the whole/partial/never-attached definitions.
        public ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        public DiagnosticsCollection DiagnosticsCollection { get; }
        public SessionEndStatus Status { get; }
        // [Constraint] the provider's own code for the end, as SessionAnswer.ProviderCode; null when it gave none.
        public string ProviderCode { get; }
        // [Constraint] the observed admission of this end's provider work, as SessionAnswer.Started.
        public ObservationTime Started { get; }
        // [Constraint] the provider positively confirmed this end's close delivered (its own answer), as
        //   SessionAnswer.DeliveryObserved: never inferred from the call, its status or the session's members.
        public bool DeliveryObserved { get; }
        // [Constraint] the end's final provider call returned its own settled answer, as
        //   SessionAnswer.CompletionObserved.
        public bool CompletionObserved { get; }
        // [Constraint] the ClockReading.Observed of the one closing reading that decided Status, as EffectFacts.Ended
        //   (null when none was obtained).
        public ObservationTime Observed { get; }
        public BrowserRefusal Refusal { get; }
        public IssueStatus? Issuance { get; }
        public EffectIssuance Issued { get; }
        // [Constraint] as EffectFacts.EndedByLoss, for this end's own provider calls; Mega's own closure of the
        //   session is never a loss that ends them.
        public long EndedByLoss { get; }
    }

    public sealed class ReadBoundaryRequest
    {
        public ReadBoundaryRequest(ExecutionBinding binding, long afterSequence, MonotonicCut cut) { Binding = binding; AfterSequence = afterSequence; Cut = cut; }
        public ExecutionBinding Binding { get; }
        // [Constraint] the last loss sequence the caller already read; 0 reads from the first loss.
        public long AfterSequence { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] PageClosed: a closure or crash of the session's page that the provider reported (its page-closed
    //   event, or a call answering PageClosed). It is left out only when the provider positively distinguishes it as
    //   the completion of Mega's own Close of that page (that call's own answer), never because Mega's Close or
    //   Retire was acting at the time: such a closure is reported, with that closure as its context.
    public enum BrowserLossKind { ControlDisconnected, MemberExited, PageClosed }

    public enum ClosureScope { None, Session, Execution }

    // [Constraint] Received: when this box first observed the loss (provider callback receipt or exit observation).
    //   SourceTime: the process exit occurrence from ProcessStanding.SourceTime, with exactly its source availability
    //   and uncertainty; Unavailable otherwise. ProcessStanding.Observed is a finding, never substituted as the exit
    //   occurrence. ClosureBegan/ClosureScope/ClosureTarget: what this box had itself begun closing when it received
    //   the loss (EndSession of one session, or RetireBrowser of the execution), and when it began; None and
    //   Unavailable otherwise. Context only: a loss after closure began is not thereby expected or caused by it, and no
    //   consumer gains or loses outcome authority from this order. Session: the exact session whose member or control
    //   connection the loss concerns, kept also when that session's authored EndSession answered Ended (the record,
    //   not this box, decides from that typed answer whether the stop was expected).
    public sealed class BrowserLoss
    {
        public BrowserLoss(long sequence, BrowserLossKind kind, SessionRef session, ProcessRef participant, ObservationTime received, ObservationTime sourceTime, ClosureScope closureScope, SessionRef closureTarget, ObservationTime closureBegan)
        { Sequence = sequence; Kind = kind; Session = session; Participant = participant; Received = received; SourceTime = sourceTime; ClosureScope = closureScope; ClosureTarget = closureTarget; ClosureBegan = closureBegan; }
        public ClosureScope ClosureScope { get; }
        public SessionRef ClosureTarget { get; }
        public ObservationTime ClosureBegan { get; }
        // [Constraint] positive and increasing in first-observed order, from 1; 0 is never a loss (it is the "none"
        //   of EndedByLoss and the "from the start" of ReadBoundaryRequest.AfterSequence).
        public long Sequence { get; }
        public BrowserLossKind Kind { get; }
        public SessionRef Session { get; }
        public ProcessRef Participant { get; }
        public ObservationTime Received { get; }
        public ObservationTime SourceTime { get; }
    }

    public enum BoundaryReadingStatus { Read, Unavailable, Expired, Cancelled }

    public sealed class BrowserBoundaryReading
    {
        public BrowserBoundaryReading(BoundaryReadingStatus status, ImmutableArray<BrowserLoss> losses, long lastSequence) { Status = status; Losses = losses; LastSequence = lastSequence; }
        public BoundaryReadingStatus Status { get; }
        public ImmutableArray<BrowserLoss> Losses { get; }
        public long LastSequence { get; }
    }

    public sealed class RetireBrowserRequest
    {
        public RetireBrowserRequest(ExecutionBinding binding, OwnedScope scope, MonotonicCut cut) { Binding = binding; Scope = scope; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public OwnedScope Scope { get; }
        public MonotonicCut Cut { get; }
    }

    public enum BrowserRetireStatus { Retired, Owed, Expired, Cancelled }

    public sealed class BrowserRetireAnswer
    {
        public BrowserRetireAnswer(BrowserRetireStatus status, ImmutableArray<ProcessRef> stillOwned, int pageUsesActing, int outstandingOperations, BrowserRetirementObservation currentPrerequisite, BrowserRetirementFaultObservation lastFault)
            : this(status, stillOwned, pageUsesActing, outstandingOperations, default(ImmutableArray<BrowserProfileCleanup>), currentPrerequisite, lastFault) { }
        public BrowserRetireAnswer(BrowserRetireStatus status, ImmutableArray<ProcessRef> stillOwned, int pageUsesActing, int outstandingOperations, ImmutableArray<BrowserProfileCleanup> profiles, BrowserRetirementObservation currentPrerequisite, BrowserRetirementFaultObservation lastFault)
        { Status = status; StillOwned = stillOwned; PageUsesActing = pageUsesActing; OutstandingOperations = outstandingOperations; Profiles = profiles; CurrentPrerequisite = currentPrerequisite; LastFault = lastFault; }
        public BrowserRetireStatus Status { get; }
        public ImmutableArray<ProcessRef> StillOwned { get; }
        public int PageUsesActing { get; }
        // [Constraint] registrations whose setup, provider/token use, cancellation delivery or cleanup still acts.
        //   Independent of actual page-use/process counts; no count alone establishes Retired.
        public int OutstandingOperations { get; }
        // [Constraint] Present per-owned-leaf facts; Empty means no leaf was successfully created, default unknown.
        //   Retired from the real owner includes only settled attempts and the activity's actual join. A Retained
        //   leaf is passive residue, not a running effect or a claim of absence. Public identifiers/reasons are
        //   generated/fixed codes, never locators, profile content or native exception messages.
        public ImmutableArray<BrowserProfileCleanup> Profiles { get; }
        public BrowserRetirementObservation CurrentPrerequisite { get; }
        public BrowserRetirementFaultObservation LastFault { get; }
    }
}
