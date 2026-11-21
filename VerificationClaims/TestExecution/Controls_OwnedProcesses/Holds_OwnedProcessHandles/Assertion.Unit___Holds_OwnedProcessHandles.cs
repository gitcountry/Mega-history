//◆ Scope: Checks native launch, pin, termination and cleanup continuation through owned children and observed Jobs.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Scope:        NativeOwnedProcessesUnitTest covers registration and retirement. Outer test Jobs are watchdog
    //◆               containment, distinct from product-owned Jobs in OwnedJob cases.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use the owned Job’s observed completion as the termination discriminator.
    //◇   Because:    Normal Job completion distinguishes product termination from forced cleanup naming a left-running
    //◇               member.
    //◆ Duty:
    //◆   Actor:      The test arrangement
    //◆   Do:         Disposal releases and joins each started process; emergency kill fails the case. Every wait has a
    //◆               watchdog.
    public sealed class Holds_OwnedProcessHandlesUnitTest : System.IDisposable
    {
        private readonly OwnedProcessCase _case = new OwnedProcessCase();

        private const int KillExitCode = 137;
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private readonly List<ChildRoot> _roots = new List<ChildRoot>();
        private readonly List<Tuple<IProcessHost, PinnedProcess, Func<MonotonicCut>>> _pins = new List<Tuple<IProcessHost, PinnedProcess, Func<MonotonicCut>>>();
        private readonly List<Process> _watched = new List<Process>();
        private readonly List<IDisposable> _children = new List<IDisposable>();

        //◆ Scope:
        //◆   Covers:     A scripted exit-observation failure and a throw after real pin release cannot skip the later
        //◆               native pin; both original failures remain and the watched child exits with its own code.
        //◆   Excludes:   A throwing native kill and the watched Kill race. Their per-item cleanup is source-reviewed.
        [Fact]
        public void CaseCleanup_ReleasesAllPinsAndRetainsBothFailures_WhenObservationAndReleaseThrow()
        {
            var observer = new Holds_OwnedProcessHandlesUnitTest();
            var native = new NativeProcessHost(TimeProvider.System);
            var observationFailure = new InvalidOperationException("scripted exit observation failed");
            var releaseFailure = new InvalidOperationException("release completed before this injected failure");
            var scripted = new ScriptedProcessHost
            {
                OnObserveExit = (pin, cut, token) => throw observationFailure,
                OnRelease = pin => pin.Handle.Dispose()
            };
            PinnedProcess inert = observer.Track(scripted, scripted.NewProcess(), SystemCut);
            PinnedProcess first = null, second = null;
            ChildRoot firstRoot = null, secondRoot = null;
            var failures = new List<Exception>();
            void Finish(Action step)
            {
                try { step(); }
                catch (Exception error) { failures.Add(error); }
            }
            try
            {
                firstRoot = observer.Root("cleanup-first-");
                secondRoot = observer.Root("cleanup-second-");
                int throwOnce = 1;
                var throwingRelease = new RecordingProcessHost(native, null, () =>
                {
                    if (Interlocked.Exchange(ref throwOnce, 0) != 0) throw releaseFailure;
                });
                NativeLaunchOutcome firstLaunch = native.Create(LaunchedChild.WorkerSpec(firstRoot.Path),
                    SystemCut(), CancellationToken.None);
                Assert.Equal(NativeLaunchStatus.Created, firstLaunch.Status);
                first = observer.Track(throwingRelease, firstLaunch.Process, SystemCut);
                NativeLaunchOutcome secondLaunch = native.Create(LaunchedChild.WorkerSpec(secondRoot.Path),
                    SystemCut(), CancellationToken.None);
                Assert.Equal(NativeLaunchStatus.Created, secondLaunch.Status);
                second = observer.Track(native, secondLaunch.Process, SystemCut);
                using (Process watched = Process.GetProcessById(second.Pid))
                {
                    Assert.NotEqual(IntPtr.Zero, watched.Handle);
                    Assert.True(second.StartTime.HasValue);
                    Assert.Equal(second.StartTime.Value.UtcDateTime, watched.StartTime.ToUniversalTime());
                    Exception reported = Record.Exception(observer.Dispose);
                    Assert.True(inert.Handle.IsClosed, "an exit-observation failure skipped the exact pin release");
                    Assert.True(first.Handle.IsClosed, "the first real pin was never released");
                    Assert.True(second.Handle.IsClosed, "one cleanup failure skipped the later real pin");
                    Assert.True(watched.WaitForExit((int)Watchdog.TotalMilliseconds));
                    Assert.Equal(LaunchedChild.WorkerExitCode, watched.ExitCode);
                    Assert.Equal(1, scripted.Calls.Count(call => call.Name == "Release" && call.Pid == inert.Pid));
                    Assert.Single(throwingRelease.Released);
                    var combined = Assert.IsType<AggregateException>(reported).Flatten();
                    Assert.Equal(2, combined.InnerExceptions.Count);
                    Assert.Contains(combined.InnerExceptions, error => ReferenceEquals(error, observationFailure));
                    Assert.Contains(combined.InnerExceptions, error => ReferenceEquals(error, releaseFailure));
                }
            }
            catch (Exception error) { failures.Add(error); }
            finally
            {
                if (firstRoot != null && Directory.Exists(firstRoot.Path)) Finish(firstRoot.Release);
                if (secondRoot != null && Directory.Exists(secondRoot.Path)) Finish(secondRoot.Release);
                if (!inert.Handle.IsClosed) Finish(() => scripted.Release(inert));
                foreach (PinnedProcess pin in new[] { first, second })
                    if (pin != null && !pin.Handle.IsClosed)
                        Finish(() =>
                        {
                            try
                            {
                                NativeExitOutcome ended = AwaitExit(native, pin, SystemCut);
                                if (ended.Status != NativeExitStatus.Exited)
                                    throw new InvalidOperationException("the cleanup-control child did not end on release");
                            }
                            finally { native.Release(pin); }
                        });
                if (firstRoot != null) Finish(firstRoot.Dispose);
                if (secondRoot != null) Finish(secondRoot.Dispose);
            }
            if (failures.Count > 0) throw new AggregateException(failures);
        }

        //◆ Scope: A refused observer cannot adopt the child's cleanup; its real owner ends it with code 23.
        [Fact]
        public void Watch_RejectsWrongBirthWithoutAdoptingTheChildForCleanup()
        {
            var child = new OwnedChildSetup();
            _children.Add(child);
            using (Process actual = Process.GetProcessById(child.Pid))
            {
                Assert.NotEqual(IntPtr.Zero, actual.Handle);
                Assert.Equal(child.IndependentStartTime.UtcDateTime, actual.StartTime.ToUniversalTime());
                var observer = new Holds_OwnedProcessHandlesUnitTest();
                Exception primary = null, cleanup = null;
                try
                {
                    Assert.Throws<Xunit.Sdk.EqualException>(() => observer.Watch(new ProcessRef(child.Pid,
                        child.IndependentStartTime.AddTicks(1), null)));
                }
                catch (Exception failure) { primary = failure; }
                try { observer.Dispose(); }
                catch (Exception failure) { cleanup = failure; }
                if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
                if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
                Assert.False(actual.HasExited, "the refused observer ended the real owner's child: " + cleanup);
                Assert.Null(cleanup);
                JobLaunchResult finished = child.Finish();
                Assert.True(finished.NormalCompletion && finished.SingleProcess, finished.Describe());
                Assert.Equal(OwnedChildSetup.ExitCode, finished.ExitCode);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Calibrate with a listed handle, then exclude the same event through launcher and native host.
        //◇   Because:    The listed probe resets the parent's event. The unlisted launcher and native-host probes must
        //◇               each run while leaving that exact event armed.
        [Fact]
        public void Create_StartsTheImageInheritingNoHandle_WhereTheCalibratedWitnessSeesAListedOne()
        {
            using (var witness = new InheritanceWitness())
            {
                ChildRoot root = Root("probe-");
                string listed = Path.Combine(root.Path, "listed.txt"), created = Path.Combine(root.Path, "created.txt");
                witness.Arm();
                string command = ChildRoot.Quote(LaunchedChild.Executable) + " inherit-probe " + witness.Value + " " + ChildRoot.Quote(listed);
                JobLaunchResult calibration = JobLaunch.Run(command, root.Path, Path.Combine(root.Path, "stdout.txt"), Path.Combine(root.Path, "stderr.txt"), 60000, witness.Handle);
                Assert.True(calibration.NormalCompletion, calibration.Describe());
                Assert.StartsWith("reset=True", File.ReadAllText(listed));
                Assert.False(witness.StillArmed(), "the calibration child could not reset a listed inheritable handle");

                witness.Arm();
                string unlisted = Path.Combine(root.Path, "unlisted.txt");
                string unlistedCommand = ChildRoot.Quote(LaunchedChild.Executable) + " inherit-probe "
                    + witness.Value + " " + ChildRoot.Quote(unlisted);
                JobLaunchResult noExtraHandle = JobLaunch.Run(unlistedCommand, root.Path,
                    Path.Combine(root.Path, "unlisted-stdout.txt"), Path.Combine(root.Path, "unlisted-stderr.txt"),
                    60000, IntPtr.Zero);
                Assert.True(noExtraHandle.NormalCompletion, noExtraHandle.Describe());
                Assert.StartsWith("reset=", File.ReadAllText(unlisted));
                Assert.True(witness.StillArmed(), "the unlisted launcher child reset the parent's inheritable event");

                witness.Arm();
                var host = new NativeProcessHost(TimeProvider.System);
                var spec = new NativeLaunchSpec(LaunchedChild.Executable, ImmutableArray.Create("inherit-probe", witness.Value, created), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary);
                NativeLaunchOutcome outcome = host.Create(spec, SystemCut(), CancellationToken.None);
                Assert.Equal(NativeLaunchStatus.Created, outcome.Status);
                PinnedProcess pin = Track(host, outcome.Process, SystemCut);
                NativeExitOutcome ended = AwaitExit(host, pin, SystemCut);

                Assert.Equal(NativeExitStatus.Exited, ended.Status);
                Assert.Equal(0, ended.ExitCode);
                Assert.StartsWith("reset=", File.ReadAllText(created));
                Assert.True(witness.StillArmed(), "the created child reset the parent's inheritable event: it inherited the handle");
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run the console probe with privately piped launcher stdout and stderr.
        //◇   Because:    A parent-console attachment with private launcher pipes gives any leaked standard handle
        //◇               a concrete output destination.
        //◆ BoundInference:
        //◆   From:       Both probe markers, empty drains with no writers, and a two-process Job total.
        //◆   Warrants:   Neither reached write put bytes into the launcher pipes. The Job contained only the launcher
        //◆               and probe.
        //◆   LeavesOpen: The probe's own console attachment and activity outside this Job.
        [Fact]
        public void Create_GivesAConsoleChildNoStandardHandle_OfAParentWhoseOwnArePipes()
        {
            AssertNoStandardHandleReached("plain");
        }

        [Fact]
        public void CreateContained_GivesAConsoleRootNoStandardHandle_OfAParentWhoseOwnArePipes()
        {
            AssertNoStandardHandleReached("contained");
        }

        [Fact]
        public void LaunchIndependent_GivesTheConsoleWorkerNoStandardHandle_OfALauncherWhoseOwnArePipes()
        {
            AssertNoStandardHandleReached("independent");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Launch the process facility's console report vector from this test host, itself on a console.
        //◇   Because:    The child reads from inside which console it started on and who else is there, so an
        //◇               inherited console names this host and no console reads none 6.
        [Fact]
        public void Launch_AnOrdinaryConsoleChild_StartsOnTheLaunchersOwnConsole()
        {
            ConsoleStanding child = LaunchedConsole(ProcessContainment.None);

            Assert.True(child.Attached, child.Describe());
            Assert.Contains(Process.GetCurrentProcess().Id, child.Clients);
        }

        [Fact]
        public void Launch_AnOwnedJobConsoleRoot_StartsOnTheLaunchersOwnConsole()
        {
            ConsoleStanding root = LaunchedConsole(ProcessContainment.OwnedJob);

            Assert.True(root.Attached, root.Describe());
            Assert.Contains(Process.GetCurrentProcess().Id, root.Clients);
        }

        [Fact]
        public void Launch_ADetachedConsoleChild_StartsOnNoConsole()
        {
            Assert.Equal("none 6", LaunchedConsole(ProcessContainment.None, ConsoleAttachment.Detached).Describe());
        }

        [Fact]
        public void Launch_ADetachedOwnedJobConsoleRoot_StartsOnNoConsole()
        {
            Assert.Equal("none 6", LaunchedConsole(ProcessContainment.OwnedJob, ConsoleAttachment.Detached).Describe());
        }

        [Fact]
        public void LaunchIndependent_StartsTheConsoleWorkerOnNoConsole()
        {
            RequireOwnConsole();
            ChildRoot root = Root("console-");
            string report = Path.Combine(root.Path, "standing.txt");
            var composed = _case.Compose(new NativeProcessHost(TimeProvider.System), TimeProvider.System, IsolatedConsole.ExecutablePath);

            IndependentLaunchResult launched = composed.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("report", report), SystemCut()), CancellationToken.None);

            Assert.Equal(IndependentLaunchDisposition.Launched, launched.Disposition);
            Assert.Equal(AcquisitionRetirementStatus.Retired, composed.Quiesce());
            var waited = Stopwatch.StartNew();
            while (!File.Exists(report) && waited.Elapsed < Watchdog) Thread.Sleep(20);
            Assert.True(File.Exists(report), "the independent console worker reported nothing within the watchdog");
            Assert.Equal("none 6", ConsoleStanding.Parse(IsolatedConsole.ReadReport(report)["standing"]).Describe());
        }

        private ConsoleStanding LaunchedConsole(ProcessContainment containment)
        {
            return LaunchedConsole((scope, arguments) => new LaunchRequest(scope, IsolatedConsole.ExecutablePath, arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, containment, SystemCut()));
        }

        private ConsoleStanding LaunchedConsole(ProcessContainment containment, ConsoleAttachment console)
        {
            return LaunchedConsole((scope, arguments) => new LaunchRequest(scope, IsolatedConsole.ExecutablePath, arguments, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, containment, console, SystemCut()));
        }

        private ConsoleStanding LaunchedConsole(Func<OwnedScope, ImmutableArray<string>, LaunchRequest> requested)
        {
            RequireOwnConsole();
            ChildRoot root = Root("console-");
            string report = Path.Combine(root.Path, "standing.txt");
            var composed = _case.Compose(new NativeProcessHost(TimeProvider.System), TimeProvider.System);
            var scope = new OwnedScope("exec-console", OwnedScopeKind.Execution);

            LaunchResult launched = composed.Processes.Launch(requested(scope, ImmutableArray.Create("report", report)), CancellationToken.None);

            Assert.Equal(LaunchStatus.Launched, launched.Status);
            using (Microsoft.Win32.SafeHandles.SafeWaitHandle watched = LaunchedChild.OpenWithoutTerminate(launched.Process.Pid))
                Assert.Equal(0, LaunchedChild.ExitCodeWithin(watched, Watchdog));
            Assert.Equal(RetireOwnedStatus.Retired, composed.Processes.Retire(new RetireOwnedRequest(scope, SystemCut()), CancellationToken.None).Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, composed.Quiesce());
            return ConsoleStanding.Parse(IsolatedConsole.ReadReport(report)["standing"]);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Refuse before launching when this test host is on no console.
        //◇   Because:    A console child that inherits no console gets a new one with a window of its own.
        private static void RequireOwnConsole()
        {
            ConsoleStanding own = IsolatedConsole.Own();
            Assert.True(own.Attached, "this test host is on no console: " + own.Describe());
        }

        private void AssertNoStandardHandleReached(string course)
        {
            ChildRoot launcher = Root("launcher-"), probe = Root("stdio-");

            JobLaunchResult job = LaunchedChild.RunLauncher(launcher, "stdio-" + course, probe.Path);

            Dictionary<string, string> report = LaunchedChild.ReadReport(LaunchedChild.ReportOf(launcher));
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(0, job.ExitCode);
            Assert.Equal(2, job.TotalProcesses);
            Assert.False(job.ForcedCleanup);
            Assert.Equal("attached", report["console"]);
            if (course == "independent")
            {
                Assert.Equal("Launched", report["launch"]);
                Assert.Equal("Retired", report["acquisitions"]);
                Assert.Contains(report["exit"], new[] { "Exited", "Gone" });
            }
            else
            {
                Assert.Equal("Created", report["launch"]);
                Assert.Equal("Exited", report["exit"]);
            }
            if (course == "contained") Assert.Equal("Empty", report["containment"]);
            Assert.Equal("True", report["beforeOut"]);
            Assert.Equal("True", report["beforeErr"]);
            Assert.Equal("", report["out"]);
            Assert.Equal("", report["err"]);
            Assert.Equal("closed", report["outWriters"]);
            Assert.Equal("closed", report["errWriters"]);
        }

        [Fact]
        public void Create_PinsTheExactCreatedProcess_ByItsOwnStartTime()
        {
            ChildRoot root = Root("worker-");
            var host = new NativeProcessHost(TimeProvider.System);

            NativeLaunchOutcome outcome = host.Create(LaunchedChild.WorkerSpec(root.Path), SystemCut(), CancellationToken.None);

            Assert.Equal(NativeLaunchStatus.Created, outcome.Status);
            PinnedProcess pin = Track(host, outcome.Process, SystemCut);
            Assert.NotNull(pin.StartTime);
            int published;
            DateTimeOffset publishedStart;
            Assert.True(ChildRoot.ReadPublished(root.Path, Watchdog, out published, out publishedStart), "the worker published nothing");
            Assert.Equal(pin.Pid, published);
            Assert.Equal(publishedStart, pin.StartTime.Value);
            using (Process independent = Process.GetProcessById(pin.Pid)) Assert.Equal(independent.StartTime.ToUniversalTime(), pin.StartTime.Value.UtcDateTime);
            Assert.Equal(NativeExitStatus.StillRunning, host.ObserveExit(pin, SystemCut(), CancellationToken.None).Status);
            root.Release();
            NativeExitOutcome ended = AwaitExit(host, pin, SystemCut);
            Assert.Equal(NativeExitStatus.Exited, ended.Status);
            Assert.Equal(LaunchedChild.WorkerExitCode, ended.ExitCode);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Move the caller’s cut at the start-time check after creation.
        //◇   Because:    Create's checks read the clock in order: on entry, before CreateProcess, before the start-time
        //◇               read. The step lands on the third, so creation happened and only the identity read is refused.
        [Fact]
        public void Create_LapseOrWithdrawalBeforeTheStartTimeRead_KeepsTheUnidentifiedProcessOwnedAndKillable()
        {
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            Func<MonotonicCut> fresh = () => new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));

            ChildRoot lapsedRoot = Root("unidentified-");
            MonotonicCut cut = fresh();
            clock.LapseAt(clock.Reads + 3);
            NativeLaunchOutcome lapsed = host.Create(LaunchedChild.WorkerSpec(lapsedRoot.Path), cut, CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, lapsed.Status);
            PinnedProcess lapsedPin = Track(host, lapsed.Process, fresh);
            Assert.Null(lapsedPin.StartTime);
            AssertRunsAndDiesByKill(host, lapsedPin, lapsedRoot, fresh);

            using (var withdrawal = new CancellationTokenSource())
            {
                ChildRoot withdrawnRoot = Root("unidentified-");
                MonotonicCut live = fresh();
                clock.WithdrawAt(clock.Reads + 3, withdrawal);
                NativeLaunchOutcome withdrawn = host.Create(LaunchedChild.WorkerSpec(withdrawnRoot.Path), live, withdrawal.Token);
                Assert.Equal(NativeLaunchStatus.Created, withdrawn.Status);
                PinnedProcess withdrawnPin = Track(host, withdrawn.Process, fresh);
                Assert.Null(withdrawnPin.StartTime);
                AssertRunsAndDiesByKill(host, withdrawnPin, withdrawnRoot, fresh);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Stop between the handle open and the start-time read.
        //◇   Because:    Pin's checks read the clock before the open and before the start-time read; the step lands on
        //◇               the second. A healthy pin of the same live process is the control.
        [Fact]
        public void Pin_LapseOrWithdrawalBeforeTheStartTimeRead_AdoptsNothing_WhileAHealthyPinIdentifies()
        {
            using (var child = new OwnedChildSetup())
            using (var withdrawal = new CancellationTokenSource())
            {
                var clock = new SteppingClock();
                var host = new NativeProcessHost(clock);
                Func<MonotonicCut> fresh = () => new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));

                MonotonicCut cut = fresh();
                clock.LapseAt(clock.Reads + 2);
                Assert.Equal(NativePinStatus.Expired, host.Pin(child.Pid, cut, CancellationToken.None).Status);
                MonotonicCut live = fresh();
                clock.WithdrawAt(clock.Reads + 2, withdrawal);
                Assert.Equal(NativePinStatus.Cancelled, host.Pin(child.Pid, live, withdrawal.Token).Status);

                PinnedProcess healthy = host.Pin(child.Pid, fresh(), CancellationToken.None).Process;
                try
                {
                    Assert.NotNull(healthy);
                    Assert.Equal(child.IndependentStartTime, healthy.StartTime);
                    host.Release(healthy);
                    Assert.Equal(OwnedChildSetup.ExitCode, child.Finish().ExitCode);
                }
                finally { if (healthy != null && !healthy.Handle.IsClosed) host.Release(healthy); }
            }
        }

        [Fact]
        public void Pin_ForControl_KillsTheExactProcessThroughTheRetainedHandle()
        {
            var child = new OwnedChildSetup();
            _children.Add(child);
            var host = new NativeProcessHost(TimeProvider.System);
            PinnedProcess pin = Track(host, host.Pin(child.Pid, SystemCut(), CancellationToken.None).Process, SystemCut);
            Assert.Equal(child.IndependentStartTime, pin.StartTime);

            NativeExitOutcome killed = host.Terminate(pin, InterventionKind.Kill, SystemCut(), CancellationToken.None);

            Assert.Equal(NativeExitStatus.Exited, killed.Status);
            Assert.Equal(KillExitCode, killed.ExitCode);
            host.Release(pin);
            JobLaunchResult job = child.Join();
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(KillExitCode, job.ExitCode);
            Assert.False(job.ForcedCleanup);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a query-only DACL on a real worker.
        //◇   Because:    The same PID opens for query. Rejection when terminate rights are requested is about
        //◇               authority, not absence.
        [Fact]
        public void Pin_RefusesAProcessItCannotTerminate_AndLeavesItRunning()
        {
            var worker = new RestrictedChildSetup(RestrictedChildSetup.QueryOnly);
            _children.Add(worker);
            int published;
            DateTimeOffset publishedStart;
            Assert.True(ChildRoot.ReadPublished(worker.Root, Watchdog, out published, out publishedStart), "the restricted worker published nothing");
            var host = new NativeProcessHost(TimeProvider.System);

            NativePin refused = host.Pin(worker.Pid, SystemCut(), CancellationToken.None);
            PinnedProcess pin = refused.Process;
            Assert.Equal(NativePinStatus.Unavailable, refused.Status);
            Assert.Equal(5, refused.Win32Error);

            if (pin != null) Track(host, pin, SystemCut);
            Assert.Null(pin);
            Assert.True(worker.OpensWithoutTerminate(), "the restricted worker could not be opened even for query");
            Assert.True(worker.Running(), "the refused pin ended the worker");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Grant only the three exact control rights.
        //◇   Because:    An overbroad open would fail, and the admitted handle must actually stop the child.
        [Fact]
        public void Pin_ForControl_AsksForExactlyTheControlRights_AndKillsThroughThem()
        {
            var worker = new RestrictedChildSetup(RestrictedChildSetup.ControlOnly);
            _children.Add(worker);
            int published;
            DateTimeOffset publishedStart;
            Assert.True(ChildRoot.ReadPublished(worker.Root, Watchdog, out published, out publishedStart), "the control-only worker published nothing");
            var host = new NativeProcessHost(TimeProvider.System);

            PinnedProcess pin = Track(host, host.Pin(worker.Pid, SystemCut(), CancellationToken.None).Process, SystemCut);
            Assert.Equal(publishedStart, pin.StartTime);
            NativeExitOutcome killed = host.Terminate(pin, InterventionKind.Kill, SystemCut(), CancellationToken.None);
            Assert.Equal(NativeExitStatus.Exited, killed.Status);
            Assert.Equal(KillExitCode, killed.ExitCode);
            host.Release(pin);
            Assert.False(worker.Running(), "the worker still runs after the observed kill");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Stop on each side of the signalled wait’s exit observation.
        //◇   Because:    After the signalled wait, readings 4/5 bracket exit polling/code retrieval; lapse or
        //◇               withdrawal must retain the pin. A healthy later poll observes Exited 137, distinguishing a
        //◇               stopped observation from lost ownership.
        [Fact]
        public void Terminate_LapseOrWithdrawalAfterTheSignalledWait_AnswersTheStop_AndALaterObservationEstablishesTheExit()
        {
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            Func<MonotonicCut> fresh = () => new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            foreach (int reading in new[] { 4, 5 })
            {
                ChildRoot lapsedRoot = Root("worker-");
                PinnedProcess lapsedPin = Track(host, host.Create(LaunchedChild.WorkerSpec(lapsedRoot.Path), fresh(), CancellationToken.None).Process, fresh);
                Assert.True(ChildRoot.ReadPublished(lapsedRoot.Path, Watchdog, out _, out _), "the worker published nothing");
                MonotonicCut cut = fresh();
                clock.LapseAt(clock.Reads + reading);
                Assert.Equal(NativeExitStatus.Expired, host.Terminate(lapsedPin, InterventionKind.Kill, cut, CancellationToken.None).Status);
                Assert.False(lapsedPin.Handle.IsClosed);
                NativeExitOutcome lapsedEnd = AwaitExit(host, lapsedPin, fresh);
                Assert.Equal(NativeExitStatus.Exited, lapsedEnd.Status);
                Assert.Equal(KillExitCode, lapsedEnd.ExitCode);

                using (var withdrawal = new CancellationTokenSource())
                {
                    ChildRoot withdrawnRoot = Root("worker-");
                    PinnedProcess withdrawnPin = Track(host, host.Create(LaunchedChild.WorkerSpec(withdrawnRoot.Path), fresh(), CancellationToken.None).Process, fresh);
                    Assert.True(ChildRoot.ReadPublished(withdrawnRoot.Path, Watchdog, out _, out _), "the worker published nothing");
                    MonotonicCut live = fresh();
                    clock.WithdrawAt(clock.Reads + reading, withdrawal);
                    Assert.Equal(NativeExitStatus.Cancelled, host.Terminate(withdrawnPin, InterventionKind.Kill, live, withdrawal.Token).Status);
                    NativeExitOutcome withdrawnEnd = AwaitExit(host, withdrawnPin, fresh);
                    Assert.Equal(NativeExitStatus.Exited, withdrawnEnd.Status);
                    Assert.Equal(KillExitCode, withdrawnEnd.ExitCode);
                }
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Stop between the signalled poll and the exit-code read.
        //◇   Because:    ObserveExit reads the clock before the poll and again after it, before the exit-code read; the
        //◇               step lands on the second reading, after a poll that saw the exited process signalled. The stop
        //◇               is the answer and the handle stays owned; the same observation under a passing check reads
        //◇               Exited 29.
        [Fact]
        public void ObserveExit_LapseOrWithdrawalAfterThePoll_AnswersTheStop_WhileAPassingCheckReadsTheExit()
        {
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            Func<MonotonicCut> fresh = () => new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            ChildRoot root = Root("worker-");
            PinnedProcess pin = Track(host, host.Create(LaunchedChild.WorkerSpec(root.Path), fresh(), CancellationToken.None).Process, fresh);
            root.Release();
            Assert.Equal(NativeExitStatus.Exited, AwaitExit(host, pin, fresh).Status);

            MonotonicCut cut = fresh();
            clock.LapseAt(clock.Reads + 2);
            Assert.Equal(NativeExitStatus.Expired, host.ObserveExit(pin, cut, CancellationToken.None).Status);
            using (var withdrawal = new CancellationTokenSource())
            {
                MonotonicCut live = fresh();
                clock.WithdrawAt(clock.Reads + 2, withdrawal);
                Assert.Equal(NativeExitStatus.Cancelled, host.ObserveExit(pin, live, withdrawal.Token).Status);
            }
            Assert.False(pin.Handle.IsClosed);
            NativeExitOutcome passing = host.ObserveExit(pin, fresh(), CancellationToken.None);
            Assert.Equal(NativeExitStatus.Exited, passing.Status);
            Assert.Equal(LaunchedChild.WorkerExitCode, passing.ExitCode);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Submit the kill request against an already exited process.
        //◇   Because:    Kill on a process that already exited: Windows refuses TerminateProcess, and one admitted
        //◇               observation decides. A lapse or withdrawal on the reading right after the refused kill answers
        //◇               the stop; under a passing check the answer is the process's own exit code 29, so nothing was
        //◇               killed.
        [Fact]
        public void Terminate_OfAnExitedProcess_LapseOrWithdrawalAfterTheRefusedKill_AnswersTheStop_ElseItsOwnExit()
        {
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            Func<MonotonicCut> fresh = () => new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            ChildRoot root = Root("worker-");
            PinnedProcess pin = Track(host, host.Create(LaunchedChild.WorkerSpec(root.Path), fresh(), CancellationToken.None).Process, fresh);
            root.Release();
            Assert.Equal(NativeExitStatus.Exited, AwaitExit(host, pin, fresh).Status);

            MonotonicCut cut = fresh();
            clock.LapseAt(clock.Reads + 2);
            Assert.Equal(NativeExitStatus.Expired, host.Terminate(pin, InterventionKind.Kill, cut, CancellationToken.None).Status);
            using (var withdrawal = new CancellationTokenSource())
            {
                MonotonicCut live = fresh();
                clock.WithdrawAt(clock.Reads + 2, withdrawal);
                Assert.Equal(NativeExitStatus.Cancelled, host.Terminate(pin, InterventionKind.Kill, live, withdrawal.Token).Status);
            }
            NativeExitOutcome passing = host.Terminate(pin, InterventionKind.Kill, fresh(), CancellationToken.None);
            Assert.Equal(NativeExitStatus.Exited, passing.Status);
            Assert.Equal(LaunchedChild.WorkerExitCode, passing.ExitCode);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the raw environment in an owned launcher.
        //◇   Because:    Managed environment enumeration omits hidden =X: drive entries. Only an owned launcher changes
        //◇               =Q:. Overlay/inherited probes must preserve its hidden entries without altering its block or
        //◇               this host's environment.
        [Fact]
        public void Create_EnvironmentOverlayKeepsTheParentsHiddenPerDriveEntries()
        {
            string[] hostBefore = HiddenEnvironment.Entries();
            ChildRoot launcher = Root("launcher-"), probes = Root("hidden-");

            JobLaunchResult job = LaunchedChild.RunLauncher(launcher, "hidden", probes.Path);

            Dictionary<string, string> report = LaunchedChild.ReadReport(LaunchedChild.ReportOf(launcher));
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.True(job.RootExitEstablished);
            Assert.Equal(0, job.ExitCode);
            Assert.Equal(3, job.TotalProcesses);
            Assert.Equal(0, job.LiveMembers);
            Assert.False(job.ForcedCleanup);
            Assert.True(job.CleanupConfirmed);
            string[] parent = report["parentHidden"].Length == 0 ? new string[0] : report["parentHidden"].Split(',');
            Assert.Contains(HiddenEnvironment.Marker, parent);
            Assert.Equal("Created Exited 0", report["overlay"]);
            Assert.Equal("Created Exited 0", report["plain"]);
            Assert.Equal(parent, File.ReadAllLines(Path.Combine(probes.Path, "overlay.txt")));
            Assert.Equal(parent, File.ReadAllLines(Path.Combine(probes.Path, "plain.txt")));
            Assert.Equal("unset", report["parentAdded"]);
            Assert.Equal(hostBefore, HiddenEnvironment.Entries());
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Stop after kill submission and before the wait.
        //◇   Because:    Terminate's checks read the clock before TerminateProcess and before the wait; the step lands
        //◇               on the second, after the kill was submitted. Submission alone is no exit: the answer is the
        //◇               stop, the handle stays owned, and a later observation under a fresh cut establishes the exit
        //◇               with the kill's code.
        [Fact]
        public void Terminate_LapseOrWithdrawalAfterTheKillIsSubmitted_AnswersTheStop_AndALaterObservationEstablishesTheExit()
        {
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            Func<MonotonicCut> fresh = () => new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));

            ChildRoot lapsedRoot = Root("worker-");
            PinnedProcess lapsedPin = Track(host, host.Create(LaunchedChild.WorkerSpec(lapsedRoot.Path), fresh(), CancellationToken.None).Process, fresh);
            Assert.True(ChildRoot.ReadPublished(lapsedRoot.Path, Watchdog, out _, out _), "the worker published nothing");
            MonotonicCut cut = fresh();
            clock.LapseAt(clock.Reads + 2);
            Assert.Equal(NativeExitStatus.Expired, host.Terminate(lapsedPin, InterventionKind.Kill, cut, CancellationToken.None).Status);
            Assert.False(lapsedPin.Handle.IsClosed);
            NativeExitOutcome lapsedEnd = AwaitExit(host, lapsedPin, fresh);
            Assert.Equal(NativeExitStatus.Exited, lapsedEnd.Status);
            Assert.Equal(KillExitCode, lapsedEnd.ExitCode);

            using (var withdrawal = new CancellationTokenSource())
            {
                ChildRoot withdrawnRoot = Root("worker-");
                PinnedProcess withdrawnPin = Track(host, host.Create(LaunchedChild.WorkerSpec(withdrawnRoot.Path), fresh(), CancellationToken.None).Process, fresh);
                Assert.True(ChildRoot.ReadPublished(withdrawnRoot.Path, Watchdog, out _, out _), "the worker published nothing");
                MonotonicCut live = fresh();
                clock.WithdrawAt(clock.Reads + 2, withdrawal);
                Assert.Equal(NativeExitStatus.Cancelled, host.Terminate(withdrawnPin, InterventionKind.Kill, live, withdrawal.Token).Status);
                NativeExitOutcome withdrawnEnd = AwaitExit(host, withdrawnPin, fresh);
                Assert.Equal(NativeExitStatus.Exited, withdrawnEnd.Status);
                Assert.Equal(KillExitCode, withdrawnEnd.ExitCode);
            }
        }

        [Fact]
        public void Create_PassesEachArgumentExactly()
        {
            ChildRoot root = Root("arguments-");
            string result = Path.Combine(root.Path, "arguments.txt");
            string[] given = { "plain", "with space", "", "quote\"inside", "trailing\\", "trailing space\\", "\\\\server\\share", "tab\there", "\\\"", "a\\\\\"b" };
            var host = new NativeProcessHost(TimeProvider.System);

            PinnedProcess probe = Created(host, new NativeLaunchSpec(LaunchedChild.Executable, ImmutableArray.Create("args-probe", result).AddRange(given), ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary));

            Assert.Equal(NativeExitStatus.Exited, AwaitExit(host, probe, SystemCut).Status);
            Assert.Equal(given.Select(LaunchedChild.Hex).ToArray(), File.ReadAllLines(result));
        }

        [Fact]
        public void Terminate_Kill_EndsTheCreatedProcessThroughItsHandle_InsideTheOwnedJob()
        {
            ChildRoot launcher = Root("launcher-"), worker = Root("worker-");

            JobLaunchResult job = LaunchedChild.RunLauncher(launcher, "kill", worker.Path);

            Dictionary<string, string> report = LaunchedChild.ReadReport(LaunchedChild.ReportOf(launcher));
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(0, job.ExitCode);
            Assert.Equal(2, job.TotalProcesses);
            Assert.False(job.ForcedCleanup);
            Assert.Equal("Created", report["create"]);
            Assert.Equal(report["pid"] + " " + report["start"], report["published"]);
            Assert.Equal("Exited", report["terminate"]);
            Assert.Equal(KillExitCode.ToString(CultureInfo.InvariantCulture), report["code"]);
            Assert.Equal("True", report["released"]);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Lapse at the fourth reading after an overlay environment read.
        //◇   Because:    With an overlay, Create reads the clock on entry, before the environment read, before
        //◇               CreateProcess and before the start-time read. A lapse on the fourth reading leaves the
        //◇               creation Created without a start time, held and killable; without the environment read's own
        //◇               check that reading would never come and the creation would be identified.
        [Fact]
        public void Create_WithAnOverlay_ChecksBeforeItsEnvironmentRead_AndStillHoldsALateUnidentifiedCreation()
        {
            var clock = new SteppingClock();
            var host = new NativeProcessHost(clock);
            Func<MonotonicCut> fresh = () => new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
            ChildRoot root = Root("overlay-");
            NativeLaunchSpec spec = LaunchedChild.Overlay(ImmutableArray.Create("worker", root.Path), new EnvironmentEntry("MEGA_B1_ADDED", "added"));
            MonotonicCut cut = fresh();
            clock.LapseAt(clock.Reads + 4);

            NativeLaunchOutcome late = host.Create(spec, cut, CancellationToken.None);

            Assert.Equal(NativeLaunchStatus.Created, late.Status);
            PinnedProcess pin = Track(host, late.Process, fresh);
            Assert.Null(pin.StartTime);
            AssertRunsAndDiesByKill(host, pin, root, fresh);
        }

        [Fact]
        public void Create_LapsedOrWithdrawnSetupStartsNoProcess_WithAndWithoutContainment_InTheOwnedJob()
        {
            ChildRoot launcher = Root("launcher-"), worker = Root("worker-");

            JobLaunchResult job = LaunchedChild.RunLauncher(launcher, "lapsed", worker.Path);

            Dictionary<string, string> report = LaunchedChild.ReadReport(LaunchedChild.ReportOf(launcher));
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(1, job.TotalProcesses);
            Assert.Equal("Expired process=none", report["lapsed"]);
            Assert.Equal("Expired NotCreated", report["independent"]);
            Assert.Equal("Cancelled process=none", report["withdrawn"]);
            Assert.Equal("Cancelled NotCreated", report["independentWithdrawn"]);
            Assert.Equal("Expired process=none", report["readLapsed"]);
            Assert.Equal("Cancelled process=none", report["readWithdrawn"]);
            foreach (int reading in new[] { 3, 4 })
            {
                Assert.Equal("Expired process=none job=none", report["containedLapsed" + reading]);
                Assert.Equal("Cancelled process=none job=none", report["containedWithdrawn" + reading]);
            }
            Assert.False(File.Exists(Path.Combine(worker.Path, "pid.txt")));
        }

        [Fact]
        public void Create_MalformedOrUnsupportedRequests_FailBeforeSubmission_InTheOwnedJob()
        {
            ChildRoot launcher = Root("launcher-"), worker = Root("worker-");

            JobLaunchResult job = LaunchedChild.RunLauncher(launcher, "malformed", worker.Path);

            Dictionary<string, string> report = LaunchedChild.ReadReport(LaunchedChild.ReportOf(launcher));
            Assert.True(job.NormalCompletion, job.Describe());
            Assert.Equal(1, job.TotalProcesses);
            foreach (string request in new[] { "missingEnvironment", "missingArguments", "duplicate", "equalsInName", "emptyName", "nullValue", "nullEntry", "unknownConsole" })
                Assert.Equal(request + "=Failed 87 none", request + "=" + report[request]);
            Assert.Equal("Failed 50 none", report["ownedPipes"]);
        }

        [Fact]
        public void Create_EnvironmentInheritsTheParent_AndOverlaysEntriesByCaseInsensitiveName()
        {
            ChildRoot root = Root("environment-");
            string replaced = Path.Combine(root.Path, "replacement");
            var host = new NativeProcessHost(TimeProvider.System);
            ImmutableArray<string> probe = ImmutableArray.Create("env-probe", Path.Combine(root.Path, "overlay.txt"), "SystemRoot", "MEGA_B1_ADDED", "TEMP");
            ImmutableArray<string> plain = ImmutableArray.Create("env-probe", Path.Combine(root.Path, "plain.txt"), "SystemRoot", "MEGA_B1_ADDED", "TEMP");

            PinnedProcess overlaid = Created(host, LaunchedChild.Overlay(probe, new EnvironmentEntry("MEGA_B1_ADDED", "added"), new EnvironmentEntry("temp", replaced)));
            PinnedProcess inherited = Created(host, new NativeLaunchSpec(LaunchedChild.Executable, plain, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ConsoleAttachment.Ordinary));
            Assert.Equal(NativeExitStatus.Exited, AwaitExit(host, overlaid, SystemCut).Status);
            Assert.Equal(NativeExitStatus.Exited, AwaitExit(host, inherited, SystemCut).Status);

            string systemRoot = Environment.GetEnvironmentVariable("SystemRoot"), temp = Environment.GetEnvironmentVariable("TEMP");
            Assert.Equal(new[] { "SystemRoot=" + systemRoot, "MEGA_B1_ADDED=added", "TEMP=" + replaced }, File.ReadAllLines(Path.Combine(root.Path, "overlay.txt")));
            Assert.Equal(new[] { "SystemRoot=" + systemRoot, "MEGA_B1_ADDED", "TEMP=" + temp }, File.ReadAllLines(Path.Combine(root.Path, "plain.txt")));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe the independent worker still alive when the launcher exits.
        //◇   Because:    The worker launched from inside the Job outlives its launcher: the launcher joined its
        //◇               acquisition activity (Retired) and ended (exit 0) while the worker was the Job's one live
        //◇               member, with exactly the identity LaunchIndependent answered. The Job then retired it; that
        //◇               forced cleanup is this arrangement's containment, not the product's termination.
        [Fact]
        public void LaunchIndependent_WorkerOutlivesItsLauncher_AndTheOwnedJobContainsIt()
        {
            ChildRoot launcher = Root("launcher-"), worker = Root("worker-");

            JobLaunchResult job = LaunchedChild.RunLauncher(launcher, "independent", worker.Path);

            Dictionary<string, string> report = LaunchedChild.ReadReport(LaunchedChild.ReportOf(launcher));
            Assert.Equal("Launched", report["disposition"]);
            Assert.Equal("Retired", report["acquisitions"]);
            Assert.Equal("Created", report["creation"]);
            Assert.Equal("none", report["scope"]);
            Assert.Equal(report["pid"] + " " + report["start"], report["published"]);
            Assert.True(job.RootExitEstablished, job.Describe());
            Assert.Equal(0, job.ExitCode);
            Assert.Equal(2, job.TotalProcesses);
            Assert.Equal(1, job.LiveMembers);
            JobMember live = job.Members.Single(member => member.State == "live");
            Assert.False(live.IsRoot);
            Assert.Equal(int.Parse(report["pid"], CultureInfo.InvariantCulture), live.Pid);
            Assert.Equal(new DateTime(long.Parse(report["start"], CultureInfo.InvariantCulture), DateTimeKind.Utc), live.CreatedUtc);
            Assert.True(job.ForcedCleanup);
            Assert.True(job.CleanupConfirmed, job.Describe());
        }

        [Fact]
        public void LaunchIndependent_Launched_ReleasesItsOnlyPin_AndTheWorkerRunsOnUnowned()
        {
            ChildRoot worker = Root("worker-");
            var recorder = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            var composed = _case.Compose(recorder, TimeProvider.System, LaunchedChild.Executable);

            IndependentLaunchResult launched = composed.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("worker", worker.Path), SystemCut()), CancellationToken.None);

            Assert.Equal(IndependentLaunchDisposition.Launched, launched.Disposition);
            Assert.Equal(IndependentCreation.Created, launched.Creation);
            Assert.Equal(OwnedRefusal.None, launched.Refusal);
            Assert.Null(launched.Process.Scope);
            AssertOnlyPinReleased(recorder, launched);
            Process running = Watch(launched.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, composed.Quiesce());
            Assert.False(running.HasExited);
            Assert.Equal(0, recorder.Terminations);
            int published;
            DateTimeOffset publishedStart;
            Assert.True(ChildRoot.ReadPublished(worker.Path, Watchdog, out published, out publishedStart), "the worker published nothing");
            Assert.Equal(launched.Process.Pid, published);
            Assert.Equal(launched.Process.StartTime, publishedStart);
            worker.Release();
            Assert.True(running.WaitForExit((int)Watchdog.TotalMilliseconds), "the worker did not end after its release");
            Assert.Equal(LaunchedChild.WorkerExitCode, running.ExitCode);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Move the cut after native Create returns.
        //◇   Because:    This places lapse before delivery without substituting creation.
        [Fact]
        public void LaunchIndependent_CreationReadyAfterTheCutOrWithdrawal_AnswersASnapshot_AndTheSlotReleasesOnlyItsPin()
        {
            var clock = new UndeliveredTimerClock();
            ChildRoot first = Root("worker-");
            var lapsing = new RecordingProcessHost(new NativeProcessHost(clock), () => clock.Advance(TimeSpan.FromSeconds(2)));
            var lapsingBox = _case.Compose(lapsing, clock, LaunchedChild.Executable);
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));

            IndependentLaunchResult expired = lapsingBox.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("worker", first.Path), cut), CancellationToken.None);

            AssertSnapshot(expired, IndependentLaunchDisposition.Expired);
            Assert.Equal(AcquisitionRetirementStatus.Retired, lapsingBox.Quiesce());
            AssertEndsOnlyByItsRelease(first, Watch(OnlyPinReleased(lapsing)));

            using (var withdrawal = new CancellationTokenSource())
            {
                ChildRoot second = Root("worker-");
                var withdrawing = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), () => withdrawal.Cancel());
                var withdrawingBox = _case.Compose(withdrawing, TimeProvider.System, LaunchedChild.Executable);

                IndependentLaunchResult cancelled = withdrawingBox.Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("worker", second.Path), SystemCut()), withdrawal.Token);

                AssertSnapshot(cancelled, IndependentLaunchDisposition.Cancelled);
                Assert.Equal(AcquisitionRetirementStatus.Retired, withdrawingBox.Quiesce());
                AssertEndsOnlyByItsRelease(second, Watch(OnlyPinReleased(withdrawing)));
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Move the cut during delivered-pin release.
        //◇   Because:    The answer must retain observed creation without treating release as termination.
        [Fact]
        public void LaunchIndependent_DeliveredCreation_LapseOrWithdrawalDuringItsPinRelease_IsReportedCreated_AndNeverKilled()
        {
            var clock = new UndeliveredTimerClock();
            ChildRoot first = Root("worker-");
            var lapsing = new RecordingProcessHost(new NativeProcessHost(clock), null, () => clock.Advance(TimeSpan.FromSeconds(2)));
            var cut = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));

            IndependentLaunchResult expired = _case.Compose(lapsing, clock, LaunchedChild.Executable).Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("worker", first.Path), cut), CancellationToken.None);

            Assert.Equal(IndependentLaunchDisposition.Expired, expired.Disposition);
            Assert.Equal(IndependentCreation.Created, expired.Creation);
            AssertOnlyPinReleased(lapsing, expired);
            AssertEndsOnlyByItsRelease(first, Watch(expired.Process));

            using (var withdrawal = new CancellationTokenSource())
            {
                ChildRoot second = Root("worker-");
                var withdrawing = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null, () => withdrawal.Cancel());

                IndependentLaunchResult cancelled = _case.Compose(withdrawing, TimeProvider.System, LaunchedChild.Executable).Processes.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("worker", second.Path), SystemCut()), withdrawal.Token);

                Assert.Equal(IndependentLaunchDisposition.Cancelled, cancelled.Disposition);
                Assert.Equal(IndependentCreation.Created, cancelled.Creation);
                AssertOnlyPinReleased(withdrawing, cancelled);
                AssertEndsOnlyByItsRelease(second, Watch(cancelled.Process));
            }
        }

        [Fact]
        public void LaunchIndependent_RefusedStoppedOrFailed_StartsNoProcess()
        {
            ChildRoot worker = Root("worker-");
            ImmutableArray<string> arguments = ImmutableArray.Create("worker", worker.Path);
            var unconfiguredHost = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            IndependentLaunchResult unconfigured = _case.Compose(unconfiguredHost, TimeProvider.System).Processes.LaunchIndependent(new IndependentLaunchRequest(arguments, SystemCut()), CancellationToken.None);
            AssertNotCreated(unconfigured, IndependentLaunchDisposition.Refused, OwnedRefusal.InvalidImage, 0);
            Assert.Empty(unconfiguredHost.Created);

            var clock = new UndeliveredTimerClock();
            var stoppedHost = new RecordingProcessHost(new NativeProcessHost(clock), null);
            BoundedOwnedProcesses configured = _case.Compose(stoppedHost, clock, LaunchedChild.Executable).Processes;
            IndependentLaunchResult invalid = configured.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray.Create("worker", (string)null), Live(clock)), CancellationToken.None);
            AssertNotCreated(invalid, IndependentLaunchDisposition.Refused, OwnedRefusal.Invalid, 0);
            var lapsed = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
            clock.Advance(TimeSpan.FromSeconds(2));
            AssertNotCreated(configured.LaunchIndependent(new IndependentLaunchRequest(arguments, lapsed), CancellationToken.None), IndependentLaunchDisposition.Expired, OwnedRefusal.None, 0);
            using (var withdrawal = new CancellationTokenSource())
            {
                withdrawal.Cancel();
                AssertNotCreated(configured.LaunchIndependent(new IndependentLaunchRequest(arguments, Live(clock)), withdrawal.Token), IndependentLaunchDisposition.Cancelled, OwnedRefusal.None, 0);
                AssertNotCreated(configured.LaunchIndependent(new IndependentLaunchRequest(arguments, lapsed), withdrawal.Token), IndependentLaunchDisposition.Expired, OwnedRefusal.None, 0);
            }
            Assert.Empty(stoppedHost.Created);

            ChildRoot missing = Root("missing-");
            var failingHost = new RecordingProcessHost(new NativeProcessHost(TimeProvider.System), null);
            IndependentLaunchResult failed = _case.Compose(failingHost, TimeProvider.System, Path.Combine(missing.Path, "absent.exe")).Processes.LaunchIndependent(new IndependentLaunchRequest(arguments, SystemCut()), CancellationToken.None);
            AssertNotCreated(failed, IndependentLaunchDisposition.Failed, OwnedRefusal.None, 2);
            Assert.Single(failingHost.Created);
            Assert.Equal(NativeLaunchStatus.Failed, failingHost.Created[0].Status);
            Assert.Empty(failingHost.Released);
            Assert.False(File.Exists(Path.Combine(worker.Path, "pid.txt")));
        }

        public void Dispose() { _case.EndCase(ReleaseChildren); }

        private void ReleaseChildren()
        {
            var problems = new List<Exception>();
            foreach (ChildRoot root in _roots) OwnedProcessCase.CleanupStep(problems, root.Release);
            foreach (Tuple<IProcessHost, PinnedProcess, Func<MonotonicCut>> held in _pins)
            {
                if (held.Item2.Handle.IsClosed) continue;
                try
                {
                    OwnedProcessCase.CleanupStep(problems, () =>
                    {
                        if (AwaitExit(held.Item1, held.Item2, held.Item3).Status == NativeExitStatus.Exited) return;
                        problems.Add(new InvalidOperationException("pid " + held.Item2.Pid
                            + " did not end after its release and was killed"));
                        held.Item1.Terminate(held.Item2, InterventionKind.Kill, held.Item3(), CancellationToken.None);
                    });
                }
                finally { OwnedProcessCase.CleanupStep(problems, () => held.Item1.Release(held.Item2)); }
            }
            foreach (Process watched in _watched)
            {
                try
                {
                    OwnedProcessCase.CleanupStep(problems, () =>
                    {
                        if (watched.WaitForExit((int)Watchdog.TotalMilliseconds)) return;
                        problems.Add(new InvalidOperationException("pid " + watched.Id
                            + " did not end after its release and was killed"));
                        watched.Kill();
                        watched.WaitForExit((int)Watchdog.TotalMilliseconds);
                    });
                }
                finally { OwnedProcessCase.CleanupStep(problems, watched.Dispose); }
            }
            foreach (IDisposable child in _children) OwnedProcessCase.CleanupStep(problems, child.Dispose);
            foreach (ChildRoot root in _roots) OwnedProcessCase.CleanupStep(problems, root.Dispose);
            if (problems.Count > 0) throw new AggregateException("cleanup refused", problems);
        }

        private void AssertRunsAndDiesByKill(NativeProcessHost host, PinnedProcess pin, ChildRoot root, Func<MonotonicCut> fresh)
        {
            Assert.False(pin.Handle.IsClosed);
            int published;
            DateTimeOffset publishedStart;
            Assert.True(ChildRoot.ReadPublished(root.Path, Watchdog, out published, out publishedStart), "the unidentified worker published nothing");
            Assert.Equal(pin.Pid, published);
            NativeExitOutcome killed = host.Terminate(pin, InterventionKind.Kill, fresh(), CancellationToken.None);
            Assert.Equal(NativeExitStatus.Exited, killed.Status);
            Assert.Equal(KillExitCode, killed.ExitCode);
        }

        private static void AssertOnlyPinReleased(RecordingProcessHost host, IndependentLaunchResult launched)
        {
            Assert.Single(host.Created);
            PinnedProcess capability = host.Created[0].Process;
            Assert.NotNull(capability);
            Assert.Single(host.Released);
            Assert.Same(capability, host.Released[0]);
            Assert.True(capability.Handle.IsClosed);
            Assert.Equal(0, host.Terminations);
            Assert.Equal(capability.Pid, launched.Process.Pid);
            Assert.Equal(capability.StartTime, launched.Process.StartTime);
        }

        //◆ Invariant:    The one created capability's identity, its pin released exactly once and nothing terminated.
        private static ProcessRef OnlyPinReleased(RecordingProcessHost host)
        {
            Assert.Single(host.Created);
            PinnedProcess capability = host.Created[0].Process;
            Assert.NotNull(capability);
            Assert.Single(host.Released);
            Assert.Same(capability, host.Released[0]);
            Assert.True(capability.Handle.IsClosed);
            Assert.Equal(0, host.Terminations);
            return new ProcessRef(capability.Pid, capability.StartTime.Value, null);
        }

        private static void AssertSnapshot(IndependentLaunchResult result, IndependentLaunchDisposition disposition)
        {
            Assert.Equal(disposition, result.Disposition);
            Assert.Equal(IndependentCreation.Unknown, result.Creation);
            Assert.Null(result.Process);
            Assert.Equal(OwnedRefusal.None, result.Refusal);
            Assert.Equal(0, result.Win32Error);
        }

        private void AssertEndsOnlyByItsRelease(ChildRoot root, Process worker)
        {
            Assert.False(worker.HasExited, "the worker did not outlive the launch");
            root.Release();
            Assert.True(worker.WaitForExit((int)Watchdog.TotalMilliseconds), "the worker did not end after its release");
            Assert.Equal(LaunchedChild.WorkerExitCode, worker.ExitCode);
        }

        private static void AssertNotCreated(IndependentLaunchResult result, IndependentLaunchDisposition disposition, OwnedRefusal refusal, int win32Error)
        {
            Assert.Equal(disposition, result.Disposition);
            Assert.Equal(IndependentCreation.NotCreated, result.Creation);
            Assert.Null(result.Process);
            Assert.Equal(refusal, result.Refusal);
            Assert.Equal(win32Error, result.Win32Error);
        }

        private ChildRoot Root(string prefix)
        {
            var root = new ChildRoot(prefix);
            _roots.Add(root);
            return root;
        }

        private PinnedProcess Created(NativeProcessHost host, NativeLaunchSpec spec)
        {
            NativeLaunchOutcome outcome = host.Create(spec, SystemCut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, outcome.Status);
            return Track(host, outcome.Process, SystemCut);
        }

        private PinnedProcess Track(IProcessHost host, PinnedProcess pin, Func<MonotonicCut> cut)
        {
            Assert.NotNull(pin);
            _pins.Add(Tuple.Create(host, pin, cut));
            return pin;
        }

        //◆ Invariant:    A test handle on a process the product does not hold, opened by pid only together with an
        //◆               exact start-time match, so it can only be the answered process. The handle is taken at once
        //◆               and kept, so the exit code stays readable after the process ends.
        private Process Watch(ProcessRef process)
        {
            Process watched = Process.GetProcessById(process.Pid);
            try
            {
                Assert.NotEqual(IntPtr.Zero, watched.Handle);
                Assert.Equal(process.StartTime.UtcDateTime, watched.StartTime.ToUniversalTime());
                _watched.Add(watched);
                return watched;
            }
            catch { watched.Dispose(); throw; }
        }

        private static NativeExitOutcome AwaitExit(IProcessHost host, PinnedProcess pin, Func<MonotonicCut> cut)
        {
            var waited = Stopwatch.StartNew();
            NativeExitOutcome observed = host.ObserveExit(pin, cut(), CancellationToken.None);
            while (observed.Status == NativeExitStatus.StillRunning && waited.Elapsed < Watchdog)
            {
                Thread.Sleep(20);
                observed = host.ObserveExit(pin, cut(), CancellationToken.None);
            }
            return observed;
        }

        private static MonotonicCut SystemCut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

        private static MonotonicCut Live(TimeProvider clock)
        {
            return new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromHours(1));
        }
    }
}
