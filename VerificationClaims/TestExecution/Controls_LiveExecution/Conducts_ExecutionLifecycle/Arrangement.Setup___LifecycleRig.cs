// ◆ The ExecutionLifecycle under test with one scripted substitute per collaborator protocol, the WakeClock, the real
//   wake Lifetimes, one shared call journal, bounded rendezvous holds and owned case threads with their cleanup.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    // [Constraint] Logical time only: every reading and wake moves by the case's own Advance and Deliver. Real time is
    //   used solely by the watchdog that bounds each hold and each case thread, so a lifecycle that parks fails its
    //   case by name; Dispose releases every hold first and then joins every case thread, preserving the primary
    //   failure.
    internal sealed class LifecycleRig : IDisposable
    {
        internal static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        internal static readonly TimeSpan Duration = TimeSpan.FromMinutes(20);
        internal static readonly TimeSpan CallBound = TimeSpan.FromSeconds(30);
        internal const string Holder = "live-host-1";
        internal const string Invocation = "invocation-1";
        internal const string Domain = "mega-clock-test";

        private readonly List<Hold> _holds = new List<Hold>();
        private readonly List<CaseThread> _threads = new List<CaseThread>();

        internal LifecycleRig()
        {
            Clock = new WakeClock();
            Journal = new CallJournal();
            Lines = new ScriptedLines(Journal);
            Authority = new ScriptedAuthority(Journal);
            Record = new ScriptedRecord(Journal);
            Policy = new ScriptedPolicy(Journal);
            Browser = new ScriptedBrowser(Journal, Clock);
            Capture = new ScriptedCapture(Journal);
            Obligations = new ScriptedObligations(Journal);
            Processes = new ScriptedProcesses(Journal);
            Host = new ScriptedHost(Journal, Clock);
            Stop = new RecordingStop(Journal);
            Deadline = new ExecutionDeadline(Clock);
            Progress = new OwedEndingProgress(Clock);
            Run = new ExecutionLifecycle(Lines, Authority, Record, Record, Record, Policy, Browser, Browser, Capture, Obligations, Obligations, Processes, Processes, Host, Deadline, Progress, Holder, Clock, PageBudget, WorkBudget);
        }

        internal WakeClock Clock { get; }
        internal CallJournal Journal { get; }
        internal ScriptedLines Lines { get; }
        internal ScriptedAuthority Authority { get; }
        internal ScriptedRecord Record { get; }
        internal ScriptedPolicy Policy { get; }
        internal ScriptedBrowser Browser { get; }
        internal ScriptedCapture Capture { get; }
        internal ScriptedObligations Obligations { get; }
        internal ScriptedProcesses Processes { get; }
        internal ScriptedHost Host { get; }
        internal RecordingStop Stop { get; }
        internal ExecutionDeadline Deadline { get; }
        internal OwedEndingProgress Progress { get; }
        internal ExecutionLifecycle Run { get; }
        internal ExecutionReadPageBudget PageBudget { get; } = new ExecutionReadPageBudget(128, 64 * 1024);
        internal ExecutionReadWorkBudget WorkBudget { get; } = new ExecutionReadWorkBudget(1024 * 1024, 64);

        // [Constraint] the binding the scripted record's BindInvocation derives, built here without a journaled call.
        internal ExecutionBinding Binding { get { return new ExecutionBinding(ScriptedRecord.Root, "exec-" + Invocation, "act-" + Invocation); } }

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(Clock.GetTimestamp(), CallBound);
        }

        internal static ProcessRef Runner()
        {
            return new ProcessRef(4242, new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.Zero), new OwnedScope("runner", OwnedScopeKind.SharedWorker));
        }

        internal RunActivationRequest Activation(RunnerPredecessor predecessor = null, ExternalReferences references = null)
        {
            return new RunActivationRequest(Invocation, references ?? new ExternalReferences("run-1", "test-1", "attempt-1"), false, Duration, false, 4, Runner(),
                predecessor ?? new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null), Cut());
        }

        // [Constraint] a healthy startup to Admitting, asserted; the case's own scripts apply from here.
        internal RunActivationAnswer Admit()
        {
            RunActivationAnswer answer = Run.Activate(Activation(), Stop, CancellationToken.None);
            Assert.Equal(RunActivationStatus.Activated, answer.Status);
            return answer;
        }

        internal ExecuteRequest Line(string requestId)
        {
            var line = new AuthoredLine("line-" + requestId, 1, "click", CommandIntent.ActivateTarget, WaitIntent.NotAWait, null, "#go", "", ImmutableArray<string>.Empty, "group", "page", ImmutableArray.Create("click", "#go"), null, BrowserReadSelection.None);
            return new ExecuteRequest(Binding, requestId, line);
        }

        internal EndAnswer End()
        {
            return Run.End(new EndRequest(Binding, "end-1", Cut()), CancellationToken.None);
        }

        internal ReleaseAnswer AwaitRelease(string terminalIdentity)
        {
            return Run.AwaitRelease(new AwaitReleaseRequest(Binding, terminalIdentity, Cut()), CancellationToken.None);
        }

        // [Constraint] advances logical time and delivers every due wake on the calling thread.
        internal void AdvanceAndDeliver(TimeSpan by)
        {
            Clock.Advance(by);
            Clock.Deliver();
        }

        // [Constraint] the lapse of the held execution cut, delivered: the deadline callback runs here.
        internal void Lapse()
        {
            AdvanceAndDeliver(Duration);
        }

        // [Constraint] one OwedEndingProgress wake-up at its longest backoff, delivered here.
        internal void Wake()
        {
            AdvanceAndDeliver(TimeSpan.FromSeconds(60));
        }

        internal ObservationTime Observed()
        {
            long now = Clock.GetTimestamp();
            return new ObservationTime(Domain, false, 0, ObservedDuration.ToPersistedUnits(now, Clock.TimestampFrequency), Disposition.Observed, Clock.GetUtcNow(), Clock.GetUtcNow(), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal Hold NewHold(string name)
        {
            var hold = new Hold(name);
            lock (_holds) _holds.Add(hold);
            return hold;
        }

        internal CaseThread Start(Action action)
        {
            var thread = new CaseThread(action);
            lock (_threads) _threads.Add(thread);
            return thread;
        }

        // [Constraint] a call on its own case thread, joined under the watchdog; its answer is returned.
        internal T Watched<T>(Func<T> call)
        {
            T answer = default(T);
            CaseThread thread = Start(() => answer = call());
            Assert.True(thread.Join(Watchdog), "the call did not answer within the test's watchdog");
            return answer;
        }

        public void Dispose()
        {
            Hold[] holds;
            lock (_holds) holds = _holds.ToArray();
            foreach (Hold hold in holds) hold.Release();
            CaseThread[] threads;
            lock (_threads) threads = _threads.ToArray();
            var stuck = new List<string>();
            foreach (CaseThread thread in threads)
            {
                if (!thread.JoinQuietly(Watchdog)) stuck.Add("a case thread did not finish");
            }
            if (stuck.Count > 0) throw new InvalidOperationException(string.Join("; ", stuck));
        }
    }

    // [Constraint] every substitute call in arrival order, as "Operation" or "Operation:detail", from any thread.
    internal sealed class CallJournal
    {
        private readonly object _gate = new object();
        private readonly List<string> _calls = new List<string>();

        internal void Add(string call)
        {
            lock (_gate) _calls.Add(call);
        }

        internal string[] Calls()
        {
            lock (_gate) return _calls.ToArray();
        }

        internal int Count(string call)
        {
            int count = 0;
            foreach (string seen in Calls())
            {
                if (seen == call) count++;
            }
            return count;
        }

        internal int First(string call)
        {
            string[] calls = Calls();
            for (int i = 0; i < calls.Length; i++)
            {
                if (calls[i] == call) return i;
            }
            return -1;
        }

        internal int Last(string call)
        {
            string[] calls = Calls();
            for (int i = calls.Length - 1; i >= 0; i--)
            {
                if (calls[i] == call) return i;
            }
            return -1;
        }

        // [Constraint] the calls made from `from` on (an index taken earlier).
        internal string[] Since(int from)
        {
            string[] calls = Calls();
            var since = new List<string>();
            for (int i = from; i < calls.Length; i++) since.Add(calls[i]);
            return since.ToArray();
        }

        // [Constraint] whether `calls` occur in `journal` in this order (other calls may come between).
        internal static bool InOrder(string[] journal, params string[] calls)
        {
            int at = -1;
            foreach (string call in calls)
            {
                int next = Array.IndexOf(journal, call, at + 1);
                if (next < 0) return false;
                at = next;
            }
            return true;
        }

        internal int Mark()
        {
            lock (_gate) return _calls.Count;
        }
    }

    // [Constraint] a rendezvous on one substitute call: the call announces Entered and parks until Release (or the
    //   watchdog, which fails the call loudly instead of parking forever). Released holds let every later call pass.
    internal sealed class Hold
    {
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(false);

        internal Hold(string name) { Name = name; }

        internal string Name { get; }

        internal void Pass()
        {
            _entered.Set();
            if (!_released.Wait(LifecycleRig.Watchdog)) throw new TimeoutException("hold " + Name + " was never released");
        }

        internal bool AwaitEntered()
        {
            return _entered.Wait(LifecycleRig.Watchdog);
        }

        internal bool HasEntered { get { return _entered.IsSet; } }

        internal void Release()
        {
            _released.Set();
        }
    }

    // [Constraint] a case thread whose exception is kept and rethrown on its join.
    internal sealed class CaseThread
    {
        private readonly Thread _thread;
        private Exception _failure;

        internal CaseThread(Action action)
        {
            _thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception failure) { _failure = failure; }
            }) { IsBackground = true };
            _thread.Start();
        }

        internal bool Join(TimeSpan within)
        {
            bool joined = _thread.Join(within);
            if (joined && _failure != null) throw new InvalidOperationException("a case thread failed", _failure);
            return joined;
        }

        internal bool JoinQuietly(TimeSpan within)
        {
            return _thread.Join(within);
        }
    }
}
