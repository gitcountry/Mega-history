//◆ Scope:        Operate a browser through the exact provider-issued page capability.
//◆ Best-known arts: capability security; native resource ownership.
//◇ Minimal sufficiency: the provider owns no record policy or authority to replay effects.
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
        //◆ Meaning:
        //◆   From:       Open members
        //◆   Warrants:   Exact identities established through owned launch or pinned registration on any status.
        //◆   Excludes:   Absence of another process, or identity from PID re-query.
        //◆ Meaning:
        //◆   From:       Open diagnostics
        //◆   Warrants:   Returned span observation. Late attachment is Interrupted; registration never reached is
        //◆               NotCollected. Missing observation remains incomplete.
        //◆   Excludes:   Later native-tail completion.
        ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode, out ProviderDiagnostics diagnostics);
        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Close Open admission and stop all admitted setup and subscriptions, including failed or late
        //◆               opens. Each retry uses its own cut without publishing late setup.
        //◆ Meaning:
        //◆   From:       Done
        //◆   Warrants:   SDK setup, tasks, callbacks, disposal and exact driver exit are joined. Close evidence
        //◆               admission as the same decision. Earlier callbacks stay counted; the first loss-only disconnect
        //◆               can still arrive.
        //◆   Excludes:   A returned Dispose, NoPin, NotPresent, disconnect, foreign scope or unestablished ownership
        //◆               list as exit proof.
        //◆ Precondition: For a registered driver require exact observed pin release or relayed Retired with present
        //◆               empty StillOwned from that exact scope kind and identity. For an authenticated unadopted
        //◆               driver require its pre-challenge retained pin to signal. An unidentified start stays owed.
        //◆ Invariant:    Relay nothing at first stop fan-out or when the caller lacks a scope answer. A valid relay
        //◆               establishes driver exit only and cannot replace other joins. Latch established exit across
        //◆               retries.
        ProviderCloseOutcome Retire(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation);

        //◆ Invariant:    Read retained console/page-error events without blocking. The independent durable cursor,
        //◆               scope and coverage rules belong to IBrowserSessions.ReadSessionDiagnostics.
        SessionDiagnosticsReading ReadSessionDiagnostics(long afterSequence);

        //◆ Meaning:
        //◆   From:       Owned profile leaves
        //◆   Warrants:   Exclusive creation grants custody, including late/failed setup. Refused existing leaves remain
        //◆               foreign.
        //◆   Excludes:   Physical paths.
        ImmutableArray<BrowserProfileCleanup> ReadProfiles();
        //◆ Precondition: Provider, B1 scope, operations and uses joined with containment None or Contained.
        //◆ Duty:
        //◆   Actor:      Retirement activity
        //◆   Do:         Attempt each owned leaf once outside SDK accounting. Refuse observed reparse storage.
        //◇ Assumption:
        //◇   Source:     Protected Windows storage
        //◇   Fact:       A directory swap between validation and native call remains outside this profile.
        //◆ Meaning:
        //◆   From:       Retained
        //◆   Warrants:   Passive returned refusal, partial result or uncertainty.
        //◆   Excludes:   Absence or an active disk tail.
        ImmutableArray<BrowserProfileCleanup> RemoveOwnedProfiles();

        //◆ Meaning:
        //◆   From:       ReadDisconnect
        //◆   Warrants:   First observed control loss and its receipt from Open onward, including before a page or
        //◆               during retirement.
        //◆   Excludes:   A disconnect positively attributable to the provider’s own close.
        ProviderDisconnect ReadDisconnect();

        //◆ Invariant:    Read nonblocking containment for submitted browser launches only. Driver exit belongs
        //◆               independently to Retire.
        BrowserLaunchContainment ReadBrowserLaunchContainment();
    }

    //◆ Meaning:
    //◆   From:       Contained
    //◆   Warrants:   Every submitted launch requested the scope’s OwnedJob. The whole Chrome tree is contained before
    //◆               running or was never created. Under the supported profile B1 Retired establishes its exit and
    //◆               release.
    //◆   Excludes:   Later adoption or the SDK driver population.
    //◆ Meaning:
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
        ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    Provider observes the typed selection; expected values and comparison stay with Browser.
        //◆ Meaning:
        //◆   From:       Observed attribute
        //◆   Warrants:   One cell with exact text, or an explicit Absent cell when the element exists without that
        //◆               attribute. Missing element has no cell; absent attribute name is refused.
        //◆ Meaning:
        //◆   From:       ChildElementCount
        //◆   Warrants:   One invariant decimal childElementCount cell for immediate element children. Zero is a value.
        //◆ Meaning:
        //◆   From:       SelectorMatchCount
        //◆   Warrants:   One invariant decimal selectorMatchCount cell before strict single-target checks, including
        //◆               hidden, zero and duplicate matches. A failed evaluation is unknown.
        //◆ Meaning:
        //◆   From:       Visibility
        //◆   Warrants:   One visibility cell with observed true/false; absent or unknown is separate.
        //◆ Meaning:
        //◆   From:       Text probe
        //◆   Warrants:   Exactly one boolean full/partial cell for descendant-or-self normalized value or text,
        //◆               equality or containment respectively. Supply both sides. Only completed evaluation establishes
        //◆               false; missing has no cell, duplicates are refused, unreadable is unknown.
        //◆   Excludes:   Matched node, candidate text or count.
        ProviderObservation Observe(BrowserReadSelection selection, string authoredTarget, MonotonicCut cut, CancellationToken cancellation);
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
        //◆ Meaning:
        //◆   From:       Degradation admission
        //◆   Warrants:   A report reached ingress.
        //◆   Excludes:   Durable capture or any established count or extent.
        ScreencastOutcome Subscribe(FrameBounds bounds, SessionRef session, MonotonicCut cut, CancellationToken cancellation);
        //◆ Invariant:    Seal and return preceding HTTP-window facts, then start a bounded operation span without
        //◆               mutating the provider.
        ImmutableArray<DiagnosticEntry> BeginOperationSpan();
        //◆ Invariant:    Seal the operation once, return its undrained HTTP entries, omission marker and actual
        //◆               collection, then open idle admission. No response/body wait.
        ProviderDiagnostics EndOperationSpan();
        ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation);
        ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation);

        //◆ Meaning:
        //◆   From:       ReadPageClosed
        //◆   Warrants:   First observed closure or crash with receipt. Suppress only a positively confirmed own Close
        //◆               completion.
        //◆   Excludes:   Attribution from concurrent Close or Retire.
        ProviderPageClosure ReadPageClosed();
    }

    //◆ Meaning:
    //◆   From:       Closed Open
    //◆   Warrants:   Actual launched-browser closure or control loss before settlement; retain the loss.
    //◆   Excludes:   Unobserved failure or unavailability.
    internal enum ProviderStatus { Done, Failed, Unknown, Expired, Closed }
    //◆ Invariant:    Completed and Failed are settled provider answers regardless of arrival time. Expired means
    //◆               unsettled at the cut. ConnectionLost and PageClosed name actual own-call loss; generic
    //◆               CompletionUnknown does not.
    internal enum ProviderOperationStatus { Completed, Failed, CompletionUnknown, ConnectionLost, PageClosed, Expired }

    internal sealed class ProviderOperationOutcome
    {
        internal ProviderOperationOutcome(ProviderOperationStatus status, bool deliveryObserved, string providerCode, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection) { Status = status; DeliveryObserved = deliveryObserved; ProviderCode = providerCode; Diagnostics = diagnostics; Collection = collection; }
        internal ProviderOperationStatus Status { get; }
        internal bool DeliveryObserved { get; }
        internal string ProviderCode { get; }
        internal ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        //◆ Meaning:
        //◆   From:       Operation collection
        //◆   Warrants:   HTTP diagnostic standing for this call’s span since BeginOperationSpan or the previous call.
        //◆               Observed means attached and unbroken. Interrupted means collection was late, lost or
        //◆               reattached. NotCollected means attachment never stood. Independent of operation status.
        //◆   Excludes:   Session console or page-error coverage.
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
