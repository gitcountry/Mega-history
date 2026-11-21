//◆ Scope: Owns the public process box, its scope and every waitfor process a case starts.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses
{
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use waitfor /t 60 as the owned image.
    //◇   Because:    waitfor /t 60 waits without children/input, providing one bounded owned process.
    //◆ Duty:
    //◆   Actor:      The arrangement
    //◆   Do:         Watches require an exact start-time match; a disposal kill uses that handle and fails the case.
    //◆               Acquisition/retirement calls stay on their actual caller with elapsed checks after return. A
    //◆               stalled call remains under the acceptance run's owned watchdog.
    internal sealed class ControlsOwnedProcessesSetup : IDisposable
    {
        private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan CallWatchdog = TimeSpan.FromSeconds(45);
        private readonly List<Process> _watched = new List<Process>();

        internal ControlsOwnedProcessesSetup()
        {
            OwnedProcessesOffer box = OwnedProcessesBox.Create(new OwnedProcessesOptions(TimeProvider.System, WaitingImage));
            Offer = new OwnedProcessesOffer(new BoundedControl(box.Control), box.Read, new BoundedIndependent(box.Independent), new BoundedRetirement(box.Retirement));
            Scope = new OwnedScope("box-" + Guid.NewGuid().ToString("N").Substring(0, 12), OwnedScopeKind.Execution);
        }

        internal static string WaitingImage { get { return Path.Combine(Environment.SystemDirectory, "waitfor.exe"); } }
        internal OwnedProcessesOffer Offer { get; }
        internal OwnedScope Scope { get; }

        internal static ImmutableArray<string> WaitingArguments()
        {
            return ImmutableArray.Create("/t", "60", "MegaB1" + Guid.NewGuid().ToString("N").Substring(0, 12));
        }

        internal static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), Generous);
        }

        internal LaunchRequest Launch(StdioInheritance stdio)
        {
            return new LaunchRequest(Scope, WaitingImage, WaitingArguments(), ImmutableArray<EnvironmentEntry>.Empty, stdio, ProcessContainment.None, Cut());
        }

        internal Process Watch(int pid, DateTimeOffset start)
        {
            Process watched = Process.GetProcessById(pid);
            try
            {
                if (watched.Handle == IntPtr.Zero || watched.StartTime.ToUniversalTime() != start.UtcDateTime)
                    throw new InvalidOperationException("pid " + pid + " is not the answered process");
                _watched.Add(watched);
                return watched;
            }
            catch { watched.Dispose(); throw; }
        }

        //◆ Scope:        Start a child through ShellExecute outside the box for the Register case to adopt.
        internal Process StartForeign()
        {
            var start = new ProcessStartInfo(WaitingImage, string.Join(" ", WaitingArguments())) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden };
            Process started = Process.Start(start);
            _watched.Add(started);
            return started;
        }

        internal static bool Ends(Process process)
        {
            return process.WaitForExit((int)Watchdog.TotalMilliseconds);
        }

        public void Dispose()
        {
            var problems = new List<Exception>();
            try
            {
                RetireOwnedResult retired = Offer.Control.Retire(new RetireOwnedRequest(Scope, Cut()), CancellationToken.None);
                if (retired.Status != RetireOwnedStatus.Retired)
                    problems.Add(new InvalidOperationException("the case's process scope retired " + retired.Status));
            }
            catch (Exception failure) { problems.Add(failure); }
            try
            {
                AcquisitionRetirementStatus retired = Offer.Retirement.Retire(Cut(), CancellationToken.None);
                if (retired != AcquisitionRetirementStatus.Retired)
                    problems.Add(new InvalidOperationException("the case's acquisition activity retired " + retired));
            }
            catch (Exception failure) { problems.Add(failure); }
            foreach (Process watched in _watched)
            {
                try
                {
                    if (!watched.HasExited)
                    {
                        problems.Add(new InvalidOperationException("pid " + watched.Id + " was still running and was killed by the test"));
                        watched.Kill();
                        if (!watched.WaitForExit((int)Watchdog.TotalMilliseconds))
                            problems.Add(new InvalidOperationException("the case's emergency stop did not observe process exit"));
                    }
                }
                catch (Exception failure) { problems.Add(failure); }
                finally
                {
                    try { watched.Dispose(); }
                    catch (Exception failure) { problems.Add(failure); }
                }
            }
            if (problems.Count > 0) throw new AggregateException("process case cleanup failed", problems);
        }

        private static T Within<T>(Func<T> call, string what)
        {
            var watch = Stopwatch.StartNew();
            T answer = default(T);
            ExceptionDispatchInfo failure = null;
            try { answer = call(); }
            catch (Exception thrown) { failure = ExceptionDispatchInfo.Capture(thrown); }
            watch.Stop();
            bool timely = watch.Elapsed <= CallWatchdog;
            if (!timely && failure != null)
                throw new AggregateException(failure.SourceException,
                    new TimeoutException(what + " threw after the test's watchdog elapsed"));
            Assert.True(timely, what + " answered after the test's watchdog elapsed");
            if (failure != null) failure.Throw();
            return answer;
        }

        private sealed class BoundedControl : IOwnedProcessControl
        {
            private readonly IOwnedProcessControl _inner;

            internal BoundedControl(IOwnedProcessControl inner) { _inner = inner; }

            public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation) { return Within(() => _inner.Launch(request, cancellation), "Launch"); }
            public RegisterResult Register(RegisterRequest request, CancellationToken cancellation) { return Within(() => _inner.Register(request, cancellation), "Register"); }
            public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation) { return _inner.Retire(request, cancellation); }
            public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation) { return _inner.ReleaseExited(process, cut, cancellation); }
            public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation) { return Within(() => _inner.ObserveContainedMembers(scope, cut, cancellation), "ObserveContainedMembers"); }
        }

        private sealed class BoundedIndependent : IIndependentLaunch
        {
            private readonly IIndependentLaunch _inner;

            internal BoundedIndependent(IIndependentLaunch inner) { _inner = inner; }

            public IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request, CancellationToken cancellation) { return Within(() => _inner.LaunchIndependent(request, cancellation), "LaunchIndependent"); }
        }

        private sealed class BoundedRetirement : IOwnedProcessesRetirement
        {
            private readonly IOwnedProcessesRetirement _inner;

            internal BoundedRetirement(IOwnedProcessesRetirement inner) { _inner = inner; }

            public AcquisitionRetirementStatus Retire(MonotonicCut cut, CancellationToken cancellation) { return Within(() => _inner.Retire(cut, cancellation), "acquisition retirement"); }
        }
    }
}
