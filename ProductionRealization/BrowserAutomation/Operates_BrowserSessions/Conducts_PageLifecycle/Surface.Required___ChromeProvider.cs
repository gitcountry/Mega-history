//◆ Operate a browser through the exact provider-issued page capability.
//◆ Best-known arts: capability security; native resource ownership.
//◇ Minimal sufficiency: the provider owns no record policy or authority to replay effects.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal interface IChromeProvider
    {
        //◆ Launches or connects within the owned scope and opens one blank page, so capture can attach
        //◆  before the authored start location loads (REQ-030). The page capability is returned through `page` only
        //◆  when the status is Done; SDK objects stay inside the Mechanism. Members are only exact identities this
        //◆  attempt established through owned launch/registration, including those known before Failed/Unknown/Expired;
        //◆  never infer no other process from an empty or partial list. Each expected start comes from the actual
        //◆  creation/pinned-handle route, not a PID re-query. Partial/late setup stays this provider's work, cannot
        //◆  publish a page after retirement, and is joined by Retire.
        //◆ diagnostics is a nonnull observation of this returned Open span: explicit NotCollected only
        //◆  when registration was never reached, Interrupted after late/partial page attachment. A snapshot never
        //◆  certifies an unreturned native tail. Missing observation means an incomplete answer, not never-attached.
        ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode, out ProviderDiagnostics diagnostics);
        //◆ first call closes Open admission; request stop/cleanup of every admitted Open and subscription
        //◆  even if none returned a page. Done only when all setup, SDK objects, callbacks and disposal actually
        //◆  joined; otherwise unfinished work stays owned and visible. Each retry uses its own cut and never publishes
        //◆  late setup.
        //◆ Answering Done also closes admission of this provider's EVIDENCE callbacks — the screencast frame,
        //◆  the response, the console/page-error retention, the context closure and the page closure/crash — so a
        //◆  delegate captured earlier and arriving late is refused before it counts or publishes anything. A
        //◆  callback already admitted is still joined by that same answer, and the terminal boundary is exactly
        //◆  this: no further evidence is admitted, NOT that no callback ever runs afterwards. The first-control-loss
        //◆  observation stays admissible after it, because this provider's own close detaches that handler before
        //◆  calling it, so a late arrival may be a genuine loss; it is monotone and loss-only, launching no
        //◆  evidence, effect, resource or task, and its own-close exclusion remains positively attributed only.
        //◆ retiredScope and retired relay the caller's own just-returned owned-process retirement answer for
        //◆  the scope this provider was opened in. Both are null when the caller has no such answer to relay: the
        //◆  first stop fan-out, which runs before any scope retirement, and every direct use that retires nothing.
        //◆  They are evidence about the exact registered driver's exit and about nothing else. They never stand in
        //◆  for, shorten or skip this provider's own SDK disposal, callback and profile joins, which Done still
        //◆  requires in full and separately.
        //◆ That driver duty has three evidence routes, of equal strength and no others, each an observed
        //◆  exit of that one exact process. For a driver an owner adopted: this provider released its own pin on
        //◆  it, which that pin's owner returns only after observing that exact process exit; or the caller relayed
        //◆  Retired with an established empty StillOwned for the exact scope, matched on kind and identity, that
        //◆  this provider's driver was successfully registered into, which by that box's own contract establishes
        //◆  the same observed exit by the owner that still held its handle. For a driver this provider's own
        //◆  purpose-authentication identified but no owner adopted: this provider observed that exact process
        //◆  object signal through the wait-and-query pin it had taken for the announced identifier before it
        //◆  issued its challenge. None of the three is weaker than the others and none is a status relaxation.
        //◆ An identity its authentication never established is not in that population at all: such a driver
        //◆  leaves Done unreachable and is reported owed, however its start ended.
        //◆ A different scope, Owed with any list, an unestablished (default) list, a non-empty list, NoPin,
        //◆  NotPresent, a disconnect and a returned Dispose are none of them that fact, alone or together. An
        //◆  established observation is latched, so a later retry never turns it back into an unknown one.
        ProviderCloseOutcome Retire(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation);

        //◆ Non-blocking: the console and page-error callbacks this provider retained after afterSequence,
        //◆  in its own first-observed order across every page it owns, each with the session that produced it and
        //◆  the receipt reading taken for it. The sequence is stamped under this provider's one gate, so two pages
        //◆  cannot interleave into the same number, and it is the event's only identity.
        //◆ Presenting afterSequence acknowledges everything at or below it: only that releases retention and
        //◆  the console budget. A read alone releases nothing, and no operation boundary releases anything, so an
        //◆  unacknowledged event cannot be dropped by a new command. The answer always carries its collection
        //◆  standing, acting-callback count and drop accounting, because an empty list is not a coverage claim.
        //◆  Retirement clears none of it.
        SessionDiagnosticsReading ReadSessionDiagnostics(long afterSequence);

        //◆ Nonblocking reading of this provider's owned leaves, including failed/late setup. No path
        //◆  escapes. Successful exclusive creation alone grants ownership; refused existing candidates never do.
        ImmutableArray<BrowserProfileCleanup> ReadProfiles();
        //◆ Called only by the retirement activity after provider, B1 scope, operations and page uses
        //◆  actually joined with membership None/Contained. Synchronous filesystem work stays on that activity,
        //◆  separate from SDK/callback accounting. Each owned leaf is attempted once. Retained means returned
        //◆  refusal/partial/unknown result with no active disk tail, never absence. Refuse observed reparse storage;
        //◆  like TemporaryFrames, a check/native-call directory swap is a protected-storage platform limit.
        ImmutableArray<BrowserProfileCleanup> RemoveOwnedProfiles();

        //◆ Non-blocking: the first control-connection loss of the browser this provider launched or
        //◆  connected, with its receipt time, recorded by the Mechanism's callback from the start of Open, so a loss
        //◆  before or without a page is kept. The page shares that one connection. Only a disconnect the provider
        //◆  positively attributes to its own disconnect request is not a loss; any other or unattributable disconnect
        //◆  is kept, including one arriving while Retire acts.
        ProviderDisconnect ReadDisconnect();

        //◆ Non-blocking: how the browser launches this provider submitted are contained (containment
        //◆  course (a)). It answers over launches only: Contained when every launch it submitted asked B1 for the
        //◆  scope's own OwnedJob, Partial when any launch did not, and a known root's exit never upgrades Partial.
        //◆ It is not an answer about every process the provider caused to exist. The SDK driver is a caused
        //◆  process and not a launch, and its duty is ProviderCloseOutcome.Done's exact authenticated-driver exit.
        //◆  Retirement requires both answers; neither alone is the whole-browser end.
        BrowserLaunchContainment ReadBrowserLaunchContainment();
    }

    //◆ None: no browser launch was ever submitted. Contained: every launch was submitted with
    //◆  ProcessContainment.OwnedJob, so whatever that launch created, root and every descendant, is inside the
    //◆  scope's one B1-owned, no-breakaway Job before it runs (or was never created); B1's Retire answering Retired
    //◆  for the scope then establishes that all of it ended and was released, under the supported launch profile
    //◆  (limit at the Protocol's coverage specification). Partial: some launch is not so contained, which makes
    //◆  RetireBrowser answer Owed whatever the known members' exits, so the whole-browser promise is never weakened
    //◆  to the known root.
    //◆ This is a birth-time property of a launch and nothing else: a later registration or an observed exit
    //◆  never makes a process contained-from-birth, and Contained never means registered.
    //◆ Scope, deliberately narrowed (ROOT-PLAYWRIGHT-RETIREMENT-CONTRACT01): this value no longer vetoes
    //◆  every possible caused process. Two named populations are supported instead, the launched Chrome tree here
    //◆  and one purpose-authenticated SDK driver in ProviderCloseOutcome.Done, and no coverage of arbitrary future
    //◆  SDK descendants is claimed. A new process-producing route prices and proves its own custody first.
    //◇ For the only current implementor every launch is submitted with OwnedJob, so it answers None or
    //◇  Contained and Partial is unreachable through it; the value is kept because a provider that submits an
    //◇  uncontained launch must have somewhere truthful to say so.
    //◇ The driver's weight therefore does not sit on this value. In BrowserRetirement it sits entirely on
    //◇  the Provider.Done prerequisite, which is where a reader must look for it.
    internal enum BrowserLaunchContainment { None, Contained, Partial }

    //◆ One open page. Each call returns only after the provider call has settled or reports
    //◆  CompletionUnknown; Close reports callbacks still running rather than assuming they stopped. Unsubscribe, Close
    //◆  and IChromeProvider.Retire request their stop first, whatever the cut or token; those bound only the wait.
    internal interface IProviderPage
    {
        //◆ One pinned locator grammar resolves every acting target and every read target, over the authored
        //◆  text unchanged. An acting target is counted before anything is dispatched: zero is waited for inside
        //◆  this call's own cut and answers Expired there (never absence); two or more is Failed with nothing
        //◆  dispatched; exactly one allows one strict act, dispatched once and never replayed. A count pins no
        //◆  DOM, so a fault after dispatch stays unknown and is never read as "no effect".
        //◆ ReplaceText is the one intent whose act is a course rather than a single dispatch: after that same
        //◆  one resolution it clicks, selects all, deletes and types, in that order and each once, rechecking
        //◆  loss, the original cut and the token and recomputing the remaining budget before every later step and
        //◆  stopping at the first that does not complete. EnterText is unchanged and still types into the target
        //◆  as it is. DeliveryObserved then reports whether ANY step of that course positively completed, the
        //◆  same meaning it already has for a completed ActivateTarget on the identical click: each step is a
        //◆  real interaction the page may react to. A course whose first step lapsed or was withdrawn observed
        //◆  nothing and says so beside its unsettled status, which is never an affirmative no-effect.
        ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation);
        //◆ Observe only the received typed selection. Expected values and comparison remain with B.
        //◆  Visibility is one Observed cell "visibility" with actual "true"/"false"; absent and unknown are distinct.
        //◆  An Attribute selection names its own attribute and refuses an absent name. Its answer is one cell
        //◆  under that attribute's name: Observed with the attribute's exact text, or Absent with no text when the
        //◆  element is there and does not set it. A missing element carries no cell at all, so a not-set attribute
        //◆  and an element that is not there are never one answer.
        //◆  A ChildElementCount selection answers one Observed cell "childElementCount" holding the target's own
        //◆  immediate element children as invariant decimal text: no text node and no deeper descendant is counted,
        //◆  and an element with none observes "0" rather than an absence.
        //◆  A SelectorMatchCount selection answers one Observed cell "selectorMatchCount" holding how many
        //◆  elements the authored target itself matched, as invariant nonnegative decimal text. It is answered
        //◆  from the same one evaluation before any single-element rule, so zero matches observes "0" rather
        //◆  than a missing target and several matches observes that number rather than a refused ambiguity;
        //◆  hidden matches are counted and no visibility or control state enters it. An evaluation that could
        //◆  not be run stays unknown and never answers zero.
        //◆  A TextProbeFull or TextProbePartial selection names both probe sides and refuses an absent one. It
        //◆  answers one Observed cell, "selfOrChildValueOrTextFull" or "selfOrChildValueOrTextPartial", holding
        //◆  "true" or "false": whether any node of the target's descendant-or-self carries ProbeValue as its
        //◆  normalized @value or ProbeText as its normalized text, by equality or by containment. "false" is
        //◆  established only by an evaluation that completed; a missing target carries no cell, a duplicate is
        //◆  refused and an engine that could not evaluate the predicate is unknown. No matched node, no candidate
        //◆  text and no count is reported, so the one cell is the whole answer.
        ProviderObservation Observe(BrowserReadSelection selection, string authoredTarget, MonotonicCut cut, CancellationToken cancellation);
        //◆ BeginSubscription must succeed before callback registration begins. Keep that reservation
        //◆  through partial registration, every callback and disposal; EndSubscription only after all actually joined,
        //◆  including a callback suspended before entering ingress. Refused reservation registers nothing.
        //◆  Unsubscribe/Close/Retire drive all of this even when Subscribe failed or never returned a usable page.
        //◆  Frames enter the ingress the composition gave the provider; each carries `session` (and its execution id),
        //◆  assigned before Open.
        //◆ An ask that names a session and is not confirmed Done ATTEMPTS exactly one provider Degradation,
        //◆  of unknown count with no established loss extent or receipt: the session's capture is unestablished,
        //◆  which no frame or count can state, and no caller payload carries it. Reservation taken or not: a cut
        //◆  that lapsed first, a refused ingress reservation and a cast that never started all leave capture
        //◆  unestablished. Only two asks attempt nothing, because nothing of this session's capture failed in
        //◆  them: one refused because another ask already holds or is taking the reservation, and one refused by
        //◆  a retired provider, whose own retirement answer is then the terminal evidence.
        //◆ The attempt is best effort under the ingress's own admission order, and its answer is not read: an
        //◆  accepted report conveys only that unknown count and extent, never that it was durably recorded. A
        //◆  sealed queue refuses it and keeps its already final summaries; a never-bound or not-yet-activated
        //◆  queue answers NotStarted, having no configured capture to disclose. Each is left as that uncertainty
        //◆  rather than retried, re-reported or written anywhere else.
        ScreencastOutcome Subscribe(FrameBounds bounds, SessionRef session, MonotonicCut cut, CancellationToken cancellation);
        //◆ seals and returns only the preceding provider-window facts (never idle console text), then
        //◆  starts one operation span and its cumulative independent quotas. Non-blocking, no provider mutation.
        ImmutableArray<DiagnosticEntry> BeginOperationSpan();
        //◆ seals this operation once, returning its undrained entries/final omission marker and actual
        //◆  whole/partial/never-attached collection. Starts bounded idle admission; no response/body wait or effect.
        ProviderDiagnostics EndOperationSpan();
        ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation);
        ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation);

        //◆ Non-blocking: the first closure or crash of this page that the provider reported (its
        //◆  page-closed event), with its receipt time. It is left out only when the provider positively distinguishes
        //◆  it as the completion of Mega's own Close (that call's own answer), never merely because Mega's Close or
        //◆  Retire was acting when it arrived.
        ProviderPageClosure ReadPageClosed();
    }

    //◆ Closed (Open only): the browser this attempt launched closed, or its control connection was lost,
    //◆  before Open settled, as an actual provider or native observation established; ReadDisconnect keeps that loss.
    //◆  Without such an observation Open answers Unknown or Failed, never Closed.
    internal enum ProviderStatus { Done, Failed, Unknown, Expired, Closed }
    //◆ the call's own settlement as the provider reported it. Completed and Failed are its settled answer
    //◆  (the only ones that make CompletionObserved true), whenever they arrive. Expired: the call returned at its cut
    //◆  unsettled. ConnectionLost: the call ended because the browser's control connection was lost (its completion
    //◆  unknown). PageClosed: the call's page closed under it. CompletionUnknown: unknown for any other reason (a
    //◆  generic provider unavailability included); never a loss.
    internal enum ProviderOperationStatus { Completed, Failed, CompletionUnknown, ConnectionLost, PageClosed, Expired }

    internal sealed class ProviderOperationOutcome
    {
        internal ProviderOperationOutcome(ProviderOperationStatus status, bool deliveryObserved, string providerCode, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection) { Status = status; DeliveryObserved = deliveryObserved; ProviderCode = providerCode; Diagnostics = diagnostics; Collection = collection; }
        internal ProviderOperationStatus Status { get; }
        //◆ the provider observed this call's mutation delivered to the page, from its own answer, on any
        //◆  status; never inferred from issuance, from the call having been made or from a later observation.
        internal bool DeliveryObserved { get; }
        internal string ProviderCode { get; }
        internal ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        //◆ the Mechanism's own console-subscription fact over this call's span: from the operation's
        //◆  BeginOperationSpan (for its first call) or the end of the same operation's previous call, to this call's
        //◆  return; time before the operation is never included. Observed: attached and unbroken through the whole
        //◆  span; Interrupted: attached late in it, lost, or lost and reattached; NotCollected: not attached at any
        //◆  point of it. Independent of Status.
        internal DiagnosticsCollection Collection { get; }
    }

    internal sealed class ProviderObservation
    {
        internal ProviderObservation(ProviderOperationStatus status, ImmutableArray<CommandDetail> details, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection, string providerCode) { Status = status; Details = details; Diagnostics = diagnostics; Collection = collection; ProviderCode = providerCode; }
        //◆ the entries received over this call's span (the Mechanism's cursor, so overlapping reads never
        //◆  repeat an entry), and the collection fact over that same span (as for ProviderOperationOutcome.Collection).
        internal ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        internal DiagnosticsCollection Collection { get; }
        internal ProviderOperationStatus Status { get; }
        internal ImmutableArray<CommandDetail> Details { get; }
        internal string ProviderCode { get; }
    }

    internal sealed class ScreencastOutcome
    {
        internal ScreencastOutcome(ProviderStatus status, string providerCode) { Status = status; ProviderCode = providerCode; }
        internal ProviderStatus Status { get; }
        internal string ProviderCode { get; }
    }

    internal sealed class ProviderCloseOutcome
    {
        internal ProviderCloseOutcome(ProviderStatus status, int callbacksStillRunning) { Status = status; CallbacksStillRunning = callbacksStillRunning; }
        internal ProviderStatus Status { get; }
        internal int CallbacksStillRunning { get; }
    }

    //◆ a detached diagnostic tail and the actual collection over that operation; immutable snapshots.
    internal sealed class ProviderDiagnostics
    {
        internal ProviderDiagnostics(ImmutableArray<DiagnosticEntry> entries, DiagnosticsCollection collection) { Entries = entries; Collection = collection; }
        internal ImmutableArray<DiagnosticEntry> Entries { get; }
        internal DiagnosticsCollection Collection { get; }
    }

    internal sealed class ProviderDisconnect
    {
        internal ProviderDisconnect(bool disconnected, ObservationTime received) { Disconnected = disconnected; Received = received; }
        internal bool Disconnected { get; }
        internal ObservationTime Received { get; }
    }

    internal sealed class ProviderPageClosure
    {
        internal ProviderPageClosure(bool closed, ObservationTime received) { Closed = closed; Received = received; }
        internal bool Closed { get; }
        internal ObservationTime Received { get; }
    }
}
