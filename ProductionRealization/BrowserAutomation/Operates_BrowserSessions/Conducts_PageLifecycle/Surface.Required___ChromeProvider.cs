//◆ Scope: Operate a browser through the exact provider-issued page capability.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal interface IChromeProvider
    {
        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Use the exact owned launch or connection and open blank for capture before navigation
        //◆               (REQ-030). Keep SDK objects private. Keep partial or late setup until Retire joins it; publish
        //◆               the page only on Done before retirement.
        //◆ BoundInference:
        //◆   From:       Open members
        //◆   Warrants:   Exact identities established through owned launch or pinned registration on any status. No
        //◆               identity comes from a PID re-query.
        //◆   LeavesOpen: Whether another process exists.
        //◆ BoundInference:
        //◆   From:       Open diagnostics
        //◆   Warrants:   Returned span observation. Late attachment is Interrupted; registration never reached is
        //◆               NotCollected. Missing observation remains incomplete.
        //◆   LeavesOpen: Whether a later native tail completes.
        ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode, out ProviderDiagnostics diagnostics, ResponseProfile responseProfile = null);
        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Close Open admission and stop all admitted setup and subscriptions, including failed or late
        //◆               opens. Each retry uses its own cut without publishing late setup.
        //◆ BoundInference:
        //◆   From:       Done
        //◆   Warrants:   Every MEGA duty joined: setup, callbacks, reservations, owned continuations and teardown.
        //◆               SDK calls settled, or were left inert after exact driver exit and successful owned disposal;
        //◆               remainders are counted, never joined or successful. Close evidence admission in the same
        //◆               decision. The first loss-only disconnect remains admissible. Dispose return, NoPin,
        //◆               NotPresent, disconnect, foreign scope and unknown ownership are insufficient exit witnesses.
        //◆ Precondition: For a registered driver require exact observed pin release, or a relayed Retired or Owed from
        //◆               that exact scope kind and identity whose present StillOwned lacks the driver's PID and start
        //◆               time. For an authenticated unadopted driver require its pre-challenge retained pin to signal.
        //◆               An unidentified start stays owed.
        //◆ Invariant:    Relay nothing at first stop fan-out or when the caller lacks a scope answer. A valid relay
        //◆               establishes driver exit only; actual MEGA duties remain joined and SDK remainders require
        //◆               successful owned disposal as well. Latch established exit across retries.
        ProviderCloseOutcome Retire(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Close Open admission, request each own page's existing closure once, and join the context
        //◆               close tasks this provider already owns within the caller's own cut and token. Make no
        //◆               connection or driver teardown, no relay, no quiet wait and no evidence sealing here, and take
        //◆               no page from the caller's own table.
        //◆ Duty:
        //◆   When:       Before the caller's first owned-process retirement request
        //◆   Actor:      Retirement caller
        //◆   Do:         Join here first, under that same cut and token, so an own close can still complete over a
        //◆               live connection. Then issue the owned-process request regardless of this answer.
        //◆ BoundInference:
        //◆   From:       Done
        //◆   Warrants:   Every own page close actually joined its own context closure, or this provider holds no page.
        //◆               The reported count is this provider's acting work at the answer, which this operation never
        //◆               waits for, so it carries no completion promise of its own.
        //◆   LeavesOpen: Every other retirement join, including setup, driver, callbacks and profiles.
        //◆ BoundInference:
        //◆   From:       Failed or Closed
        //◆   Warrants:   A close settled without its own join. A faulted or unattributed close is never own-close
        //◆               success, and the loss it implies stays visible to Retire's own accounting.
        ProviderCloseOutcome CloseOwnPages(MonotonicCut cut, CancellationToken cancellation);

        //◆ Duty:
        //◆   When:       Before the first owned-process stop is handed over, on that caller's own cut and token
        //◆   Actor:      Provider
        //◆   Do:         Join the own page closes exactly as CloseOwnPages does, then start the connection teardown,
        //◆               in that order, within this one operation. Attempt the teardown start even when the join
        //◆               throws. Make no quiet wait, relay, driver-handshake resume or evidence sealing here.
        //◆ BoundInference:
        //◆   From:       This answer
        //◆   Warrants:   Exactly what CloseOwnPages warrants about the join. It says nothing about the teardown, which
        //◆               is started and not awaited here, and nothing about any process having stopped.
        //◆ Invariant:    The caller owes the owned-process request after this returns or throws, with its exact cut
        //◆               and token, and must add no wait of its own. A stuck own close may consume that cut once.
        //◆               After handover the caller skips this pre-stop stage on later passes, so a stranded
        //◆               SDK close cannot consume every fresh cut before exact termination is observed.
        ProviderCloseOutcome JoinOwnPagesThenDetach(MonotonicCut cut, CancellationToken cancellation);

        //◆ Invariant:    Read retained console/page-error events without blocking. The independent durable cursor,
        //◆               scope and coverage rules belong to IBrowserSessions.ReadSessionDiagnostics.
        SessionDiagnosticsReading ReadSessionDiagnostics(long afterSequence);
        //◆ Invariant:    Close profile submission before stop fan-out; return an immutable reading without IO.
        ResponsePolicyClosure CloseResponsePolicy();

        //◆ BoundInference:
        //◆   From:       Owned profile leaves
        //◆   Warrants:   Exclusive creation grants custody, including late or failed setup. Refused existing leaves
        //◆               remain foreign. The answer omits physical paths.
        ImmutableArray<BrowserProfileCleanup> ReadProfiles();
        //◆ Precondition: Provider, B1 scope, operations and uses joined with containment None or Contained.
        //◆ Duty:
        //◆   Actor:      Retirement activity
        //◆   Do:         Attempt each owned leaf once outside SDK accounting. Refuse observed reparse storage.
        //◇ CiteReliedOnFact:
        //◇   Source:     Protected Windows storage
        //◇   Fact:       A directory swap between validation and native call remains outside this profile.
        //◆ BoundInference:
        //◆   From:       Retained
        //◆   Warrants:   A passive returned refusal, partial result or uncertainty. No disk operation from this attempt
        //◆               remains active.
        //◆   LeavesOpen: Whether the leaf is absent.
        ImmutableArray<BrowserProfileCleanup> RemoveOwnedProfiles();

        //◆ BoundInference:
        //◆   From:       ReadDisconnect
        //◆   Warrants:   First observed control loss and its receipt from Open onward, including before page creation
        //◆               or during retirement. Omit a disconnect positively attributable to own Close.
        ProviderDisconnect ReadDisconnect();

        //◆ Invariant:    Read nonblocking containment for submitted browser launches only. Driver exit belongs
        //◆               independently to Retire.
        BrowserLaunchContainment ReadBrowserLaunchContainment();
    }

    //◆ BoundInference:
    //◆   From:       Contained
    //◆   Warrants:   Every submitted launch requested the scope’s OwnedJob. The whole Chrome tree was contained before
    //◆               running or never created. Under the supported profile B1 Retired establishes tree exit and
    //◆               release. This observation covers neither later adoption nor the SDK driver.
    //◆ BoundInference:
    //◆   From:       Partial
    //◆   Warrants:   At least one launch lacked that guarantee. RetireBrowser stays Owed even if every known member
    //◆               exited.
    //◆ Invariant:    Current provider returns None or Contained. Any future process-producing route requires its own
    //◆               custody proof.
    internal enum BrowserLaunchContainment { None, Contained, Partial }

    //◆ Invariant:    Use one open page. Stop requests precede any cut/token observation; those bound waiting only.
    //◆               Close reports acting callbacks rather than assuming a join.
    internal interface IProviderPage
    {
        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Resolve the unchanged authored locator with the common grammar. Poll zero within the cut; two
        //◆               or more fails before dispatch; one admits one strict dispatch. The count does not pin the DOM.
        //◆               Post-dispatch fault stays unknown.
        //◆ Invariant:    ReplaceText resolves once, then clicks, selects all, deletes and types once each under the
        //◆               remaining original cut, token and liveness. Stop at the first unsettled step. Any positively
        //◆               completed step establishes delivery; an unsettled first step never establishes no effect.
        //◆ Duty:
        //◆   When:       A watch accompanies ActivateTarget.
        //◆   Actor:      Provider
        //◆   Do:         Open this page's request window after resolution and before the one click. After a completed
        //◆               click, keep it open until the watch's close point on the original cut, then seal it and return
        //◆               its facts. Seal it on every exit. A request whose event arrived before the window opened never
        //◆               counts, and a response counts only for the first matching request's own object.
        //◆ Duty:
        //◆   When:       The intent is CheckHttpStatus.
        //◆   Actor:      Provider
        //◆   Do:         Join the rooted path to the page's current http or https origin and fail before any request
        //◆               if there is none or the joined address leaves it. Send one GET from an isolated request
        //◆               context with no cookie, added header or body, following no redirect and retrying nothing,
        //◆               within the original cut. Return the origin and the answer's status; never read its body.
        //◆ Duty:
        //◆   When:       The intent is SendRequest or CheckAnswer.
        //◆   Actor:      Provider
        //◆   Do:         The send uses the exact session's cookie context after profile admission. Invalidate its
        //◆               predecessor before dispatch. CheckAnswer observes only the latest established send and
        //◆               evaluates a supplied schema without exposing the answer's contents.
        //◆ Duty:
        //◆   When:       A concise control action supplies an accessible role.
        //◆   Actor:      Provider
        //◆   Do:         Admit only that role's declared intent and a unique visible match of the authored name.
        //◆ Duty:
        //◆   When:       PressKey supplies a supported key and no target.
        //◆   Actor:      Provider
        //◆   Do:         Press the key once on the active page's current focus under the original cut.
        ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value,
            MonotonicCut cut, CancellationToken cancellation, ProviderRequestWatch watch = null,
            ServerRequestMethod serverMethod = ServerRequestMethod.None, string serverAdmissionId = null,
            AnswerSchemaCapture answerSchema = null, AccessibleRole role = AccessibleRole.None);
        //◆ Invariant: Refresh snapshots this page's HTTP(S) address once, with query and no credentials or fragment.
        string WaitRefreshAddress();
        //◆ Invariant:    Provider observes the typed selection; expected values and comparison stay with Browser.
        //◆ BoundInference:
        //◆   From:       Observed attribute
        //◆   Warrants:   One cell with exact text, or an explicit Absent cell when the element exists without that
        //◆               attribute. Missing element has no cell; absent attribute name is refused.
        //◆ BoundInference:
        //◆   From:       ChildElementCount
        //◆   Warrants:   One invariant decimal childElementCount cell for immediate element children. Zero is a value.
        //◆ BoundInference:
        //◆   From:       SelectorMatchCount
        //◆   Warrants:   One invariant decimal selectorMatchCount cell before strict single-target checks, including
        //◆               hidden, zero and duplicate matches. A failed evaluation is unknown.
        //◆ BoundInference:
        //◆   From:       Visibility
        //◆   Warrants:   One visibility cell with observed true/false; absent or unknown is separate.
        //◆ BoundInference:
        //◆   From:       DisabledState
        //◆   Warrants:   One disabledState cell with observed true/false for the one target; absent, refused or
        //◆               unknown is separate.
        //◆ BoundInference:
        //◆   From:       FocusedState.
        //◆   Warrants:   One focusedState cell using the browser's CSS :focus rules for one target.
        //◆               Missing, multiple or unobserved matches establish no boolean.
        //◆ BoundInference:
        //◆   From:       CheckedState.
        //◆   Warrants:   One checkedState cell for one native checkbox/radio's live checked state, or canonical
        //◆               aria-checked on one explicit checkbox, menuitemcheckbox, option, radio, switch,
        //◆               menuitemradio or treeitem role. Missing, duplicate, mixed, indeterminate, unsupported or
        //◆               unobserved state establishes no boolean.
        //◆ BoundInference:
        //◆   From:       SelectedOptionMatchCount.
        //◆   Warrants:   One selectedOptionMatchCount cell for selected options matching the scoped selector below
        //◆               the same single target. An unestablished target supplies no count.
        //◆ BoundInference:
        //◆   From:       Table row keyed by element
        //◆   Warrants:   The requested cells of the one data row of the one target table whose key-column cell holds
        //◆               exactly one visible key element. Two such keys in that cell or two such rows refuse; a
        //◆               detached table, a key outside it or a table that is no longer the one authored target is
        //◆               unknown.
        //◆ BoundInference:
        //◆   From:       Text probe
        //◆   Warrants:   One boolean cell for descendant-or-self normalized value or text, with full equality or
        //◆               partial containment. Both probe sides are required. Only completed evaluation establishes
        //◆               false. Missing has no cell, duplicates refuse, unreadable stays unknown. No matched node,
        //◆               candidate text or count is returned.
        ProviderObservation Observe(BrowserReadSelection selection, string authoredTarget, MonotonicCut cut, CancellationToken cancellation);
        VerificationImageAnswer CaptureVerificationImage(MonotonicCut cut, CancellationToken cancellation);
        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Reserve ingress before SDK registration. Hold through partial setup, every callback and
        //◆               disposal. End once actually joined, even after failed Subscribe or missing page. Frames retain
        //◆               their exact assigned session and execution.
        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Attempt one StartUnconfirmed degradation for an unconfirmed ask naming a session, with unknown
        //◆               count, source and receipt, even when no reservation was taken. Skip a duplicate/pending
        //◆               reservation or retired provider. Leave the ingress response unjudged; never retry or publish
        //◆               elsewhere.
        //◆ BoundInference:
        //◆   From:       Degradation admission
        //◆   Warrants:   A report reached ingress. The answer establishes no durable capture, count or extent.
        ScreencastOutcome Subscribe(FrameBounds bounds, SessionRef session, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    Seal and return preceding HTTP-window facts, then start a bounded operation span without
        //◆               issuing a browser effect.
        ImmutableArray<DiagnosticEntry> BeginOperationSpan();
        //◆ Invariant:    Seal the operation once, return its undrained HTTP entries, omission marker and actual
        //◆               collection, then open idle admission. No response/body wait.
        ProviderDiagnostics EndOperationSpan();
        ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation);
        ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation);

        //◆ BoundInference:
        //◆   From:       ReadPageClosed
        //◆   Warrants:   First observed closure or crash with receipt. Suppress only a positively confirmed own Close
        //◆               completion. Concurrent Close or Retire alone cannot attribute cause.
        ProviderPageClosure ReadPageClosed();
    }

    //◆ BoundInference:
    //◆   From:       Closed Open
    //◆   Warrants:   Actual launched-browser closure or control loss before settlement; retain the loss. An unobserved
    //◆               failure or unavailability cannot establish Closed.
    internal enum ProviderStatus { Done, Failed, Unknown, Expired, Closed }
    //◆ Invariant:    Completed and Failed are settled provider answers regardless of arrival time. Expired means
    //◆               unsettled at the cut. ConnectionLost and PageClosed name actual own-call loss; generic
    //◆               CompletionUnknown does not.
    internal enum ProviderOperationStatus { Completed, Failed, CompletionUnknown, ConnectionLost, PageClosed, Expired }

    internal sealed class ProviderOperationOutcome
    {
        internal ProviderOperationOutcome(ProviderOperationStatus status, bool deliveryObserved, string providerCode, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection, RequestObservationFacts requests = null, HttpStatusCheckFacts checkedStatus = null) { Status = status; DeliveryObserved = deliveryObserved; ProviderCode = providerCode; Diagnostics = diagnostics; Collection = collection; Requests = requests; Checked = checkedStatus; }
        internal ProviderOperationStatus Status { get; }
        //◆ Invariant:    The sealed window's facts for a completed watched action, otherwise null.
        internal RequestObservationFacts Requests { get; }
        //◆ Invariant:    A completed status check's origin and status, otherwise null.
        internal HttpStatusCheckFacts Checked { get; }
        internal bool DeliveryObserved { get; }
        internal string ProviderCode { get; }
        internal ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        //◆ BoundInference:
        //◆   From:       Operation collection
        //◆   Warrants:   HTTP standing since BeginOperationSpan or the prior call. Observed means attached and
        //◆               unbroken; Interrupted records late, lost or reattached collection; NotCollected means
        //◆               attachment never stood. Standing is independent of operation status and covers no session
        //◆               console or page errors.
        internal DiagnosticsCollection Collection { get; }
    }

    internal sealed class ProviderObservation
    {
        internal ProviderObservation(ProviderOperationStatus status, ImmutableArray<CommandDetail> details, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection, string providerCode) { Status = status; Details = details; Diagnostics = diagnostics; Collection = collection; ProviderCode = providerCode; }
        //◆ Invariant:    Operation HTTP entries follow the mechanism’s cursor, so overlap does not repeat an entry.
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
