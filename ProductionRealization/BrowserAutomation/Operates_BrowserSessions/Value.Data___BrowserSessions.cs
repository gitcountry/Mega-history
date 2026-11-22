//◆ Scope: Carry browser launch terms, exact session identity and lifecycle answers.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public sealed class BrowserLaunchTerms
    {
        public BrowserLaunchTerms(string browserImage, string profileRoot, int viewportWidth, int viewportHeight)
            : this(browserImage, profileRoot, viewportWidth, viewportHeight, null) { }
        public BrowserLaunchTerms(string browserImage, string profileRoot, int viewportWidth, int viewportHeight, string responseProfilesDirectory) { BrowserImage = browserImage; ProfileRoot = profileRoot; ViewportWidth = viewportWidth; ViewportHeight = viewportHeight; ResponseProfilesDirectory = responseProfilesDirectory; }
        public string BrowserImage { get; }
        public string ProfileRoot { get; }
        public string ResponseProfilesDirectory { get; }
        public int ViewportWidth { get; }
        public int ViewportHeight { get; }
    }

    //◆ Invariant:    Assign the unique SessionId and increasing occurrence at establishment start, so
    //◆               pre-authentication frames already carry their own session.
    public sealed class SessionRef
    {
        public SessionRef(string executionId, string sessionId, int occurrence) { ExecutionId = executionId; SessionId = sessionId; Occurrence = occurrence; }
        public string ExecutionId { get; }
        public string SessionId { get; }
        public int Occurrence { get; }
    }

    public sealed class EstablishSessionRequest
    {
        public EstablishSessionRequest(ExecutionBinding binding, OwnedScope scope, string startLocation, EffectAttempt attempt, MonotonicCut cut)
            : this(binding, scope, startLocation, attempt, cut, null) { }
        public EstablishSessionRequest(ExecutionBinding binding, OwnedScope scope, string startLocation, EffectAttempt attempt, MonotonicCut cut, string responseProfileName) { Binding = binding; Scope = scope; StartLocation = startLocation; Attempt = attempt; Cut = cut; ResponseProfileName = responseProfileName; }
        public ExecutionBinding Binding { get; }
        public OwnedScope Scope { get; }
        public string StartLocation { get; }
        public string ResponseProfileName { get; }
        public EffectAttempt Attempt { get; }
        public MonotonicCut Cut { get; }
    }

    //◆ Invariant:    Closing reading is elapsed-first. Expired or Cancelled means no provider work was admitted. Late
    //◆               Done stays Failed with completion observed. Unreadable time leaves Unknown; nonfresh issuance
    //◆               stays NotStarted without dispatch or replay.
    public enum SessionStatus { Established, Failed, Refused, Expired, Cancelled, Unknown, NotStarted }
    public enum BrowserRefusal { None, Invalid, Foreign, ActiveSessionExists, SessionClosed, NoPermission, UnsupportedProperty, OperationOwed }

    public sealed class SessionAnswer
    {
        public SessionAnswer(SessionStatus status, SessionRef session, ImmutableArray<ProcessRef> members, string providerCode, ObservationTime started, bool deliveryObserved, bool completionObserved, ObservationTime observed, BrowserRefusal refusal, IssueStatus? issueAnswer, EffectIssuance issued, long endedByLoss)
            : this(status, session, members, providerCode, started, deliveryObserved, completionObserved, observed, refusal, issueAnswer, issued, endedByLoss, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected) { }
        public SessionAnswer(SessionStatus status, SessionRef session, ImmutableArray<ProcessRef> members, string providerCode, ObservationTime started, bool deliveryObserved, bool completionObserved, ObservationTime observed, BrowserRefusal refusal, IssueStatus? issueAnswer, EffectIssuance issued, long endedByLoss, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection diagnosticsCollection, bool budgetExpired = false)
            : this(status, session, members, providerCode, started, deliveryObserved, completionObserved, observed, refusal, issueAnswer, issued, endedByLoss, diagnostics, diagnosticsCollection, budgetExpired, ImmutableArray<CommandDetail>.Empty) { }
        public SessionAnswer(SessionStatus status, SessionRef session, ImmutableArray<ProcessRef> members, string providerCode, ObservationTime started, bool deliveryObserved, bool completionObserved, ObservationTime observed, BrowserRefusal refusal, IssueStatus? issueAnswer, EffectIssuance issued, long endedByLoss, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection diagnosticsCollection, bool budgetExpired, ImmutableArray<CommandDetail> details)
        { Status = status; Session = session; Members = members; ProviderCode = providerCode; Started = started; DeliveryObserved = deliveryObserved; CompletionObserved = completionObserved; Observed = observed; Refusal = refusal; IssueAnswer = issueAnswer; Issued = issued; EndedByLoss = endedByLoss; Diagnostics = diagnostics; DiagnosticsCollection = diagnosticsCollection; BudgetExpired = budgetExpired; Details = details.IsDefault ? ImmutableArray<CommandDetail>.Empty : details; }
        public ImmutableArray<CommandDetail> Details { get; }
        //◆ Invariant:    HTTP collection and carried idle window context are independent of establishment success.
        public ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        public DiagnosticsCollection DiagnosticsCollection { get; }
        public SessionStatus Status { get; }
        public bool BudgetExpired { get; }
        public SessionRef Session { get; }
        //◆ BoundInference:
        //◆   From:       Members
        //◆   Warrants:   Exact identities established by this attempt on any status.
        //◆   LeavesOpen: Whether another process exists.
        public ImmutableArray<ProcessRef> Members { get; }
        public string ProviderCode { get; }
        //◆ Invariant:    Started follows FreshIssued and precedes provider work. It has EffectFacts.Started’s meaning,
        //◆               even for a slow or failed attempt.
        public ObservationTime Started { get; }
        //◆ BoundInference:
        //◆   From:       DeliveryObserved
        //◆   Warrants:   Provider positively confirmed page open or navigation delivery. SessionRef, Members, issuance,
        //◆               Started and the fact of a provider call alone establish no delivery.
        public bool DeliveryObserved { get; }
        //◆ Invariant:    CompletionObserved applies EffectFacts’ settled provider answer to the final Open/Navigate
        //◆               call.
        public bool CompletionObserved { get; }
        public ObservationTime Observed { get; }
        public BrowserRefusal Refusal { get; }
        public IssueStatus? IssueAnswer { get; }
        public EffectIssuance Issued { get; }
        //◆ Invariant:    EndedByLoss applies EffectFacts’ own-call rule to Open’s Closed answer and Navigate.
        public long EndedByLoss { get; }
    }

    public sealed class EndSessionRequest
    {
        //◆ Invariant:    AuthoredTarget is the exact unnormalized issuance snapshot. Null is invalid. Session, not a
        //◆               selector or provider action, identifies what closes.
        public EndSessionRequest(SessionRef session, string authoredTarget, EffectAttempt attempt, MonotonicCut cut) { Session = session; AuthoredTarget = authoredTarget; Attempt = attempt; Cut = cut; }
        public SessionRef Session { get; }
        public string AuthoredTarget { get; }
        public EffectAttempt Attempt { get; }
        public MonotonicCut Cut { get; }
    }

    //◆ Invariant:    Use SessionStatus elapsed-first standing for end. Late close remains Failed with completion
    //◆               observed; nonfresh issuance performs nothing.
    public enum SessionEndStatus { Ended, Failed, Unknown, Refused, Expired, Cancelled, NotStarted }

    public sealed class SessionEndAnswer
    {
        public SessionEndAnswer(SessionEndStatus status, string providerCode, ObservationTime started, bool deliveryObserved, bool completionObserved, ObservationTime observed, BrowserRefusal refusal, IssueStatus? issueAnswer, EffectIssuance issued, long endedByLoss)
            : this(status, providerCode, started, deliveryObserved, completionObserved, observed, refusal, issueAnswer, issued, endedByLoss, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected) { }
        public SessionEndAnswer(SessionEndStatus status, string providerCode, ObservationTime started, bool deliveryObserved, bool completionObserved, ObservationTime observed, BrowserRefusal refusal, IssueStatus? issueAnswer, EffectIssuance issued, long endedByLoss, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection diagnosticsCollection, bool budgetExpired = false)
        { Status = status; ProviderCode = providerCode; Started = started; DeliveryObserved = deliveryObserved; CompletionObserved = completionObserved; Observed = observed; Refusal = refusal; IssueAnswer = issueAnswer; Issued = issued; EndedByLoss = endedByLoss; Diagnostics = diagnostics; DiagnosticsCollection = diagnosticsCollection; BudgetExpired = budgetExpired; }
        public ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        public DiagnosticsCollection DiagnosticsCollection { get; }
        public SessionEndStatus Status { get; }
        public bool BudgetExpired { get; }
        public string ProviderCode { get; }
        public ObservationTime Started { get; }
        //◆ Invariant:    Only the provider’s confirmation establishes delivered close.
        public bool DeliveryObserved { get; }
        public bool CompletionObserved { get; }
        public ObservationTime Observed { get; }
        public BrowserRefusal Refusal { get; }
        public IssueStatus? IssueAnswer { get; }
        public EffectIssuance Issued { get; }
        //◆ Invariant:    Apply EffectFacts.EndedByLoss to this end’s own provider calls. Mega’s own closure never
        //◆               supplies a loss.
        public long EndedByLoss { get; }
    }

    public sealed class ReadBoundaryRequest
    {
        public ReadBoundaryRequest(ExecutionBinding binding, long afterSequence, MonotonicCut cut) { Binding = binding; AfterSequence = afterSequence; Cut = cut; }
        public ExecutionBinding Binding { get; }
        public long AfterSequence { get; }
        public MonotonicCut Cut { get; }
    }

    //◆ BoundInference:
    //◆   From:       PageClosed
    //◆   Warrants:   A reported close or crash in that exact session. Suppress only provider-confirmed own Close
    //◆               completion. Concurrent Close or Retire alone cannot establish cause.
    public enum BrowserLossKind { ControlDisconnected, MemberExited, PageClosed }

    public enum ClosureScope { None, Session, Execution }

    //◆ Invariant:    Received is finding time; SourceTime preserves the actual exit occurrence and uncertainty from
    //◆               ProcessStanding. Closure scope, target and begin time describe what was closing, never cause or
    //◆               expectedness. Keep the exact session even after its authored end.
    public sealed class BrowserLoss
    {
        public BrowserLoss(long sequence, BrowserLossKind kind, SessionRef session, ProcessRef participant, ObservationTime received, ObservationTime sourceTime, ClosureScope closureScope, SessionRef closureTarget, ObservationTime closureBegan)
        { Sequence = sequence; Kind = kind; Session = session; Participant = participant; Received = received; SourceTime = sourceTime; ClosureScope = closureScope; ClosureTarget = closureTarget; ClosureBegan = closureBegan; }
        public ClosureScope ClosureScope { get; }
        public SessionRef ClosureTarget { get; }
        public ObservationTime ClosureBegan { get; }
        //◆ Invariant:    Sequences start at one. Zero means no loss or read from start, depending on the member.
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
        public RetireBrowserRequest(ExecutionBinding binding, OwnedScope scope, MonotonicCut cut, bool releaseEligibilityEndsWait = false)
        { Binding = binding; Scope = scope; Cut = cut; ReleaseEligibilityEndsWait = releaseEligibilityEndsWait; }
        public ExecutionBinding Binding { get; }
        public OwnedScope Scope { get; }
        public MonotonicCut Cut { get; }
        //◆ Invariant:    Only an ending caller sets it. It may end that caller's wait Owed at ReleaseEligible. Default
        //◆               off keeps the wait for an actual join, the first requested attempt or the cut.
        public bool ReleaseEligibilityEndsWait { get; }
    }

    public enum BrowserRetireStatus { Retired, Owed, Expired, Cancelled }

    public sealed class BrowserRetireAnswer
    {
        public BrowserRetireAnswer(BrowserRetireStatus status, ImmutableArray<ProcessRef> stillOwned, int pageUsesActing, int outstandingOperations, BrowserRetirementObservation currentPrerequisite, BrowserRetirementFaultObservation lastFault)
            : this(status, stillOwned, pageUsesActing, outstandingOperations, default(ImmutableArray<BrowserProfileCleanup>), currentPrerequisite, lastFault) { }
        public BrowserRetireAnswer(BrowserRetireStatus status, ImmutableArray<ProcessRef> stillOwned, int pageUsesActing, int outstandingOperations, ImmutableArray<BrowserProfileCleanup> profiles, BrowserRetirementObservation currentPrerequisite, BrowserRetirementFaultObservation lastFault, bool releaseEligible = false)
        { Status = status; StillOwned = stillOwned; PageUsesActing = pageUsesActing; OutstandingOperations = outstandingOperations; Profiles = profiles; CurrentPrerequisite = currentPrerequisite; LastFault = lastFault; ReleaseEligible = releaseEligible; }
        public BrowserRetireStatus Status { get; }
        public ImmutableArray<ProcessRef> StillOwned { get; }
        public int PageUsesActing { get; }
        //◆ Invariant:    Operation count includes setup, use, callback delivery and cleanup, independent of page-use
        //◆               and process counts.
        public int OutstandingOperations { get; }
        //◆ BoundInference:
        //◆   From:       Profiles
        //◆   Warrants:   Default is unknown; present empty means no leaf was created. Retired carries settled attempts
        //◆               and actual join; Retained is passive residue. The answer omits private paths, profile contents
        //◆               and exception text.
        //◆   LeavesOpen: Whether a retained leaf is absent.
        public ImmutableArray<BrowserProfileCleanup> Profiles { get; }
        public BrowserRetirementObservation CurrentPrerequisite { get; }
        public BrowserRetirementFaultObservation LastFault { get; }
        //◆ BoundInference:
        //◆   From:       ReleaseEligible on Owed
        //◆   Warrants:   One activity pass saw the provider done and quiet with the exact driver's exit, operations
        //◆               retired, no page use, a quiet retirement clock, a contained launch, and an accepted stop of
        //◆               the scope's exact Job that holds every remaining owned resource.
        //◆   LeavesOpen: Chrome exit, Job emptiness, pin and Job release, profile removal and the activity join.
        //◆ Invariant:    Retired, Expired and Cancelled carry false.
        public bool ReleaseEligible { get; }
    }
}
