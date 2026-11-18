//◆ Scope: Calibrates native console ownership, shared refusal and confirmed held-descendant containment.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Mega.Tests.TestFacilities.Controls_TestProcesses
{
    //◆ Precondition: Select these controls explicitly on the run owner's native console route.
    public sealed class IsolatedConsoleToolTest : IDisposable
    {
        private const int BoundMs = 30000;
        private readonly string _root = Path.Combine(Path.GetTempPath(), "mega-tc-" + Guid.NewGuid().ToString("N"));
        private bool _retain;

        public IsolatedConsoleToolTest()
        {
            Directory.CreateDirectory(_root);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the facility's own report vector be the child.
        //◇   Because:    The child then reads, from the console it was started on, the code pages the launcher set
        //◇               and the launcher as the one other process there.
        [Fact]
        public void Own_SetsTheConsoleItAloneIsOnToTheCodePage_AndStartsTheChildOnThatConsole()
        {
            try
            {
                string outer = Path.Combine(_root, "outer.txt"), probe = Path.Combine(_root, "probe.txt");

                JobLaunchResult launch = IsolatedConsole.RunOnFreshConsole("own 65001 " + JobLaunch.Quote(outer) + " " + JobLaunch.Quote(IsolatedConsole.ExecutablePath) + " report " + JobLaunch.Quote(probe), _root, BoundMs);

                Assert.True(launch.NormalCompletion, launch.Describe());
                Assert.Equal(0, launch.ExitCode);
                Dictionary<string, string> launcher = IsolatedConsole.ReadReport(outer);
                Dictionary<string, string> child = IsolatedConsole.ReadReport(probe);
                ConsoleStanding start = ConsoleStanding.Parse(launcher["start"]);
                Assert.True(start.Attached && start.Clients.Length == 0, "the launcher's fresh console was not its alone: " + launcher["start"]);
                Assert.Equal("attached 65001 65001 -", launcher["set"]);
                Assert.Equal(launcher["child"], File.ReadAllText(IsolatedConsole.ChildFile(outer)).Trim());
                Assert.Equal(launcher["child"].Split(' ')[0], child["pid"]);
                Assert.Equal("0", launcher["child-exit"]);
                ConsoleStanding probed = ConsoleStanding.Parse(child["standing"]);
                Assert.True(probed.Attached, child["standing"]);
                Assert.Equal(65001, probed.InputCodePage);
                Assert.Equal(65001, probed.OutputCodePage);
                Assert.Equal(new[] { int.Parse(launcher["pid"], CultureInfo.InvariantCulture) }, probed.Clients);
                Assert.Equal("attached 65001 65001 -", launcher["end"]);
            }
            catch (Exception failure)
            {
                _retain = true;
                throw new AggregateException("console ownership calibration failed; retained " + _root, failure);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Nest a second launcher asking for another code page on the first one's console.
        //◇   Because:    The outer launcher's end reading then shows whether the refused inner one changed the
        //◇               console it did not own.
        [Fact]
        public void Own_OnAConsoleAnotherProcessIsOn_RefusesBeforeAnyChange_AndStartsNothing()
        {
            try
            {
                string outer = Path.Combine(_root, "outer.txt"), inner = Path.Combine(_root, "inner.txt"), probe = Path.Combine(_root, "probe.txt");
                string image = JobLaunch.Quote(IsolatedConsole.ExecutablePath);

                JobLaunchResult launch = IsolatedConsole.RunOnFreshConsole("own 65001 " + JobLaunch.Quote(outer) + " " + image + " own 437 " + JobLaunch.Quote(inner) + " " + image + " report " + JobLaunch.Quote(probe), _root, BoundMs);

                Assert.True(launch.NormalCompletion, launch.Describe());
                Assert.Equal(IsolatedConsole.Refused, launch.ExitCode);
                Dictionary<string, string> launcher = IsolatedConsole.ReadReport(outer);
                Dictionary<string, string> refused = IsolatedConsole.ReadReport(inner);
                Assert.Equal("the console is not this process's alone", refused["refused"]);
                Assert.Equal("attached 65001 65001 " + launcher["pid"], refused["start"]);
                Assert.False(refused.ContainsKey("set"), "the refusing launcher set a code page");
                Assert.False(File.Exists(IsolatedConsole.ChildFile(inner)), "the refusing launcher named a child");
                Assert.False(File.Exists(probe), "the refusing launcher started its child");
                Assert.Equal(IsolatedConsole.Refused.ToString(CultureInfo.InvariantCulture), launcher["child-exit"]);
                Assert.Equal("attached 65001 65001 -", launcher["end"]);
            }
            catch (Exception failure)
            {
                _retain = true;
                throw new AggregateException("shared-console calibration failed; retained " + _root, failure);
            }
        }

        //◆ Scope: A positively held child survives until the console launch's bound, then the owned Job contains it.
        [Fact]
        public void RunOnFreshConsole_ReportsTimeoutAndConfirmedContainment_OfItsPositivelyHeldDescendant()
        {
            string outer = Path.Combine(_root, "held-outer.txt"), ready = Path.Combine(_root, "held-ready.txt");
            string eventName = "Local\\mega-console-" + Guid.NewGuid().ToString("N");
            var failures = new List<Exception>();
            Process child = null;
            using (var release = new EventWaitHandle(false, EventResetMode.ManualReset, eventName))
            {
                Task<JobLaunchResult> launch = Task.Factory.StartNew(() => IsolatedConsole.RunOnFreshConsole(
                    "own 65001 " + JobLaunch.Quote(outer) + " " + JobLaunch.Quote(IsolatedConsole.ExecutablePath)
                        + " hold " + JobLaunch.Quote(ready) + " " + JobLaunch.Quote(eventName), _root, BoundMs),
                    TaskCreationOptions.LongRunning);
                try
                {
                    var appeared = Stopwatch.StartNew();
                    string childFile = IsolatedConsole.ChildFile(outer);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Observe both complete rename-published files before comparing identities.
                    //◇   Because:    The unsuspended child can announce readiness before its parent publishes .child.
                    while (!File.Exists(ready) || !File.Exists(childFile))
                    {
                        Assert.False(launch.IsCompleted, "the launcher ended before both held-child identities were published");
                        Assert.True(appeared.ElapsedMilliseconds < BoundMs, "the held child and launcher did not both publish their identities");
                        Thread.Sleep(10);
                    }
                    Dictionary<string, string> identity = IsolatedConsole.ReadReport(ready);
                    Assert.Equal(2, identity.Count);
                    child = Process.GetProcessById(int.Parse(identity["pid"], CultureInfo.InvariantCulture));
                    IntPtr pinned = child.Handle;
                    Assert.NotEqual(IntPtr.Zero, pinned);
                    Assert.Equal(long.Parse(identity["created"], CultureInfo.InvariantCulture),
                        child.StartTime.ToUniversalTime().Ticks);
                    Assert.False(child.WaitForExit(0), "the positively held child was already exited");
                    string[] named = File.ReadAllText(childFile).Trim().Split(' ');
                    Assert.Equal(2, named.Length);
                    Assert.Equal(identity["pid"], named[0]);
                    Assert.Equal(identity["created"], named[1]);

                    JobLaunchResult ended = launch.GetAwaiter().GetResult();
                    Assert.True(ended.TimedOut && ended.ForcedCleanup && ended.CleanupConfirmed, ended.Describe());
                    Assert.True(ended.RootExitEstablished && ended.TotalProcesses >= 2, ended.Describe());
                    Assert.False(ended.NormalCompletion, ended.Describe());
                    Assert.Null(ended.Unestablished);
                    Assert.True(child.WaitForExit(5000), "the exact pinned descendant did not exit after Job cleanup");
                }
                catch (Exception failure) { failures.Add(failure); }
                try { release.Set(); }
                catch (Exception cleanup) { failures.Add(cleanup); }
                try
                {
                    if (!launch.Wait(BoundMs + 20000))
                        throw new InvalidOperationException("the console launch did not end within its cleanup bound");
                }
                catch (Exception cleanup) { failures.Add(cleanup); }
                try
                {
                    if (child != null && !child.WaitForExit(5000))
                        throw new InvalidOperationException("the pinned held child is still unjoined");
                }
                catch (Exception cleanup) { failures.Add(cleanup); }
                finally { if (child != null) child.Dispose(); }
            }
            if (failures.Count != 0)
            {
                _retain = true;
                throw new AggregateException("held-console calibration failed; retained " + _root, failures);
            }
        }

        //◆ Scope: After exact root exit, fresh mode owns the remaining Job lifetime within one cut; ordinary mode
        //◆        treats the same held child as a leftover. The released arm must progress before the cut.
        [Fact]
        public void RunOnFreshConsole_AfterRootExit_WaitsForChildExitWithinTheOriginalCut_WhileOrdinaryRunForcesTheHeldChild()
        {
            try
            {
                PostRootChild(freshConsole: true, releaseBeforeCut: false);
                PostRootChild(freshConsole: true, releaseBeforeCut: true);
                PostRootChild(freshConsole: false, releaseBeforeCut: false);
            }
            catch (Exception failure)
            {
                _retain = true;
                throw new AggregateException("post-root console calibration failed; retained " + _root, failure);
            }
        }

        private void PostRootChild(bool freshConsole, bool releaseBeforeCut)
        {
            const int CutMs = 12000;
            string arm = freshConsole ? (releaseBeforeCut ? "fresh-released" : "fresh-held") : "ordinary-held";
            string directory = Path.Combine(_root, arm);
            Directory.CreateDirectory(directory);
            string report = Path.Combine(directory, "root.txt"), ready = Path.Combine(directory, "child.txt");
            string token = Guid.NewGuid().ToString("N");
            string childEvent = "Local\\mega-console-child-" + token, rootEvent = "Local\\mega-console-root-" + token;
            var failures = new List<Exception>();
            Process root = null, child = null;
            using (var releaseChild = new EventWaitHandle(false, EventResetMode.ManualReset, childEvent))
            using (var exitRoot = new EventWaitHandle(false, EventResetMode.ManualReset, rootEvent))
            {
                string arguments = "leave-held " + JobLaunch.Quote(report) + " " + JobLaunch.Quote(ready)
                    + " " + JobLaunch.Quote(childEvent) + " " + JobLaunch.Quote(rootEvent);
                var age = Stopwatch.StartNew();
                Task<JobLaunchResult> launch = Task.Factory.StartNew(() => freshConsole
                    ? IsolatedConsole.RunOnFreshConsole(arguments, directory, CutMs)
                    : JobLaunch.Run(JobLaunch.Quote(IsolatedConsole.ExecutablePath) + " " + arguments, directory,
                        Path.Combine(directory, "ordinary.out"), Path.Combine(directory, "ordinary.err"),
                        CutMs, IntPtr.Zero), TaskCreationOptions.LongRunning);
                try
                {
                    string childFile = IsolatedConsole.ChildFile(report);
                    while (!File.Exists(report) || !File.Exists(childFile) || !File.Exists(ready))
                    {
                        Assert.False(launch.IsCompleted, arm + " ended before its complete identity reports");
                        Assert.True(age.ElapsedMilliseconds < CutMs, arm + " did not publish both identities");
                        Thread.Sleep(10);
                    }
                    Dictionary<string, string> parent = IsolatedConsole.ReadReport(report);
                    Dictionary<string, string> entered = IsolatedConsole.ReadReport(ready);
                    Assert.Equal(4, parent.Count);
                    Assert.Equal(2, entered.Count);
                    string[] named = File.ReadAllText(childFile).Trim().Split(' ');
                    Assert.Equal(2, named.Length);
                    Assert.Equal(parent["child"], string.Join(" ", named));
                    Assert.Equal(entered["pid"], named[0]);
                    Assert.Equal(entered["created"], named[1]);
                    root = Process.GetProcessById(int.Parse(parent["pid"], CultureInfo.InvariantCulture));
                    child = Process.GetProcessById(int.Parse(entered["pid"], CultureInfo.InvariantCulture));
                    Assert.NotEqual(IntPtr.Zero, root.Handle);
                    Assert.NotEqual(IntPtr.Zero, child.Handle);
                    Assert.Equal(long.Parse(parent["created"], CultureInfo.InvariantCulture),
                        root.StartTime.ToUniversalTime().Ticks);
                    Assert.Equal(long.Parse(entered["created"], CultureInfo.InvariantCulture),
                        child.StartTime.ToUniversalTime().Ticks);
                    Assert.False(root.WaitForExit(0), arm + " root escaped its exit gate");
                    Assert.False(child.WaitForExit(0), arm + " child was not positively held before root exit");

                    if (freshConsole && !releaseBeforeCut)
                    {
                        //◇ JustifyNonobviousChoice:
                        //◇   Choice:     Spend eight seconds of this call with the positively gated root still alive.
                        //◇   Because:    A new twelve-second post-root cut then exceeds the original cut plus the
                        //◇               owner's existing five-second cleanup confirmation allowance.
                        Assert.False(root.WaitForExit(8000), "the gated root exited during its hold");
                    }
                    Assert.False(launch.IsCompleted, arm + " ended while its root and child were held");
                    exitRoot.Set();
                    Assert.True(root.WaitForExit(Left(age, CutMs)), arm + " root did not exit after its gate opened");
                    Assert.Equal(0, root.ExitCode);
                    if (freshConsole)
                    {
                        Assert.False(child.WaitForExit(0), arm + " did not retain its living child after root exit");
                        Assert.False(launch.IsCompleted, arm + " answered before its held child ended or the cut");
                        if (releaseBeforeCut)
                        {
                            Assert.True(age.ElapsedMilliseconds < CutMs / 2, "no early-release opportunity remained");
                            releaseChild.Set();
                            Assert.True(launch.Wait(Left(age, CutMs / 2)), "released child did not progress before half the original cut");
                        }
                        else
                            Assert.True(launch.Wait(Left(age, CutMs + 5000)), "post-root waiting restarted the original cut");
                    }
                    else
                    {
                        //◆ Invariant: Ordinary force may win the post-root observation race. The already established
                        //◆            held entry and the deciding exact-member census supply this arm's witness.
                        Assert.True(launch.Wait(Left(age, CutMs)), "ordinary leftover-child cleanup waited until the cut");
                    }

                    JobLaunchResult ended = launch.GetAwaiter().GetResult();
                    Assert.True(ended.RootExitEstablished && ended.ExitCode == 0 && ended.CleanupConfirmed, ended.Describe());
                    Assert.Equal(root.Id, ended.ChildPid);
                    Assert.Equal(root.StartTime.ToUniversalTime(), ended.ChildCreatedUtc);
                    Assert.Null(ended.Unestablished);
                    if (releaseBeforeCut)
                    {
                        Assert.True(ended.NormalCompletion, ended.Describe());
                        Assert.False(ended.TimedOut || ended.ForcedCleanup, ended.Describe());
                        Assert.True(ended.ElapsedMs < CutMs / 2, "released work waited instead of returning when it ended");
                    }
                    else
                    {
                        Assert.True(ended.ForcedCleanup && !ended.NormalCompletion, ended.Describe());
                        Assert.Equal(freshConsole, ended.TimedOut);
                        if (freshConsole)
                            Assert.True(ended.ElapsedMs >= CutMs, "fresh mode abandoned its still-live original cut");
                        else
                            Assert.Contains(ended.Members, member => member.Pid == child.Id
                                && member.CreatedUtc == child.StartTime.ToUniversalTime() && member.State == "live");
                    }
                    Assert.True(child.WaitForExit(5000), arm + " exact child did not join after completion");
                    if (releaseBeforeCut) Assert.Equal(0, child.ExitCode);
                }
                catch (Exception failure) { failures.Add(failure); }
                try { exitRoot.Set(); }
                catch (Exception cleanup) { failures.Add(cleanup); }
                try { releaseChild.Set(); }
                catch (Exception cleanup) { failures.Add(cleanup); }
                try
                {
                    if (!launch.Wait(CutMs + 20000))
                        throw new InvalidOperationException(arm + " launch remained unjoined after release");
                }
                catch (Exception cleanup) { failures.Add(cleanup); }
                try
                {
                    if (root != null && !root.WaitForExit(5000))
                        throw new InvalidOperationException(arm + " root remained unjoined");
                }
                catch (Exception cleanup) { failures.Add(cleanup); }
                try
                {
                    if (child != null && !child.WaitForExit(5000))
                        throw new InvalidOperationException(arm + " child remained unjoined");
                }
                catch (Exception cleanup) { failures.Add(cleanup); }
                try { if (root != null) root.Dispose(); }
                catch (Exception cleanup) { failures.Add(cleanup); }
                try { if (child != null) child.Dispose(); }
                catch (Exception cleanup) { failures.Add(cleanup); }
            }
            if (failures.Count != 0)
            {
                _retain = true;
                throw new AggregateException(arm + " post-root course failed; retained " + directory, failures);
            }
        }

        private static int Left(Stopwatch age, int boundMs)
        {
            return (int)Math.Max(0L, boundMs - age.ElapsedMilliseconds);
        }

        public void Dispose()
        {
            if (!_retain) Directory.Delete(_root, true);
        }
    }
}
