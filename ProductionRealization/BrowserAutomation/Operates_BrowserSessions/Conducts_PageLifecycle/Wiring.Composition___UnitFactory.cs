//◆ Scope:               Construct page lifecycle with its provider, state and activity owners.
//◆ Best-known arts:     explicit composition; dependency inversion.
//◇ Minimal sufficiency: each part owns provider work, state or a necessary activity join.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
        //◆ Invariant:    Each call builds a fresh inert composition.
    public static class UnitFactory
    {
        public static void Create(IOwnedProcessControl processes, IHostObservation observation, IFrameIngress ingress, IFrameSubscription subscription, IEffectAuthorization effectAuthorization, BrowserLaunchTerms launch, TimeProvider time, out IBrowserSessions sessions, out IBrowserEffects effects, out IBrowserRetirement retirement)
        {
            var table = new PageTable();
            var operations = new OutstandingOperations(time);
            var losses = new BoundaryLosses();
            var chrome = new ChromeProvider(processes, observation, ingress, time);
            var patterns = new TextPatternMatch();
            var cleanup = new BrowserRetirement(processes, chrome, operations, table, losses, observation, time);
            PageLifecycle pages = new PageLifecycle(observation, subscription, chrome, patterns, effectAuthorization, operations, cleanup, table, losses, launch, time);
            sessions = pages;
            effects = pages;
            retirement = cleanup;
        }
    }
}
