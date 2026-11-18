//◆ Scope: Compose real page lifecycle and operation owners with controlled ports, pattern boundaries and held calls.
using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class PageLifecycleWorld : IDisposable
    {
        internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(30);
        internal static readonly BrowserLaunchTerms Launch = new BrowserLaunchTerms(@"C:\scripted\chrome.exe", @"C:\scripted\profiles", 1280, 720);

        internal PageLifecycleWorld(ITextPatternMatch patterns = null)
        {
            Clock = new ArmedTimerClock();
            Log = new CallLog();
            Chrome = new ScriptedChromeProvider(Log);
            Host = new ScriptedHostObservation(Clock);
            Record = new ScriptedEffectAuthorization();
            Processes = new ScriptedOwnedProcessControl(Clock);
            Frames = new ScriptedFrameStream();
            Operations = new OutstandingOperations(Clock);
            Binding = new ExecutionBinding(new StorageRoot("root-1"), "exec-1", "activation-1");
            Scope = new OwnedScope("scope-1", OwnedScopeKind.Execution);
            var table = new PageTable();
            var losses = new BoundaryLosses();
            Cleanup = new BrowserRetirement(Processes, Chrome, Operations, table, losses, Host, Clock);
            Patterns = patterns ?? new TextPatternMatch();
            Pages = new PageLifecycle(Host, Frames, Chrome, Patterns, Record, Operations, Cleanup, table, losses, Launch, Clock);
        }

        internal ArmedTimerClock Clock { get; }
        internal CallLog Log { get; }
        internal ITextPatternMatch Patterns { get; }
        internal ScriptedChromeProvider Chrome { get; }
        internal ScriptedHostObservation Host { get; }
        internal ScriptedEffectAuthorization Record { get; }
        internal ScriptedOwnedProcessControl Processes { get; }
        internal ScriptedFrameStream Frames { get; }
        internal OutstandingOperations Operations { get; }
        internal PageLifecycle Pages { get; }
        internal BrowserRetirement Cleanup { get; }
        internal ExecutionBinding Binding { get; }
        internal OwnedScope Scope { get; }

        internal MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(Clock.GetTimestamp(), bound);
        }

        internal EffectAttempt Attempt(string id)
        {
            return new EffectAttempt(new CommandReference(Binding.ExecutionId, "adm-" + id, 1), id, EffectReason.First, null);
        }

        internal void ActivateFrames()
        {
            Frames.Reading = new FrameSubscriptionReading(FrameSubscriptionStatus.Active, new FrameBounds(200000, 1280, 720, TimeSpan.FromMilliseconds(200), 60));
        }

        internal EstablishSessionRequest Establish(TimeSpan bound)
        {
            return new EstablishSessionRequest(Binding, Scope, "https://start.example/login", Attempt("establish"), Cut(bound));
        }

        internal SessionRef Established()
        {
            SessionAnswer answer = Pages.EstablishSession(Establish(Budget), CancellationToken.None);
            if (answer.Status != SessionStatus.Established) throw new InvalidOperationException("arrangement establishment answered " + answer.Status);
            return answer.Session;
        }

        internal PerformRequest Action(SessionRef session, CommandIntent intent, string target, string value, string attempt, TimeSpan bound)
        {
            return new PerformRequest(session, intent, target, value, ImmutableArray<string>.Empty, Attempt(attempt), TimeSpan.FromMilliseconds(100), Cut(bound), BrowserReadSelection.None);
        }

        internal PerformRequest Read(SessionRef session, CommandIntent intent, string target, ImmutableArray<string> expected, TimeSpan interval, TimeSpan bound)
        {
            return new PerformRequest(session, intent, target, null, expected, null, interval, Cut(bound), intent == CommandIntent.VerifyCollection ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "row", ImmutableArray.Create("Column")) : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : BrowserReadSelection.None);
        }

        internal PerformRequest Getter(SessionRef session, string target, BrowserReadSelection selection,
            TimeSpan bound)
        {
            return new PerformRequest(session, CommandIntent.ObserveValue, target, null,
                ImmutableArray<string>.Empty, null, TimeSpan.Zero, Cut(bound), selection, true);
        }

        internal PerformRequest SingleVerification(SessionRef session, string target,
            ImmutableArray<string> expected, TimeSpan bound, MatchRule match = MatchRule.OrdinalEquals,
            bool negated = false, BrowserReadSelection selection = null)
        {
            return new PerformRequest(session, CommandIntent.VerifyProperty, target, null, expected, null,
                TimeSpan.Zero, Cut(bound),
                selection ?? new BrowserReadSelection(BrowserReadKind.TextContent, null, null,
                    ImmutableArray<string>.Empty),
                true, match, negated);
        }

        internal RetireBrowserRequest Retire(TimeSpan bound)
        {
            return new RetireBrowserRequest(Binding, Scope, Cut(bound));
        }

        public void Dispose()
        {
            Chrome.AllowPageCleanup();
            Chrome.OnRetire = null;
            Chrome.OnReadBrowserLaunchContainment = null;
            Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
            Chrome.Containment = BrowserLaunchContainment.Contained;
            Processes.OnRetire = null;
            Host.ThrowOnRead = false;
            Host.Unreadable = null;
            Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            do
            {
                Clock.Advance(TimeSpan.FromMilliseconds(100));
                BrowserRetireAnswer retired = Cleanup.Retire(Cut(Budget), CancellationToken.None);
                if (retired.Status == BrowserRetireStatus.Retired) return;
            } while (DateTime.UtcNow < deadline);
            throw new InvalidOperationException("controlled browser activity did not join at arrangement cleanup");
        }
    }

    //◆ Scope:
    //◆   Covers:     Per-case teardown only.
    //◆   Excludes:   Shared mutable worlds, assertions or fixture deletion as product retirement proof.
    internal sealed class PageLifecycleCaseResources : IDisposable
    {
        private readonly List<PageLifecycleWorld> _worlds = new List<PageLifecycleWorld>();
        internal PageLifecycleWorld World(ITextPatternMatch patterns = null)
        {
            var world = new PageLifecycleWorld(patterns);
            _worlds.Add(world);
            return world;
        }
        public void Dispose()
        {
            var failures = new List<Exception>();
            foreach (PageLifecycleWorld world in _worlds)
            {
                try { world.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count != 0) throw new AggregateException("controlled browser arrangement cleanup failed", failures);
        }
    }

    //◆ Scope: Observe actual engine decisions and withdraw once at a chosen completed decision boundary.
    internal sealed class ControlledPatternMatch : ITextPatternMatch
    {
        private readonly TextPatternMatch _engine = new TextPatternMatch();
        private readonly List<string> _decisions = new List<string>();
        internal Action AfterNextDecision { get; set; }
        internal string[] Decisions { get { return _decisions.ToArray(); } }
        public bool IsValid(string pattern) { return _engine.IsValid(pattern); }
        public TextPatternDecision Decide(string pattern, string observed, TimeSpan remaining)
        {
            _decisions.Add(pattern);
            TextPatternDecision answer = _engine.Decide(pattern, observed, remaining);
            Action after = AfterNextDecision;
            AfterNextDecision = null;
            if (after != null) after();
            return answer;
        }
    }

    //◆ Invariant:    Entry signals before waiting. Release or admitted token withdrawal ends the hold under a real
    //◆               watchdog.
    internal sealed class Hold
    {
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(false);
        private int _enteredOn;

        internal bool Enter(CancellationToken token, bool endOnCancellation)
        {
            Interlocked.Exchange(ref _enteredOn, Thread.CurrentThread.ManagedThreadId);
            _entered.Set();
            if (endOnCancellation)
            {
                int which = WaitHandle.WaitAny(new[] { _released.WaitHandle, token.WaitHandle }, ArmedTimerClock.Watchdog);
                if (which == WaitHandle.WaitTimeout) throw new TimeoutException("held call was never released");
                return which == 1;
            }
            if (!_released.Wait(ArmedTimerClock.Watchdog)) throw new TimeoutException("held call was never released");
            return false;
        }

        //◆ Invariant:    On watchdog expiry report elapsed time and the case’s optional observed state. Diagnostic
        //◆               description cannot change the wait or replace its failure.
        internal void AwaitEntered(Func<string> seen = null)
        {
            var elapsed = Stopwatch.StartNew();
            if (_entered.Wait(ArmedTimerClock.Watchdog)) return;
            string detail = "";
            if (seen != null)
            {
                try
                {
                    detail = "; " + seen();
                }
                catch (Exception)
                {
                    detail = "; the case's description itself threw";
                }
            }
            throw new TimeoutException("the held call was never entered after " + elapsed.Elapsed.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture) + " s" + detail);
        }

        internal bool Entered { get { return _entered.IsSet; } }
        internal int EnteredOn { get { return Volatile.Read(ref _enteredOn); } }

        internal void Release()
        {
            _released.Set();
        }
    }

    //◆ Invariant:    Each background subject call owns a thread. Bounded Result rethrows its original exception.
    internal sealed class Background<T>
    {
        private readonly Thread _thread;
        private T _result;
        private Exception _failure;

        internal Background(Func<T> call)
        {
            _thread = new Thread(() =>
            {
                try
                {
                    _result = call();
                }
                catch (Exception failure)
                {
                    _failure = failure;
                }
            }) { IsBackground = true };
            _thread.Start();
        }

        internal bool Finished { get { return !_thread.IsAlive; } }

        internal T Result()
        {
            if (!_thread.Join(ArmedTimerClock.Watchdog)) throw new TimeoutException("the subject call did not return within the watchdog");
            if (_failure != null) throw new InvalidOperationException("the subject call threw", _failure);
            return _result;
        }
    }
}
