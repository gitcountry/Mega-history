// ◆ The provider: open a browser with a blank page, then operate on that page through the capability it returned; no
//   decisions.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal interface IChromeProvider
    {
        // [Constraint] Launches or connects within the owned scope and opens one blank page, so capture can attach
        //   before the authored start location loads (REQ-030). The page capability is returned through `page` only
        //   when the status is Done; SDK objects stay inside the Mechanism. Members are only exact identities this
        //   attempt established through owned launch/registration, including those known before Failed/Unknown/Expired;
        //   never infer no other process from an empty or partial list. Each expected start comes from the actual
        //   creation/pinned-handle route, not a PID re-query. Partial/late setup stays this provider's work, cannot
        //   publish a page after retirement, and is joined by Retire.
        // [Constraint] diagnostics is a nonnull observation of this returned Open span: explicit NotCollected only
        //   when registration was never reached, Interrupted after late/partial page attachment. A snapshot never
        //   certifies an unreturned native tail. Missing observation means an incomplete answer, not never-attached.
        ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, SessionRef session, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode, out ProviderDiagnostics diagnostics);
        // [Constraint] first call closes Open admission; request stop/cleanup of every admitted Open and subscription
        //   even if none returned a page. Done only when all setup, SDK objects, callbacks and disposal actually
        //   joined; otherwise unfinished work stays owned and visible. Each retry uses its own cut and never publishes
        //   late setup.
        ProviderCloseOutcome Retire(MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Nonblocking reading of this provider's owned leaves, including failed/late setup. No path
        //   escapes. Successful exclusive creation alone grants ownership; refused existing candidates never do.
        ImmutableArray<BrowserProfileCleanup> ReadProfiles();
        // [Constraint] Called only by the retirement activity after provider, B1 scope, operations and page uses
        //   actually joined with membership None/Contained. Synchronous filesystem work stays on that activity,
        //   separate from SDK/callback accounting. Each owned leaf is attempted once. Retained means returned
        //   refusal/partial/unknown result with no active disk tail, never absence. Refuse observed reparse storage;
        //   like TemporaryFrames, a check/native-call directory swap is a protected-storage platform limit.
        ImmutableArray<BrowserProfileCleanup> RemoveOwnedProfiles();

        // [Constraint] Non-blocking: the first control-connection loss of the browser this provider launched or
        //   connected, with its receipt time, recorded by the Mechanism's callback from the start of Open, so a loss
        //   before or without a page is kept. The page shares that one connection. Only a disconnect the provider
        //   positively attributes to its own disconnect request is not a loss; any other or unattributable disconnect
        //   is kept, including one arriving while Retire acts.
        ProviderDisconnect ReadDisconnect();

        // [Constraint] Non-blocking: how the processes this provider caused to exist are held (containment course (a)).
        //   Contained only when every launch it submitted asked B1 for the scope's own OwnedJob; any other launch, or a
        //   process it caused to exist outside that Job, makes it Partial, and a known root's exit never upgrades
        //   Partial.
        ProcessMembership ReadMembership();
    }

    // [Constraint] None: no browser launch was ever submitted. Contained: every launch was submitted with
    //   ProcessContainment.OwnedJob, so whatever it created, root and every descendant, is inside the scope's one
    //   B1-owned, no-breakaway Job before it runs (or was never created); B1's Retire answering Retired for the scope
    //   then establishes that all of it ended and was released, under the supported launch profile (limit at the
    //   Protocol's coverage Constraint). Partial: some process is not so contained; it makes RetireBrowser answer Owed
    //   whatever the known members' exits, so the whole-browser promise is never weakened to the known root. Partial
    //   is currently unreachable: the ChromeProvider submits every launch with OwnedJob and so answers None or
    //   Contained; the value stays for a provider that launches anything uncontained.
    internal enum ProcessMembership { None, Contained, Partial }

    // [Constraint] One open page. Each call returns only after the provider call has settled or reports
    //   CompletionUnknown; Close reports callbacks still running rather than assuming they stopped. Unsubscribe, Close
    //   and IChromeProvider.Retire request their stop first, whatever the cut or token; those bound only the wait.
    internal interface IProviderPage
    {
        ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] Observe only the received typed selection. Expected values and comparison remain with B.
        //   Visibility is one Observed cell "visibility" with actual "true"/"false"; absent and unknown are distinct.
        ProviderObservation Observe(BrowserReadSelection selection, string authoredTarget, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] BeginSubscription must succeed before callback registration begins. Keep that reservation
        //   through partial registration, every callback and disposal; EndSubscription only after all actually joined,
        //   including a callback suspended before entering ingress. Refused reservation registers nothing.
        //   Unsubscribe/Close/Retire drive all of this even when Subscribe failed or never returned a usable page.
        //   Frames enter the ingress the composition gave the provider; each carries `session` (and its execution id),
        //   assigned before Open.
        ScreencastOutcome Subscribe(FrameBounds bounds, SessionRef session, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] seals and returns only the preceding provider-window facts (never idle console text), then
        //   starts one operation span and its cumulative independent quotas. Non-blocking, no provider mutation.
        ImmutableArray<DiagnosticEntry> BeginOperationSpan();
        // [Constraint] seals this operation once, returning its undrained entries/final omission marker and actual
        //   whole/partial/never-attached collection. Starts bounded idle admission; no response/body wait or effect.
        ProviderDiagnostics EndOperationSpan();
        ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation);
        ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Non-blocking: the first closure or crash of this page that the provider reported (its
        //   page-closed event), with its receipt time. It is left out only when the provider positively distinguishes
        //   it as the completion of Mega's own Close (that call's own answer), never merely because Mega's Close or
        //   Retire was acting when it arrived.
        ProviderPageClosure ReadPageClosed();
    }

    // [Constraint] Closed (Open only): the browser this attempt launched closed, or its control connection was lost,
    //   before Open settled, as an actual provider or native observation established; ReadDisconnect keeps that loss.
    //   Without such an observation Open answers Unknown or Failed, never Closed.
    internal enum ProviderStatus { Done, Failed, Unknown, Expired, Closed }
    // [Constraint] the call's own settlement as the provider reported it. Completed and Failed are its settled answer
    //   (the only ones that make CompletionObserved true), whenever they arrive. Expired: the call returned at its cut
    //   unsettled. ConnectionLost: the call ended because the browser's control connection was lost (its completion
    //   unknown). PageClosed: the call's page closed under it. CompletionUnknown: unknown for any other reason (a
    //   generic provider unavailability included); never a loss.
    internal enum ProviderOperationStatus { Completed, Failed, CompletionUnknown, ConnectionLost, PageClosed, Expired }

    internal sealed class ProviderOperationOutcome
    {
        internal ProviderOperationOutcome(ProviderOperationStatus status, bool deliveryObserved, string providerCode, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection) { Status = status; DeliveryObserved = deliveryObserved; ProviderCode = providerCode; Diagnostics = diagnostics; Collection = collection; }
        internal ProviderOperationStatus Status { get; }
        // [Constraint] the provider observed this call's mutation delivered to the page, from its own answer, on any
        //   status; never inferred from issuance, from the call having been made or from a later observation.
        internal bool DeliveryObserved { get; }
        internal string ProviderCode { get; }
        internal ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        // [Constraint] the Mechanism's own console-subscription fact over this call's span: from the operation's
        //   BeginOperationSpan (for its first call) or the end of the same operation's previous call, to this call's
        //   return; time before the operation is never included. Observed: attached and unbroken through the whole
        //   span; Interrupted: attached late in it, lost, or lost and reattached; NotCollected: not attached at any
        //   point of it. Independent of Status.
        internal DiagnosticsCollection Collection { get; }
    }

    internal sealed class ProviderObservation
    {
        internal ProviderObservation(ProviderOperationStatus status, ImmutableArray<CommandDetail> details, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection, string providerCode) { Status = status; Details = details; Diagnostics = diagnostics; Collection = collection; ProviderCode = providerCode; }
        // [Constraint] the entries received over this call's span (the Mechanism's cursor, so overlapping reads never
        //   repeat an entry), and the collection fact over that same span (as for ProviderOperationOutcome.Collection).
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

    // [Constraint] a detached diagnostic tail and the actual collection over that operation; immutable snapshots.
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
