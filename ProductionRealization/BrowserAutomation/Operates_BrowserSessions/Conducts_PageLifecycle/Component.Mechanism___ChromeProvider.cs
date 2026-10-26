// ◆ Playwright and CDP mechanics; the SDK page lives in a private class behind IProviderPage. The launch route is
//   implementation knowledge proven by a real-child test.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ChromeProvider : IChromeProvider
    {
        internal ChromeProvider(IOwnedProcessControl processes, TimeProvider time) { throw new NotImplementedException(); }
        public ProviderStatus Open(BrowserLaunchTerms launch, OwnedScope scope, MonotonicCut cut, CancellationToken cancellation, out IProviderPage page, out ImmutableArray<ProcessRef> members, out string providerCode) { throw new NotImplementedException(); }

        public ProviderCloseOutcome Retire(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ProviderDisconnect ReadDisconnect() { throw new NotImplementedException(); }
        public ProcessMembership ReadMembership() { throw new NotImplementedException(); }

        // [Constraint] Holds the SDK browser, context and page objects for one session; screencast, disconnect and
        //   page-closed callbacks only enqueue into ingress or record their receipt time, never call back into the
        //   Coordinator.
        private sealed class SdkPage : IProviderPage
        {
            public ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
            public ProviderObservation Observe(CommandIntent intent, string authoredTarget, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
            public ScreencastOutcome Subscribe(FrameBounds bounds, IFrameIngress ingress, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
            public void BeginOperationSpan() { throw new NotImplementedException(); }
            public ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
            public ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
            public ProviderPageClosure ReadPageClosed() { throw new NotImplementedException(); }
        }
    }
}
