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
        ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode);
        // [Constraint] first call closes Open admission; request stop/cleanup of every admitted Open and subscription
        //   even if none returned a page. Done only when all setup, SDK objects, callbacks and disposal actually
        //   joined; otherwise unfinished work stays owned and visible. Each retry uses its own cut and never publishes
        //   late setup.
        ProviderCloseOutcome Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    // [Constraint] One open page. Each call returns only after the provider call has settled or reports
    //   CompletionUnknown; Close reports callbacks still running rather than assuming they stopped.
    internal interface IProviderPage
    {
        ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation);
        ProviderObservation Observe(CommandIntent intent, string authoredTarget, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] BeginSubscription must succeed before callback registration begins. Keep that reservation
        //   through partial registration, every callback and disposal; EndSubscription only after all actually joined,
        //   including a callback suspended before entering ingress. Refused reservation registers nothing.
        //   Unsubscribe/Close/Retire drive all of this even when Subscribe failed or never returned a usable page.
        ScreencastOutcome Subscribe(FrameBounds bounds, IFrameIngress ingress, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] marks the start of one Perform on this page: the Adapter discards its cursor's earlier entries
        //   (idle-time diagnostics belong to no command) and starts the first span there; non-blocking, no provider
        //   call.
        void BeginOperationSpan();
        ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation);
        ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Non-blocking: the first control-connection loss the Adapter's provider callback recorded, with
        //   its receipt time.
        ProviderDisconnect ReadDisconnect();
    }

    internal enum ProviderStatus { Done, Failed, Unknown, Expired }
    internal enum ProviderOperationStatus { Completed, Failed, CompletionUnknown, PageClosed, Expired }

    internal sealed class ProviderOperationOutcome
    {
        internal ProviderOperationOutcome(ProviderOperationStatus status, bool effectIssued, string providerCode, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection) { Status = status; EffectIssued = effectIssued; ProviderCode = providerCode; Diagnostics = diagnostics; Collection = collection; }
        internal ProviderOperationStatus Status { get; }
        internal bool EffectIssued { get; }
        internal string ProviderCode { get; }
        internal ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        // [Constraint] the Adapter's own console-subscription fact over this call's span: from the operation's
        //   BeginOperationSpan (for its first call) or the end of the same operation's previous call, to this call's
        //   return; time before the operation is never included. Observed: attached and unbroken through the whole
        //   span; Interrupted: attached late in it, lost, or lost and reattached; NotCollected: not attached at any
        //   point of it. Independent of Status.
        internal DiagnosticsCollection Collection { get; }
    }

    internal sealed class ProviderObservation
    {
        internal ProviderObservation(ProviderOperationStatus status, ImmutableArray<CommandDetail> details, ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection) { Status = status; Details = details; Diagnostics = diagnostics; Collection = collection; }
        // [Constraint] the entries received over this call's span (the Adapter's cursor, so overlapping reads never
        //   repeat an entry), and the collection fact over that same span (as for ProviderOperationOutcome.Collection).
        internal ImmutableArray<DiagnosticEntry> Diagnostics { get; }
        internal DiagnosticsCollection Collection { get; }
        internal ProviderOperationStatus Status { get; }
        internal ImmutableArray<CommandDetail> Details { get; }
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

    internal sealed class ProviderDisconnect
    {
        internal ProviderDisconnect(bool disconnected, ObservationTime received) { Disconnected = disconnected; Received = received; }
        internal bool Disconnected { get; }
        internal ObservationTime Received { get; }
    }
}
