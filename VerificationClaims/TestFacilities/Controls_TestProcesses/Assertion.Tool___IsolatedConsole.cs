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
                    if (!launch.IsCompleted && !launch.Wait(BoundMs + 20000))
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

        public void Dispose()
        {
            if (!_retain) Directory.Delete(_root, true);
        }
    }
}
