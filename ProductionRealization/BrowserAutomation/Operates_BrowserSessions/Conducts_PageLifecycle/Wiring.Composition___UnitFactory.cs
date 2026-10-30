// ◆ Construction surface of unit Conducts_PageLifecycle (box Operates_BrowserSessions): inert wiring of its own
//   components and Adapters.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] used only by Operates_BrowserSessions's box composition (boundary guard MEGA003); each call builds
    //   new instances and forwards no operation.
    public static class UnitFactory
    {
        // [Constraint] the page lifecycle with its own Chrome provider Adapter, offered as sessions and effects.
        public static void Create(IOwnedProcessControl processes, IHostObservation observation, IFrameIngress ingress, IFrameSubscription subscription, IEffectAuthorization effectAuthorization, BrowserLaunchTerms launch, TimeProvider time, out IBrowserSessions sessions, out IBrowserEffects effects, out IBrowserRetirement retirement)
        {
            var table = new PageTable();
            var operations = new OutstandingOperations(time);
            var losses = new BoundaryLosses();
            var chrome = new ChromeProvider(processes, observation, ingress, time);
            var cleanup = new BrowserRetirement(processes, chrome, operations, table, losses, observation, time);
            PageLifecycle pages = new PageLifecycle(observation, subscription, chrome, effectAuthorization, operations, cleanup, table, losses, launch, time);
            sessions = pages;
            effects = pages;
            retirement = cleanup;
        }
    }
}
