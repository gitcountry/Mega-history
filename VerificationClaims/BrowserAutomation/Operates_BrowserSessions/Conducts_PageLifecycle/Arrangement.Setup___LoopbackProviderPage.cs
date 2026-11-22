//◆ Scope: Open a pinned real Chrome provider page on loopback, retire it with its Job; keep such cases sequential.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Serves_LoopbackHttp;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     A fresh provider, Job and profile per page, navigated once to the given loopback address.
    //◆               Disposal re-asks retirement until the provider joins, then retires the Job, waits for its members
    //◆               and removes the owned profiles. Serve runs one case against one scripted loopback server.
    //◆   Excludes:   Assertions. Unmet setup or cleanup throws InvalidOperationException.
    internal sealed class LoopbackProviderPage : IDisposable
    {
        //◆ Invariant:    Keep the case's own failure if cleanup also fails. The page retires before the server stops.
        internal static void Serve(Action<LoopbackHttpServer> script, Func<LoopbackHttpServer, string> address,
            Action<LoopbackHttpServer, LoopbackProviderPage> body,
            Func<LoopbackHttpServer, ResponseProfile> profile = null, TimeProvider time = null, bool relay = false)
        {
            Exception failure = null;
            LoopbackHttpServer server = null;
            LoopbackProviderPage page = null;
            try
            {
                server = new LoopbackHttpServer();
                script(server);
                page = new LoopbackProviderPage(address(server), profile == null ? null : profile(server), time, relay);
                body(server, page);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                if (page != null)
                    try { page.Dispose(); }
                    catch (Exception cleanup) { failure = Joined(failure, cleanup); }
                if (server != null)
                    try { server.Dispose(); }
                    catch (Exception cleanup) { failure = Joined(failure, cleanup); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static Exception Joined(Exception first, Exception next)
        {
            return first == null ? next : new AggregateException("the case and its cleanup failed", first, next);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Wait for one method and path, never for a request count.
        //◇   Because:    Chrome also asks the origin for its icon, at a time the page does not decide.
        internal static bool AwaitLogged(LoopbackHttpServer server, string method, string path)
        {
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
            while (!server.Requests().Any(r => r.Method == method && r.Path == path))
            {
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(20);
            }
            return true;
        }

        internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan PassBudget = TimeSpan.FromSeconds(5);
        private const int RetirePasses = 20;
        private static readonly OwnedScope Scope = new OwnedScope("scope-loopback", OwnedScopeKind.Execution);
        private readonly JobLaunchedChrome _launcher;
        private readonly RelayedChrome _relayed;
        private bool _disposed;

        internal LoopbackProviderPage(string address, ResponseProfile profile = null, TimeProvider time = null,
            bool relay = false)
        {
            string image = PinnedChrome.VerifiedImage();
            _launcher = new JobLaunchedChrome();
            _relayed = relay ? new RelayedChrome(_launcher) : null;
            TimeProvider clock = time ?? TimeProvider.System;
            var policy = new ResponsePolicy();
            ResponseProfileReadAnswer prior;
            policy.Select(profile?.Name, out prior);
            if (profile != null) policy.Capture(new ResponseProfileReadAnswer(ResponseProfileReadStatus.Frozen, profile, null));
            Provider = new ChromeProvider(_relayed == null ? (IOwnedProcessControl)_launcher : _relayed,
                new ScriptedHostObservation(clock), new RecordingIngress(), clock, policy, new ResponseProfileAddresses());
            try
            {
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string code;
                ProviderDiagnostics diagnostics;
                ProviderStatus opened = Provider.Open(
                    new BrowserLaunchTerms(image, PinnedChrome.ProfileRoot(), 800, 600), Scope,
                    new SessionRef("exec-loopback", "session-1", 1), Cut(Budget), CancellationToken.None,
                    out page, out members, out code, out diagnostics, profile);
                if (opened != ProviderStatus.Done || page == null)
                    throw new InvalidOperationException("the provider page did not open: " + opened + " " + code);
                Page = page;
                ProviderOperationOutcome navigated = page.Execute(CommandIntent.Navigate, address, null, Cut(Budget),
                    CancellationToken.None);
                if (navigated == null || navigated.Status != ProviderOperationStatus.Completed)
                    throw new InvalidOperationException("the loopback page did not load: "
                        + (navigated == null ? "no answer" : navigated.Status + " " + navigated.ProviderCode));
            }
            catch (Exception setup)
            {
                try { Dispose(); }
                catch (Exception cleanup) { throw new AggregateException("loopback page setup and cleanup failed", setup, cleanup); }
                throw;
            }
        }

        internal ChromeProvider Provider { get; }
        internal IProviderPage Page { get; private set; }
        internal JobLaunchedChrome Launcher { get { return _launcher; } }
        internal DevToolsRelay Relay { get { return _relayed == null ? null : _relayed.Relay; } }

        internal static MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound);
        }

        //◆ Invariant:    Every cleanup step is attempted; their failures are thrown together after the last one.
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var failures = new List<Exception>();
            ProviderCloseOutcome retired = null;
            try
            {
                for (int pass = 0; pass < RetirePasses; pass++)
                {
                    retired = Provider.Retire(null, null, Cut(pass == 0 ? Budget : PassBudget), CancellationToken.None);
                    if (retired.Status == ProviderStatus.Done && retired.CallbacksStillRunning == 0) break;
                    if (retired.Status == ProviderStatus.Failed || retired.Status == ProviderStatus.Closed) break;
                    Thread.Sleep(100);
                }
                if (retired == null || retired.Status != ProviderStatus.Done || retired.CallbacksStillRunning != 0)
                    throw new InvalidOperationException("provider retirement answered " + (retired == null ? "nothing" : retired.Status + " with "
                        + retired.CallbacksStillRunning + " callbacks") + " (" + Diagnosis() + ")");
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                RetireOwnedStatus job = _launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None).Status;
                if (job != RetireOwnedStatus.Retired) throw new InvalidOperationException("Job retirement answered " + job);
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (_launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                if (_launcher.ActiveProcesses() != 0) throw new InvalidOperationException("Job members are still active");
            }
            catch (Exception failure) { failures.Add(failure); }
            if (failures.Count == 0)
            {
                try
                {
                    ImmutableArray<BrowserProfileCleanup> after = Provider.RemoveOwnedProfiles();
                    if (after.IsDefault) throw new InvalidOperationException("owned profile cleanup answered nothing");
                    foreach (BrowserProfileCleanup leaf in after)
                        if (leaf == null || leaf.Status != BrowserProfileCleanupStatus.Removed
                            && leaf.Status != BrowserProfileCleanupStatus.AlreadyAbsent
                            && leaf.Status != BrowserProfileCleanupStatus.Retained)
                            failures.Add(new InvalidOperationException("an owned profile leaf never settled"));
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            try { _launcher.Dispose(); }
            catch (Exception failure) { failures.Add(failure); }
            if (_relayed != null)
                try { _relayed.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            if (failures.Count != 0) throw new AggregateException("loopback provider cleanup failed", failures);
        }

        private string Diagnosis()
        {
            try { return Provider.ReadRetirementDiagnosis(); }
            catch (Exception unread) { return "diagnosis unread: " + unread.Message; }
        }
    }

    //◆ Precondition: Keep real Chrome provider startup sequential within one testhost because its SDK mutates
    //◆               process-global environment.
    [CollectionDefinition(Name)]
    public sealed class RealChromeProviderCases
    {
        internal const string Name = "page-lifecycle real Chrome provider";
    }
}
